using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stores when each part of a stroke fills, as a position along its route.
/// UIStencilReveal.shader blends neighbouring cells to draw a smooth edge.
/// </summary>
internal static class GuidedStrokeRevealMap
{
    private const int Resolution = 256;
    private const int BlockSize = 8;

    // Where a stroke doubles back, its two passes lie almost on top of each other.
    // Ink about as close to the first pass as to the return fills on the first,
    // so the return leaves no holes behind the finger.
    private const float RetraceTolerance = 16f;

    // Late-filling slivers up to twice this many cells wide fill with the ink around them.
    private const int SliverRadius = 6;
    private const float NoInk = -1f;

    public static Texture2D Build(Rect bounds, IReadOnlyList<Vector2> guide,
        Color32[] spritePixels, Rect textureRect, int textureWidth)
    {
        float longestSide = Mathf.Max(bounds.width, bounds.height);
        int width = Mathf.Max(1, Mathf.RoundToInt(Resolution * bounds.width / longestSide));
        int height = Mathf.Max(1, Mathf.RoundToInt(Resolution * bounds.height / longestSide));
        var hasInk = new bool[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
                hasInk[y * width + x] = spritePixels == null ||
                    HasInk(x, y, width, height, spritePixels, textureRect, textureWidth);
        }

        float[] positions = FindRoutePositions(bounds, guide, hasInk, width, height);
        // Taking the earliest nearby position and then the latest removes narrow
        // slivers and leaves the wider fill where it was. It also carries positions
        // just past the ink, where the shader blends at the outline.
        positions = Spread(positions, width, height, earliest: true);
        positions = Spread(positions, width, height, earliest: false);

        var pixels = new Color32[positions.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            int encoded = positions[i] == NoInk ? 65535
                : Mathf.RoundToInt(65535f * positions[i] / (guide.Count - 1));
            pixels[i] = new Color32((byte)(encoded >> 8), (byte)encoded, 0, 255);
        }

        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, true)
        {
            name = "Guided Stroke Reveal",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static float[] FindRoutePositions(Rect bounds, IReadOnlyList<Vector2> guide,
        bool[] hasInk, int width, int height)
    {
        var result = new float[width * height];
        var segments = new Segment[guide.Count - 1];
        for (int i = 0; i < segments.Length; i++) segments[i] = new Segment(guide[i], guide[i + 1]);
        var near = new int[segments.Length];
        var distances = new float[segments.Length];
        float cellWidth = bounds.width / width;
        float cellHeight = bounds.height / height;
        float blockRadius = BlockSize * .5f * new Vector2(cellWidth, cellHeight).magnitude;

        for (int blockY = 0; blockY < height; blockY += BlockSize)
        {
            for (int blockX = 0; blockX < width; blockX += BlockSize)
            {
                // Only segments that could matter somewhere in this block are measured per cell.
                float centerX = bounds.xMin + (blockX + BlockSize * .5f) * cellWidth;
                float centerY = bounds.yMin + (blockY + BlockSize * .5f) * cellHeight;
                float closest = float.PositiveInfinity;
                for (int i = 0; i < segments.Length; i++)
                {
                    distances[i] = segments[i].Distance(centerX, centerY, out _);
                    closest = Mathf.Min(closest, distances[i]);
                }

                int count = 0;
                float blockReach = closest + RetraceTolerance + blockRadius * 2f;
                for (int i = 0; i < segments.Length; i++)
                    if (distances[i] <= blockReach) near[count++] = i;

                int right = Mathf.Min(width, blockX + BlockSize);
                int top = Mathf.Min(height, blockY + BlockSize);
                for (int y = blockY; y < top; y++)
                {
                    for (int x = blockX; x < right; x++)
                    {
                        int cell = y * width + x;
                        result[cell] = hasInk[cell]
                            ? FindFirstPass(segments, near, count, distances,
                                bounds.xMin + (x + .5f) * cellWidth, bounds.yMin + (y + .5f) * cellHeight)
                            : NoInk;
                    }
                }
            }
        }

        return result;
    }

    /// <summary>First place where the route stops getting closer while within reach.</summary>
    private static float FindFirstPass(Segment[] segments, int[] near, int count, float[] distances, float x, float y)
    {
        const float Rounding = 0.001f;
        float closest = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            distances[i] = segments[near[i]].Distance(x, y, out _);
            closest = Mathf.Min(closest, distances[i]);
        }

        int first = 0;
        for (; first < count - 1; first++)
        {
            if (distances[first] > closest + RetraceTolerance) continue;
            bool continues = near[first + 1] == near[first] + 1;
            if (!continues || distances[first + 1] >= distances[first] - Rounding) break;
        }

        segments[near[first]].Distance(x, y, out float along);
        return near[first] + along;
    }

    private static float[] Spread(float[] source, int width, int height, bool earliest)
    {
        float[] rows = SpreadAlong(source, width, height, 1, width, earliest);
        return SpreadAlong(rows, height, width, width, 1, earliest);
    }

    private static float[] SpreadAlong(float[] source, int length, int lines, int step, int lineStep, bool earliest)
    {
        var result = new float[source.Length];
        for (int line = 0; line < lines; line++)
        {
            int start = line * lineStep;
            int chosen = -1;
            for (int i = 0; i < length; i++)
            {
                // Keep the chosen cell while it stays in range, so most steps look at one new cell.
                int end = Mathf.Min(length - 1, i + SliverRadius);
                bool rescan = chosen < i - SliverRadius || i == 0;
                if (rescan) chosen = Mathf.Max(0, i - SliverRadius);
                for (int j = rescan ? chosen + 1 : end; j <= end; j++)
                {
                    if (Replaces(source[start + j * step], source[start + chosen * step], earliest)) chosen = j;
                }

                result[start + i * step] = source[start + chosen * step];
            }
        }

        return result;
    }

    private static bool Replaces(float candidate, float current, bool earliest)
    {
        if (candidate == NoInk) return false;
        return current == NoInk || (earliest ? candidate <= current : candidate >= current);
    }

    private static bool HasInk(int x, int y, int width, int height,
        Color32[] pixels, Rect rect, int textureWidth)
    {
        // Include adjacent pixels so texture filtering keeps soft edges visible.
        int left = Mathf.Max((int)rect.xMin, Mathf.FloorToInt(rect.x + x * rect.width / width) - 1);
        int right = Mathf.Min((int)rect.xMax, Mathf.CeilToInt(rect.x + (x + 1) * rect.width / width) + 1);
        int bottom = Mathf.Max((int)rect.yMin, Mathf.FloorToInt(rect.y + y * rect.height / height) - 1);
        int top = Mathf.Min((int)rect.yMax, Mathf.CeilToInt(rect.y + (y + 1) * rect.height / height) + 1);
        for (int row = bottom; row < top; row++)
        {
            for (int column = left; column < right; column++)
            {
                if (pixels[row * textureWidth + column].a != 0) return true;
            }
        }

        return false;
    }

    private readonly struct Segment
    {
        private readonly float startX, startY, directionX, directionY, inverseLength;

        public Segment(Vector2 start, Vector2 end)
        {
            startX = start.x;
            startY = start.y;
            directionX = end.x - start.x;
            directionY = end.y - start.y;
            float squaredLength = directionX * directionX + directionY * directionY;
            inverseLength = squaredLength > 0f ? 1f / squaredLength : 0f;
        }

        public float Distance(float x, float y, out float along)
        {
            float deltaX = x - startX, deltaY = y - startY;
            along = Mathf.Clamp01((deltaX * directionX + deltaY * directionY) * inverseLength);
            deltaX -= directionX * along;
            deltaY -= directionY * along;
            return Mathf.Sqrt(deltaX * deltaX + deltaY * deltaY);
        }
    }
}

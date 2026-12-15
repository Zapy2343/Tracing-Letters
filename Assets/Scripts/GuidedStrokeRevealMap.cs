using System.Collections.Generic;
using UnityEngine;

internal static class GuidedStrokeRevealMap
{
    private const int Resolution = 128;

    public static Texture2D Build(Rect bounds, IReadOnlyList<Vector2> guide,
        Color32[] spritePixels, Rect textureRect, int textureWidth)
    {
        float longestSide = Mathf.Max(bounds.width, bounds.height);
        int width = Mathf.Max(1, Mathf.RoundToInt(Resolution * bounds.width / longestSide));
        int height = Mathf.Max(1, Mathf.RoundToInt(Resolution * bounds.height / longestSide));
        int segmentCount = guide.Count - 1;
        var directions = new Vector2[segmentCount];
        var inverseLengths = new float[segmentCount];
        for (int i = 0; i < segmentCount; i++)
        {
            directions[i] = guide[i + 1] - guide[i];
            float squaredLength = directions[i].sqrMagnitude;
            inverseLengths[i] = squaredLength > 0f ? 1f / squaredLength : 0f;
        }

        var pixels = new Color32[width * height];
        var closed = new Color32(255, 255, 0, 255);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (spritePixels != null &&
                    !HasInk(x, y, width, height, spritePixels, textureRect, textureWidth))
                {
                    pixels[y * width + x] = closed;
                    continue;
                }

                Vector2 point = bounds.min + new Vector2(
                    (x + .5f) * bounds.width / width, (y + .5f) * bounds.height / height);
                float bestDistance = float.PositiveInfinity;
                float routePosition = 0f;
                for (int i = 0; i < segmentCount; i++)
                {
                    Vector2 delta = point - guide[i];
                    float along = Mathf.Clamp01(Vector2.Dot(delta, directions[i]) * inverseLengths[i]);
                    float distance = (delta - directions[i] * along).sqrMagnitude;
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    routePosition = i + along;
                }

                // At a crossing, ties belong to the first pass.
                int encoded = Mathf.RoundToInt(65535f * routePosition / segmentCount);
                pixels[y * width + x] = new Color32((byte)(encoded >> 8), (byte)encoded, 0, 255);
            }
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
}

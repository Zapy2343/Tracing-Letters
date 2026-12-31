using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pixels of one drawing: strokes, stamped stickers, erasing and undo. Knows nothing about the scene.
/// Positions are in pixels from the bottom left corner. Everything between Begin and Commit is one undo step.
/// </summary>
public sealed class DrawingSurface
{
    public const int UndoLimit = 12;
    public static readonly Color32 Paper = new Color32(255, 255, 255, 255);

    public readonly int Width;
    public readonly int Height;
    public readonly Color32[] Pixels;

    private readonly Color32[] before;
    private readonly List<Step> steps = new List<Step>();
    private bool open;
    private int minX, minY, maxX, maxY;

    // Only the changed rectangle is kept, so a dozen steps stay small.
    private struct Step
    {
        public int X, Y, Width, Height;
        public Color32[] Pixels;
    }

    public DrawingSurface(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = new Color32[width * height];
        before = new Color32[width * height];
        for (int i = 0; i < Pixels.Length; i++) Pixels[i] = Paper;
    }

    /// <summary>True when the pixels changed since the last upload to the screen.</summary>
    public bool Dirty { get; set; } = true;
    public bool CanUndo => steps.Count > 0;

    public bool IsBlank
    {
        get
        {
            foreach (Color32 p in Pixels)
                if (p.r != Paper.r || p.g != Paper.g || p.b != Paper.b) return false;
            return true;
        }
    }

    public void Begin()
    {
        if (open) return;
        open = true;
        Array.Copy(Pixels, before, Pixels.Length);
        minX = Width;
        minY = Height;
        maxX = maxY = -1;
    }

    public void Commit()
    {
        if (!open) return;
        open = false;
        if (maxX < minX || maxY < minY) return;
        var step = new Step { X = minX, Y = minY, Width = maxX - minX + 1, Height = maxY - minY + 1 };
        step.Pixels = new Color32[step.Width * step.Height];
        for (int y = 0; y < step.Height; y++)
            Array.Copy(before, (step.Y + y) * Width + step.X, step.Pixels, y * step.Width, step.Width);
        steps.Add(step);
        if (steps.Count > UndoLimit) steps.RemoveAt(0);
    }

    public bool Undo()
    {
        Commit();
        if (steps.Count == 0) return false;
        Step step = steps[steps.Count - 1];
        steps.RemoveAt(steps.Count - 1);
        for (int y = 0; y < step.Height; y++)
            Array.Copy(step.Pixels, y * step.Width, Pixels, (step.Y + y) * Width + step.X, step.Width);
        Dirty = true;
        return true;
    }

    /// <summary>Starts a clean page. Undo brings the old one back.</summary>
    public bool Clear()
    {
        Commit();
        if (IsBlank) return false;
        Begin();
        for (int i = 0; i < Pixels.Length; i++) Pixels[i] = Paper;
        Touch(0, 0, Width - 1, Height - 1);
        Commit();
        return true;
    }

    /// <summary>A round-ended line. Equal points make a dot. Erasing is a line in the paper color.</summary>
    public void Line(Vector2 a, Vector2 b, float radius, Color32 color)
    {
        if (!Clip(Mathf.Min(a.x, b.x) - radius - 1f, Mathf.Min(a.y, b.y) - radius - 1f,
            Mathf.Max(a.x, b.x) + radius + 1f, Mathf.Max(a.y, b.y) + radius + 1f,
            out int x0, out int y0, out int x1, out int y1)) return;

        float dx = b.x - a.x, dy = b.y - a.y;
        float length = dx * dx + dy * dy;
        float solid = radius > .5f ? (radius - .5f) * (radius - .5f) : 0f;
        float outside = (radius + .5f) * (radius + .5f);
        for (int y = y0; y <= y1; y++)
        {
            float py = y + .5f - a.y;
            for (int x = x0; x <= x1; x++)
            {
                float px = x + .5f - a.x;
                float t = length > 0f ? Mathf.Clamp01((px * dx + py * dy) / length) : 0f;
                float ox = px - t * dx, oy = py - t * dy;
                float d = ox * ox + oy * oy;
                if (d >= outside) continue;
                int i = y * Width + x;
                Pixels[i] = d <= solid ? color : Blend(Pixels[i], color, radius + .5f - Mathf.Sqrt(d));
            }
        }
        Touch(x0, y0, x1, y1);
    }

    /// <summary>Presses a square picture onto the page, centered on a point.</summary>
    public void Stamp(Color32[] picture, int pictureSize, Vector2 center, float size)
    {
        float left = center.x - size * .5f, bottom = center.y - size * .5f;
        if (!Clip(left, bottom, left + size, bottom + size, out int x0, out int y0, out int x1, out int y1)) return;
        float scale = pictureSize / size;
        for (int y = y0; y <= y1; y++)
        {
            float v = Mathf.Clamp((y + .5f - bottom) * scale - .5f, 0f, pictureSize - 1.001f);
            int v0 = (int)v;
            float fv = v - v0;
            for (int x = x0; x <= x1; x++)
            {
                float u = Mathf.Clamp((x + .5f - left) * scale - .5f, 0f, pictureSize - 1.001f);
                int u0 = (int)u;
                float fu = u - u0;
                int p = v0 * pictureSize + u0;
                Color32 color = Color32.Lerp(Color32.Lerp(picture[p], picture[p + 1], fu),
                    Color32.Lerp(picture[p + pictureSize], picture[p + pictureSize + 1], fu), fv);
                if (color.a == 0) continue;
                int i = y * Width + x;
                Pixels[i] = Blend(Pixels[i], color, color.a / 255f);
            }
        }
        Touch(x0, y0, x1, y1);
    }

    /// <summary>Puts a saved picture on the page. A picture from another screen shape is centered and cropped.</summary>
    public void Load(Color32[] picture, int width, int height)
    {
        int shiftX = (Width - width) / 2, shiftY = (Height - height) / 2;
        for (int y = Mathf.Max(0, shiftY); y < Mathf.Min(Height, shiftY + height); y++)
        for (int x = Mathf.Max(0, shiftX); x < Mathf.Min(Width, shiftX + width); x++)
            Pixels[y * Width + x] = picture[(y - shiftY) * width + x - shiftX];
        Dirty = true;
    }

    private bool Clip(float left, float bottom, float right, float top, out int x0, out int y0, out int x1, out int y1)
    {
        x0 = Mathf.Max(0, Mathf.FloorToInt(left));
        y0 = Mathf.Max(0, Mathf.FloorToInt(bottom));
        x1 = Mathf.Min(Width - 1, Mathf.CeilToInt(right));
        y1 = Mathf.Min(Height - 1, Mathf.CeilToInt(top));
        return x0 <= x1 && y0 <= y1;
    }

    private void Touch(int x0, int y0, int x1, int y1)
    {
        minX = Mathf.Min(minX, x0);
        minY = Mathf.Min(minY, y0);
        maxX = Mathf.Max(maxX, x1);
        maxY = Mathf.Max(maxY, y1);
        Dirty = true;
    }

    private static Color32 Blend(Color32 under, Color32 over, float amount)
    {
        Color32 mixed = Color32.Lerp(under, over, amount);
        mixed.a = 255;
        return mixed;
    }
}

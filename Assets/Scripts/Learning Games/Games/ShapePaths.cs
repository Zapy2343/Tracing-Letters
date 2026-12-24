using System.Collections.Generic;
using UnityEngine;

/// <summary>Local geometry shared by the shape renderer and the hand guide. Touches are followed by GuidedTrace.</summary>
public static class ShapePaths
{
    public const float Spacing = StrokeGuide.GuideSpacing;

    public readonly struct ShapeDef
    {
        public readonly string Name;
        public readonly bool Closed;
        public readonly List<Vector2> Points; // normalized -1..1

        public ShapeDef(string name, bool closed, List<Vector2> points)
        {
            Name = name;
            Closed = closed;
            Points = points;
        }
    }

    public static List<Vector2> Resample(List<Vector2> pts, float spacing)
    {
        List<Vector2> result = new List<Vector2> { pts[0] };
        float carry = 0f;
        for (int i = 1; i < pts.Count; i++)
        {
            Vector2 a = pts[i - 1];
            Vector2 b = pts[i];
            float len = Vector2.Distance(a, b);
            float d = spacing - carry;
            while (d <= len)
            {
                result.Add(Vector2.Lerp(a, b, d / len));
                d += spacing;
            }

            carry = len - (d - spacing);
        }

        if ((result[result.Count - 1] - pts[pts.Count - 1]).sqrMagnitude > 1f) result.Add(pts[pts.Count - 1]);
        return result;
    }

    public static List<ShapeDef> BuildShapes()
    {
        List<ShapeDef> list = new List<ShapeDef>();
        list.Add(new ShapeDef("Line", false, new List<Vector2> { new Vector2(-0.85f, 0f), new Vector2(0.85f, 0f) }));
        list.Add(new ShapeDef("Standing Line", false, new List<Vector2> { new Vector2(0f, 0.85f), new Vector2(0f, -0.85f) }));
        list.Add(new ShapeDef("Circle", true, Ellipse(0.8f, 0.8f, 72)));
        list.Add(new ShapeDef("Square", true, new List<Vector2> { new Vector2(-0.75f, 0.75f), new Vector2(-0.75f, -0.75f), new Vector2(0.75f, -0.75f), new Vector2(0.75f, 0.75f) }));
        list.Add(new ShapeDef("Triangle", true, new List<Vector2> { new Vector2(0f, 0.85f), new Vector2(-0.85f, -0.7f), new Vector2(0.85f, -0.7f) }));
        list.Add(new ShapeDef("Zigzag", false, new List<Vector2> { new Vector2(-0.9f, -0.35f), new Vector2(-0.45f, 0.4f), new Vector2(0f, -0.35f), new Vector2(0.45f, 0.4f), new Vector2(0.9f, -0.35f) }));
        list.Add(new ShapeDef("Rectangle", true, new List<Vector2> { new Vector2(-0.9f, 0.5f), new Vector2(-0.9f, -0.5f), new Vector2(0.9f, -0.5f), new Vector2(0.9f, 0.5f) }));
        list.Add(new ShapeDef("Wave", false, Wave()));
        list.Add(new ShapeDef("Diamond", true, new List<Vector2> { new Vector2(0f, 0.9f), new Vector2(-0.65f, 0f), new Vector2(0f, -0.9f), new Vector2(0.65f, 0f) }));
        list.Add(new ShapeDef("Oval", true, Ellipse(0.9f, 0.55f, 72)));
        list.Add(new ShapeDef("Heart", true, Heart()));
        list.Add(new ShapeDef("Star", true, new List<Vector2>(LearningUI.StarPoints(5, 0.9f, 0.4f))));
        list.Add(new ShapeDef("Spiral", false, Spiral()));
        return list;
    }

    private static List<Vector2> Ellipse(float rx, float ry, int steps)
    {
        // Starts at the top and goes counter-clockwise, the way children are taught to draw circles.
        List<Vector2> pts = new List<Vector2>();
        for (int i = 0; i < steps; i++)
        {
            float a = Mathf.PI * 0.5f + i * Mathf.PI * 2f / steps;
            pts.Add(new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry));
        }

        return pts;
    }

    private static List<Vector2> Wave()
    {
        List<Vector2> pts = new List<Vector2>();
        for (int i = 0; i <= 60; i++)
        {
            float t = i / 60f;
            pts.Add(new Vector2(Mathf.Lerp(-0.9f, 0.9f, t), Mathf.Sin(t * Mathf.PI * 3f) * 0.35f));
        }

        return pts;
    }

    private static List<Vector2> Heart()
    {
        List<Vector2> pts = new List<Vector2>();
        for (int i = 0; i < 80; i++)
        {
            float t = i * Mathf.PI * 2f / 80f;
            float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
            float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
            pts.Add(new Vector2(-x / 17.5f, (y + 2.5f) / 17.5f));
        }

        return pts;
    }

    private static List<Vector2> Spiral()
    {
        List<Vector2> pts = new List<Vector2>();
        for (int i = 0; i <= 90; i++)
        {
            float t = i / 90f;
            float a = Mathf.PI * 0.5f + t * Mathf.PI * 4.2f;
            float r = 0.1f + t * 0.75f;
            pts.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
        }

        return pts;
    }
}

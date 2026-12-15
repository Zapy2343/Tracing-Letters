using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class ColorGardenIcon : Image
{
    public enum Shape { Back, Next, Sound, Muted, Settings, Close, Lock, Play, Music, MusicMuted }
    private static readonly Dictionary<Shape, Sprite> Sprites = new();

    public static ColorGardenIcon Add(Transform parent, Shape shape, Vector2 min, Vector2 max, Color tint)
    {
        var graphic = ColorGardenUI.Region(shape.ToString(), parent, min, max).gameObject.AddComponent<ColorGardenIcon>();
        graphic.preserveAspect = true;
        graphic.color = tint;
        graphic.raycastTarget = false;
        graphic.SetShape(shape);
        return graphic;
    }

    public void SetShape(Shape shape)
    {
        if (!Sprites.TryGetValue(shape, out Sprite graphic))
        {
            var polygons = new List<Vector2[]>();
            BuildShape(polygons, shape);
            graphic = Rasterize(shape, polygons);
            Sprites.Add(shape, graphic);
        }
        sprite = graphic;
    }

    private static void BuildShape(List<Vector2[]> mesh, Shape icon)
    {
        switch (icon)
        {
            case Shape.Back:
            case Shape.Next:
                float tip = icon == Shape.Back ? .20f : .80f;
                float tail = 1f - tip;
                Line(mesh, tail, .5f, tip, .5f);
                Line(mesh, .5f, .80f, tip, .5f);
                Line(mesh, .5f, .20f, tip, .5f);
                break;
            case Shape.Sound:
            case Shape.Muted:
                Polygon(mesh, new(.13f,.35f), new(.32f,.35f), new(.52f,.19f), new(.52f,.81f), new(.32f,.65f), new(.13f,.65f));
                if (icon == Shape.Muted)
                {
                    Line(mesh, .66f, .36f, .89f, .64f, .09f);
                    Line(mesh, .89f, .36f, .66f, .64f, .09f);
                }
                else
                {
                    Arc(mesh, new(.49f,.50f), .25f, -52f, 52f);
                    Arc(mesh, new(.49f,.50f), .40f, -52f, 52f);
                }
                break;
            case Shape.Settings:
                Arc(mesh, new(.5f,.5f), .23f, 0f, 360f, .14f, 18);
                for (int i = 0; i < 8; i++)
                {
                    float radians = i * Mathf.PI / 4f;
                    var direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
                    Vector2 inner = Vector2.one * .5f + direction * .23f;
                    Vector2 outer = Vector2.one * .5f + direction * .37f;
                    Line(mesh, inner.x, inner.y, outer.x, outer.y);
                }
                break;
            case Shape.Close:
                Line(mesh, .24f, .24f, .76f, .76f, .16f);
                Line(mesh, .76f, .24f, .24f, .76f, .16f);
                break;
            case Shape.Lock:
                Arc(mesh, new(.5f,.62f), .17f, 0f, 180f);
                Polygon(mesh, new(.24f,.22f), new(.76f,.22f), new(.76f,.59f), new(.24f,.59f));
                break;
            case Shape.Play:
                Polygon(mesh, new(.29f,.18f), new(.82f,.5f), new(.29f,.82f));
                break;
            case Shape.Music:
            case Shape.MusicMuted:
                Line(mesh, .36f, .30f, .36f, .73f);
                Line(mesh, .36f, .73f, .74f, .82f, .15f);
                Line(mesh, .74f, .45f, .74f, .82f);
                Arc(mesh, new(.28f,.28f), .10f, 0f, 360f, .13f, 12);
                Arc(mesh, new(.65f,.43f), .10f, 0f, 360f, .13f, 12);
                if (icon == Shape.MusicMuted) Line(mesh, .16f, .82f, .86f, .16f, .10f);
                break;
        }
    }

    private static void Arc(List<Vector2[]> mesh, Vector2 center, float radius, float start, float end, float weight = .07f, int segments = 8)
    {
        for (int i = 0; i < segments; i++)
        {
            float from = Mathf.Lerp(start, end, (float)i / segments) * Mathf.Deg2Rad;
            float to = Mathf.Lerp(start, end, (float)(i + 1) / segments) * Mathf.Deg2Rad;
            Vector2 a = center + radius * new Vector2(Mathf.Cos(from), Mathf.Sin(from));
            Vector2 b = center + radius * new Vector2(Mathf.Cos(to), Mathf.Sin(to));
            Line(mesh, a.x, a.y, b.x, b.y, weight);
        }
    }

    private static void Line(List<Vector2[]> mesh, float x1, float y1, float x2, float y2, float weight = .11f)
    {
        var from = new Vector2(x1, y1);
        var to = new Vector2(x2, y2);
        Vector2 tangent = (to - from).normalized * (weight * .5f);
        Vector2 normal = new(-tangent.y, tangent.x);
        Polygon(mesh, from - tangent - normal, to + tangent - normal, to + tangent + normal, from - tangent + normal);
    }

    private static void Polygon(List<Vector2[]> mesh, params Vector2[] points) => mesh.Add(points);

    private static Sprite Rasterize(Shape icon, List<Vector2[]> polygons)
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Color Garden " + icon,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int coverage = 0;
            for (int sy = 0; sy < 2; sy++)
            for (int sx = 0; sx < 2; sx++)
            {
                var sample = new Vector2((x + (sx + .5f) * .5f) / size, (y + (sy + .5f) * .5f) / size);
                foreach (var polygon in polygons)
                {
                    if (!Inside(polygon, sample)) continue;
                    coverage++;
                    break;
                }
            }
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(coverage * 255 / 4));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite graphic = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect);
        graphic.hideFlags = HideFlags.HideAndDontSave;
        return graphic;
    }

    private static bool Inside(Vector2[] polygon, Vector2 sample)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[j];
            if ((a.y > sample.y) == (b.y > sample.y)) continue;
            float edge = a.x + (b.x - a.x) * (sample.y - a.y) / (b.y - a.y);
            if (sample.x < edge) inside = !inside;
        }
        return inside;
    }
}

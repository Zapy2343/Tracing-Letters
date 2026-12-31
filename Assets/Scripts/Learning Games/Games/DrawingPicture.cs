using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stickers and tool icons for the drawing board, painted from simple shapes. Imported sprites are not readable
/// at runtime, and a sticker has to become pixels of the drawing so that the eraser works on it.
/// </summary>
public sealed class DrawingPicture
{
    public const int Size = 160;

    public readonly string Name;
    private readonly Layer[] layers;
    private Color32[] pixels;
    private Sprite sprite;

    // Shapes use -1 to 1 on both axes, like LearningUI.ShapeSprite. Later layers cover earlier ones.
    private struct Layer
    {
        public Color32 Color;
        public Func<Vector2, bool> Inside;
    }

    private DrawingPicture(string name, params Layer[] layers)
    {
        Name = name;
        this.layers = layers;
    }

    public Color32[] Pixels => pixels ?? (pixels = Paint());

    public Sprite Sprite
    {
        get
        {
            if (sprite != null) return sprite;
            Texture2D texture = LearningUI.NewTexture(Size, Size, "Drawing " + Name);
            texture.SetPixels32(Pixels);
            texture.Apply(false, false);
            sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(.5f, .5f), 100f);
            sprite.name = "Drawing " + Name;
            return sprite;
        }
    }

    private int LayerAt(float x, float y)
    {
        var p = new Vector2(x / Size * 2f - 1f, y / Size * 2f - 1f);
        for (int i = layers.Length - 1; i >= 0; i--)
            if (layers[i].Inside(p)) return i;
        return -1;
    }

    private Color32[] Paint()
    {
        const int samples = 3;
        // Empty pixels are transparent white, so scaled edges do not turn dark.
        var empty = new Color32(255, 255, 255, 0);
        var top = new int[Size * Size];
        for (int i = 0; i < top.Length; i++) top[i] = LayerAt(i % Size + .5f, i / Size + .5f);

        var result = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            int at = y * Size + x, layer = top[at];
            bool edge = (x > 0 && top[at - 1] != layer) || (x < Size - 1 && top[at + 1] != layer) ||
                (y > 0 && top[at - Size] != layer) || (y < Size - 1 && top[at + Size] != layer);
            if (!edge)
            {
                result[at] = layer < 0 ? empty : layers[layer].Color;
                continue;
            }

            // Only edges need the extra samples.
            int r = 0, g = 0, b = 0, hits = 0;
            for (int s = 0; s < samples * samples; s++)
            {
                int hit = LayerAt(x + (s % samples + .5f) / samples, y + (s / samples + .5f) / samples);
                if (hit < 0) continue;
                Color32 c = layers[hit].Color;
                r += c.r;
                g += c.g;
                b += c.b;
                hits++;
            }
            result[at] = hits == 0 ? empty
                : new Color32((byte)(r / hits), (byte)(g / hits), (byte)(b / hits), (byte)(hits * 255 / (samples * samples)));
        }
        return result;
    }

    // ---------- Shapes ----------

    private static readonly Color32 Dark = new Color32(52, 48, 78, 255);
    private static readonly Color32 White = new Color32(255, 255, 255, 255);
    private static readonly Color32 Red = new Color32(255, 82, 96, 255);
    private static readonly Color32 Orange = new Color32(255, 150, 50, 255);
    private static readonly Color32 Yellow = new Color32(255, 207, 51, 255);
    private static readonly Color32 Green = new Color32(76, 190, 92, 255);
    private static readonly Color32 Blue = new Color32(58, 150, 245, 255);
    private static readonly Color32 Purple = new Color32(158, 104, 235, 255);
    private static readonly Color32 Pink = new Color32(255, 130, 185, 255);
    private static readonly Color32 Brown = new Color32(150, 95, 60, 255);

    private static Layer Shape(Color32 color, Func<Vector2, bool> inside) => new Layer { Color = color, Inside = inside };

    private static Layer Oval(Color32 color, float x, float y, float rx, float ry, float turn = 0f) => Shape(color, p =>
    {
        Vector2 q = LearningUI.Rotate(new Vector2(p.x - x, p.y - y), -turn);
        return q.x * q.x / (rx * rx) + q.y * q.y / (ry * ry) <= 1f;
    });

    private static Layer Dot(Color32 color, float x, float y, float r) => Oval(color, x, y, r, r);

    private static Layer Poly(Color32 color, params float[] xy)
    {
        var points = new Vector2[xy.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
        return Poly(color, points);
    }

    // Many pixels go through this, so it skips far points early and reads the array directly.
    private static Layer Poly(Color32 color, Vector2[] points)
    {
        float left = 1f, right = -1f, bottom = 1f, top = -1f;
        foreach (Vector2 point in points)
        {
            left = Mathf.Min(left, point.x);
            right = Mathf.Max(right, point.x);
            bottom = Mathf.Min(bottom, point.y);
            top = Mathf.Max(top, point.y);
        }
        return Shape(color, p =>
        {
            if (p.x < left || p.x > right || p.y < bottom || p.y > top) return false;
            bool inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                Vector2 a = points[i], b = points[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        });
    }

    // The lower part of a ring.
    private static Layer Smile(Color32 color, float x, float y, float r, float thickness) => Shape(color, p =>
    {
        var q = new Vector2(p.x - x, p.y - y);
        return q.y < -r * .35f && Mathf.Abs(q.magnitude - r) <= thickness * .5f;
    });

    private static Layer Arch(Color32 color, float r) => Shape(color, p =>
        p.y >= -.5f && new Vector2(p.x, p.y + .5f).magnitude <= r);

    // ---------- Stickers ----------

    private static DrawingPicture[] stickers;

    public static IReadOnlyList<DrawingPicture> Stickers => stickers ?? (stickers = new[]
    {
        MakeStar(),
        new DrawingPicture("Heart", Shape(Red, p => LearningUI.InsideHeart(p * 1.12f)), Oval(new Color32(255, 170, 178, 255), -.42f, .34f, .13f, .2f, -35f)),
        MakeFlower(),
        MakeSun(),
        new DrawingPicture("Rainbow", Arch(Red, .96f), Arch(Orange, .83f), Arch(Yellow, .7f), Arch(Green, .57f), Arch(Blue, .44f), Arch(Purple, .31f),
            Arch(White, .18f), Dot(new Color32(206, 230, 250, 255), -.72f, -.5f, .22f), Dot(new Color32(206, 230, 250, 255), -.45f, -.5f, .24f),
            Dot(new Color32(206, 230, 250, 255), .72f, -.5f, .22f), Dot(new Color32(206, 230, 250, 255), .45f, -.5f, .24f)),
        new DrawingPicture("Butterfly", Oval(Purple, -.46f, .36f, .46f, .4f, -35f), Oval(Purple, .46f, .36f, .46f, .4f, 35f),
            Oval(Pink, -.38f, -.38f, .34f, .36f, 30f), Oval(Pink, .38f, -.38f, .34f, .36f, -30f),
            Dot(Yellow, -.52f, .4f, .17f), Dot(Yellow, .52f, .4f, .17f), Dot(White, -.4f, -.4f, .12f), Dot(White, .4f, -.4f, .12f),
            Oval(Dark, -.13f, .78f, .035f, .2f, 25f), Oval(Dark, .13f, .78f, .035f, .2f, -25f), Oval(Dark, 0f, 0f, .1f, .62f)),
        new DrawingPicture("Fish", Poly(Orange, .4f, 0f, .95f, .5f, .95f, -.5f), Poly(Orange, -.3f, .35f, .25f, .78f, .3f, .3f),
            Oval(Orange, -.15f, 0f, .75f, .5f), Oval(Yellow, .18f, 0f, .09f, .42f), Oval(Yellow, -.12f, 0f, .09f, .47f),
            Dot(White, -.55f, .12f, .15f), Dot(Dark, -.58f, .12f, .08f), Smile(Dark, -.68f, -.02f, .2f, .06f)),
        new DrawingPicture("Cat", Poly(Orange, -.82f, .92f, -.8f, .1f, -.1f, .55f), Poly(Orange, .82f, .92f, .8f, .1f, .1f, .55f),
            Poly(Pink, -.7f, .72f, -.68f, .3f, -.34f, .52f), Poly(Pink, .7f, .72f, .68f, .3f, .34f, .52f),
            Oval(Orange, 0f, -.1f, .85f, .75f), Oval(White, 0f, -.42f, .42f, .3f), Oval(Dark, -.36f, .06f, .1f, .15f), Oval(Dark, .36f, .06f, .1f, .15f),
            Dot(White, -.33f, .12f, .04f), Dot(White, .39f, .12f, .04f), Poly(Pink, -.12f, -.2f, .12f, -.2f, 0f, -.34f),
            Smile(Dark, -.12f, -.34f, .13f, .05f), Smile(Dark, .12f, -.34f, .13f, .05f)),
        new DrawingPicture("Tree", Poly(Brown, -.13f, -.2f, .13f, -.2f, .18f, -.95f, -.18f, -.95f), Dot(Green, 0f, .42f, .5f), Dot(Green, -.42f, .06f, .42f),
            Dot(Green, .42f, .06f, .42f), Dot(Red, -.38f, .12f, .1f), Dot(Red, .3f, .4f, .1f), Dot(Red, .42f, -.12f, .1f), Dot(Red, -.08f, .62f, .1f)),
        new DrawingPicture("House", Poly(Yellow, -.66f, .15f, .66f, .15f, .66f, -.88f, -.66f, -.88f), Poly(Red, -.92f, .1f, .92f, .1f, 0f, .92f),
            Poly(Brown, -.18f, -.3f, .18f, -.3f, .18f, -.88f, -.18f, -.88f), Dot(Yellow, .1f, -.6f, .04f),
            Poly(Blue, -.53f, -.08f, -.27f, -.08f, -.27f, -.36f, -.53f, -.36f), Poly(Blue, .27f, -.08f, .53f, -.08f, .53f, -.36f, .27f, -.36f))
    });

    private static DrawingPicture MakeStar()
    {
        return new DrawingPicture("Star", Poly(Yellow, LearningUI.StarPoints(5, .98f, .5f)),
            Oval(Dark, -.17f, .1f, .055f, .09f), Oval(Dark, .17f, .1f, .055f, .09f), Smile(Dark, 0f, -.02f, .2f, .06f),
            Dot(Orange, -.32f, -.08f, .07f), Dot(Orange, .32f, -.08f, .07f));
    }

    private static DrawingPicture MakeFlower()
    {
        var layers = new List<Layer>();
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            layers.Add(Dot(Pink, Mathf.Cos(a) * .58f, Mathf.Sin(a) * .58f, .36f));
        }
        layers.Add(Dot(Yellow, 0f, 0f, .36f));
        layers.Add(Dot(Dark, -.12f, .07f, .045f));
        layers.Add(Dot(Dark, .12f, .07f, .045f));
        layers.Add(Smile(Dark, 0f, 0f, .16f, .05f));
        return new DrawingPicture("Flower", layers.ToArray());
    }

    private static DrawingPicture MakeSun()
    {
        return new DrawingPicture("Sun", Poly(Orange, LearningUI.StarPoints(12, .98f, .66f)), Dot(Yellow, 0f, 0f, .62f),
            Dot(Dark, -.22f, .12f, .07f), Dot(Dark, .22f, .12f, .07f), Smile(Dark, 0f, .02f, .3f, .07f),
            Dot(Orange, -.4f, -.08f, .08f), Dot(Orange, .4f, -.08f, .08f));
    }

    // ---------- Tool icons ----------

    private static readonly Color32 Silver = new Color32(200, 210, 224, 255);

    public static readonly DrawingPicture Pencil = new DrawingPicture("Pencil",
        Poly(new Color32(255, 222, 178, 255), -.9f, -.9f, -.34f, -.72f, -.72f, -.34f), Poly(Dark, -.9f, -.9f, -.7f, -.835f, -.835f, -.7f),
        Poly(Yellow, -.34f, -.72f, -.72f, -.34f, .32f, .7f, .7f, .32f), Poly(Orange, -.34f, -.72f, -.47f, -.59f, .57f, .45f, .7f, .32f),
        Poly(Silver, .32f, .7f, .7f, .32f, .8f, .42f, .42f, .8f), Poly(Pink, .42f, .8f, .8f, .42f, .96f, .62f, .62f, .96f));

    public static readonly DrawingPicture Eraser = new DrawingPicture("Eraser",
        Poly(Silver, -.95f, -.72f, .95f, -.72f, .95f, -.84f, -.95f, -.84f),
        Poly(White, -.85f, -.18f, -.3f, -.72f, .02f, -.4f, -.53f, .14f), Poly(Pink, -.53f, .14f, .02f, -.4f, .85f, .43f, .3f, .97f),
        Poly(new Color32(232, 98, 158, 255), -.12f, -.26f, .02f, -.4f, .85f, .43f, .71f, .57f));

    public static readonly DrawingPicture UndoArrow = new DrawingPicture("Undo",
        Shape(Blue, p =>
        {
            var q = new Vector2(p.x - .08f, p.y + .12f);
            return Mathf.Abs(q.magnitude - .6f) <= .15f && (q.y > 0f || q.x > 0f);
        }),
        Poly(Blue, -.98f, .02f, -.06f, .02f, -.52f, -.58f));

    public static readonly DrawingPicture NewPage = new DrawingPicture("New page",
        Poly(Silver, -.68f, .95f, .3f, .95f, .72f, .53f, .72f, -.95f, -.68f, -.95f),
        Poly(White, -.58f, .85f, .24f, .85f, .62f, .47f, .62f, -.85f, -.58f, -.85f), Poly(Silver, .24f, .85f, .24f, .47f, .62f, .47f),
        Poly(Green, -.1f, .28f, .14f, .28f, .14f, -.52f, -.1f, -.52f), Poly(Green, -.38f, 0f, .42f, 0f, .42f, -.24f, -.38f, -.24f));

    /// <summary>A multicolored disc for the rainbow crayon.</summary>
    public static readonly DrawingPicture Wheel = MakeWheel();

    private static DrawingPicture MakeWheel()
    {
        Color32[] slices = { Red, Orange, Yellow, Green, Blue, Purple };
        var layers = new Layer[slices.Length];
        for (int i = 0; i < slices.Length; i++)
        {
            int slice = i;
            layers[i] = Shape(slices[i], p => p.magnitude <= .98f &&
                Mathf.Min(5, (int)((Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2f) + .5f) * 6f)) == slice);
        }
        return new DrawingPicture("Rainbow crayon", layers);
    }
}

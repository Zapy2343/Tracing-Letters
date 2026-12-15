using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class ColorGardenUI
{
    public static readonly Color32 Ink = new(23, 50, 87, 255);
    public static readonly Color32 Cream = new(255, 253, 242, 255);
    public static readonly Color32 Teal = new(0, 112, 124, 255);
    public static readonly Color32 Coral = new(198, 62, 78, 255);
    public static readonly Color32 Mint = new(188, 243, 221, 255);
    public static readonly Color32 Lilac = new(224, 213, 255, 255);
    public static readonly Color32 Yellow = new(255, 228, 132, 255);
    public static readonly Color32 Sky = new(185, 229, 255, 255);
    public static readonly Color32 Peach = new(255, 214, 184, 255);
    public static readonly Color32 Rose = new(255, 202, 226, 255);

    private static Sprite roundedTile;
    private static Sprite buttonTile;
    private static readonly Color32[] BubbleColors = { Mint, Yellow, Lilac, Peach, Rose };
    private static readonly Sprite[] bubbleShells = new Sprite[BubbleColors.Length];

    public static Sprite BubbleShell(int paletteIndex = -1)
    {
        int index = paletteIndex < 0 ? Random.Range(0, bubbleShells.Length) : paletteIndex % bubbleShells.Length;
        if (bubbleShells[index] != null) return bubbleShells[index];

        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "Color Garden bubble shell",
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        var center = new Vector2(63.5f, 63.5f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector2 offset = new Vector2(x, y) - center;
            float radius = offset.magnitude;
            float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(55f, 60f, radius));
            float shine = 1f - Mathf.Clamp01(Vector2.Distance(offset, new Vector2(-28f, 32f)) / 15f);
            Color color = Color.Lerp(BubbleColors[index], Color.white, Mathf.Max(rim * .94f, shine));
            color.a = Mathf.Clamp01((62f - radius) * .8f);
            pixels[y * size + x] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), Vector2.one * .5f);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return bubbleShells[index] = sprite;
    }

    public static RectTransform Region(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    public static Image Panel(RectTransform rect, Color tint, bool raycast = false)
    {
        Image image = rect.GetComponent<Image>();
        if (image == null) image = rect.gameObject.AddComponent<Image>();
        image.sprite = RoundedTile;
        image.overrideSprite = null;
        image.material = null;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
        image.preserveAspect = false;
        image.color = tint;
        image.raycastTarget = raycast;
        return image;
    }

    public static void StyleButton(Button button, Color tint)
    {
        if (button == null) return;
        Image face = Panel((RectTransform)button.transform, tint, true);
        if (buttonTile == null) buttonTile = MakeTile(true);
        face.sprite = buttonTile;
        StyleDepth(face);
        button.targetGraphic = face;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(.92f, 1f, 1f);
        colors.selectedColor = new Color(.77f, .95f, 1f);
        colors.pressedColor = new Color(.67f, .78f, .82f);
        colors.disabledColor = new Color(.65f, .72f, .73f, .55f);
        colors.fadeDuration = .08f;
        button.colors = colors;

        var press = button.GetComponent<ColorGardenButtonDepth>();
        if (press == null) press = button.gameObject.AddComponent<ColorGardenButtonDepth>();
        press.Bind(face.GetComponent<Shadow>());
    }

    public static void StyleDepth(Image image)
    {
        Shadow depth = image.GetComponent<Shadow>();
        if (depth == null) depth = image.gameObject.AddComponent<Shadow>();
        depth.effectColor = new Color32(17, 77, 99, 77);
        depth.effectDistance = new Vector2(0f, -8f);
    }

    public static TMP_Text Label(string name, Transform parent, Vector2 min, Vector2 max, string text, float size, Color tint)
    {
        var label = Region(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.color = tint;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    private static Sprite RoundedTile => roundedTile != null ? roundedTile : roundedTile = MakeTile(false);

    private static Sprite MakeTile(bool button)
    {
        const int size = 96;
        const float radius = 24f;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = button ? "Color Garden button face" : "Color Garden rounded surface",
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float cornerX = Mathf.Max(0f, Mathf.Abs(x + .5f - size * .5f) - (size * .5f - radius));
            float cornerY = Mathf.Max(0f, Mathf.Abs(y + .5f - size * .5f) - (size * .5f - radius));
            float alpha = Mathf.Clamp01(radius + .1f - Mathf.Sqrt(cornerX * cornerX + cornerY * cornerY));
            byte shade = button ? (byte)(y < 9 ? 184 : Mathf.Lerp(232f, 255f, (float)y / size)) : (byte)255;
            pixels[y * size + x] = new Color32(shade, shade, shade, (byte)(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100f, 0, SpriteMeshType.FullRect, Vector4.one * radius);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}

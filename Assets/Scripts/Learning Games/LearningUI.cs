using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Small code-only UI kit shared by the learning games: rects, rounded panels, text, buttons,
/// generated sprites and simple tweens. Everything is built at runtime so no prefabs are needed.
/// </summary>
public static class LearningUI
{
    public static TMP_FontAsset Font;
    private static LearningGamesContent theme;
    public static void UseTheme(LearningGamesContent content)
    {
        theme = content;
        Font = content.font;
    }

    public static void StyleCard(Image face, int index)
    {
        if (theme == null || theme.gameButtons == null || theme.gameButtons.Length == 0) return;
        Sprite sprite = theme.gameButtons[index % theme.gameButtons.Length];
        if (sprite == null) return;
        face.sprite = sprite;
        face.color = Color.white;
        face.type = Image.Type.Sliced;
        face.pixelsPerUnitMultiplier = 1.28f;
    }

    public static readonly Color Ink = new Color32(31, 58, 106, 255);
    public static readonly Color White = Color.white;
    public static readonly Color Good = new Color(0.36f, 0.82f, 0.45f, 1f);
    public static readonly Color Bad = new Color(1f, 0.45f, 0.45f, 1f);

    public static readonly Color[] Palette =
    {
        new Color(1f, 0.55f, 0.62f, 1f),
        new Color(1f, 0.72f, 0.3f, 1f),
        new Color(0.45f, 0.8f, 0.45f, 1f),
        new Color(0.38f, 0.7f, 1f, 1f),
        new Color(0.66f, 0.52f, 1f, 1f),
        new Color(0.3f, 0.82f, 0.8f, 1f),
        new Color(1f, 0.6f, 0.85f, 1f)
    };

    // ---------- Rects ----------

    internal static int LayoutVersion { get; private set; }

    public static RectTransform NewRect(string name, Transform parent)
    {
        LayoutVersion++;
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static RectTransform Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    public static RectTransform Anchor(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static RectTransform Place(RectTransform rt, Vector2 anchoredPosition, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = anchoredPosition;
        return rt;
    }

    // ---------- Graphics ----------

    public static Image AddImage(Transform parent, string name, Sprite sprite, Color color, bool raycast = false)
    {
        RectTransform rt = NewRect(name, parent);
        Image image = rt.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycast;
        if (sprite != null && sprite.border != Vector4.zero)
        {
            image.type = Image.Type.Sliced;
        }

        return image;
    }

    public static Image AddPanel(Transform parent, string name, Color color, float cornerScale = 1f, bool raycast = false)
    {
        Image image = AddImage(parent, name, theme != null && theme.panel != null ? theme.panel : RoundedSprite, color, raycast);
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = Mathf.Max(0.05f, 1f / Mathf.Max(0.05f, cornerScale));
        return image;
    }

    public static Image AddBoard(Transform parent, string name, bool raycast = false)
    {
        Image board = AddPanel(parent, name, new Color32(255, 251, 231, 251), 1f, raycast);
        Shadow edge = board.gameObject.AddComponent<Shadow>();
        edge.effectColor = new Color32(236, 166, 48, 255);
        edge.effectDistance = new Vector2(0, -8);
        return board;
    }

    public static Image AddGlyph(Transform parent, string name, Sprite sprite, Color? tint = null)
    {
        Image image = AddImage(parent, name, sprite, tint ?? Color.white);
        image.preserveAspect = true;
        return image;
    }

    public static TextMeshProUGUI AddText(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        RectTransform rt = NewRect(name, parent);
        TextMeshProUGUI tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (Font != null) tmp.font = Font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.raycastTarget = false;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMax = size;
        tmp.fontSizeMin = Mathf.Max(12f, size * 0.4f);
        return tmp;
    }

    /// <summary>Rounded, colored button with a label, a soft shadow and a press bounce.</summary>
    public static Button AddButton(Transform parent, string name, string label, Color color, Action onClick, float fontSize = 56f)
    {
        Image shadow = AddPanel(parent, name, new Color(0f, 0f, 0f, 0f), 1f, false);
        RectTransform root = shadow.rectTransform;

        Image drop = AddPanel(root, "Shadow", new Color(0.06f, 0.25f, 0.45f, 0.28f));
        Stretch(drop.rectTransform);
        drop.rectTransform.offsetMin = new Vector2(0f, -10f);
        drop.rectTransform.offsetMax = new Vector2(0f, -10f);

        Image face = AddPanel(root, "Face", color, 1f, true);
        Stretch(face.rectTransform);

        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        button.transition = Selectable.Transition.None;
        if (onClick != null) button.onClick.AddListener(() => onClick());
        root.gameObject.AddComponent<LearningPressBounce>();

        if (!string.IsNullOrEmpty(label))
        {
            TextMeshProUGUI text = AddText(face.rectTransform, "Label", label, fontSize, Color.white);
            Stretch(text.rectTransform, 8f);
            AddOutline(text);
        }

        return button;
    }

    public static void AddOutline(TextMeshProUGUI text)
    {
        if (text == null) return;
        Shadow shadow = text.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.2f, 0.08f, 0.35f, 0.35f);
        shadow.effectDistance = new Vector2(0f, -4f);
    }

    public static Color PaletteColor(int index)
    {
        return Palette[((index % Palette.Length) + Palette.Length) % Palette.Length];
    }

    public static Color Lighten(Color c, float t)
    {
        Color r = Color.Lerp(c, Color.white, t);
        r.a = c.a;
        return r;
    }

    public static Color Darken(Color c, float t)
    {
        Color r = Color.Lerp(c, new Color(0.12f, 0.05f, 0.25f, 1f), t);
        r.a = c.a;
        return r;
    }

    public static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            T tmp = list[i];
            list[i] = list[j];
            list[j] = tmp;
        }
    }

    public static void DestroyChildren(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            var child = t.GetChild(i).gameObject;
            if (Application.isPlaying)
            {
                child.transform.SetParent(null, false);
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
            else UnityEngine.Object.DestroyImmediate(child);
        }
    }

    // ---------- Generated sprites ----------

    private static Sprite roundedSprite;
    private static Sprite circleSprite;
    private static Sprite softCircleSprite;
    private static Sprite bubbleSprite;
    private static readonly Dictionary<string, Sprite> shapeSprites = new Dictionary<string, Sprite>();

    /// <summary>White 9-sliced rounded rectangle (corner radius 32 px).</summary>
    public static Sprite RoundedSprite
    {
        get
        {
            if (roundedSprite == null)
            {
                const int size = 96;
                const float radius = 32f;
                Texture2D tex = NewTexture(size, size, "Rounded");
                Color32[] px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                        float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                        float a = Mathf.Clamp01(radius - d + 0.5f);
                        px[y * size + x] = new Color(1f, 1f, 1f, a);
                    }
                }

                tex.SetPixels32(px);
                tex.Apply(false, false);
                roundedSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                roundedSprite.name = "Generated Rounded";
            }

            return roundedSprite;
        }
    }

    public static Sprite CircleSprite
    {
        get
        {
            if (circleSprite == null)
            {
                circleSprite = ShapeSprite("circle", 128, p => p.magnitude <= 0.98f ? 1f : 0f);
            }

            return circleSprite;
        }
    }

    /// <summary>Radial soft glow, good for sparkles and shadows.</summary>
    public static Sprite SoftCircleSprite
    {
        get
        {
            if (softCircleSprite == null)
            {
                softCircleSprite = ShapeSprite("soft", 64, p => Mathf.Clamp01(1f - p.magnitude) * Mathf.Clamp01(1f - p.magnitude));
            }

            return softCircleSprite;
        }
    }

    /// <summary>Glassy bubble shell, same look as the bubble pop menu.</summary>
    public static Sprite BubbleSprite
    {
        get
        {
            if (theme != null && theme.bubble != null) return theme.bubble;
            if (bubbleSprite == null)
            {
                const int textureSize = 128;
                Texture2D texture = NewTexture(textureSize, textureSize, "Generated Bubble");
                Vector2 center = new Vector2((textureSize - 1) * 0.5f, (textureSize - 1) * 0.5f);
                float radius = textureSize * 0.47f;
                float innerRadius = radius * 0.7f;
                Color32[] px = new Color32[textureSize * textureSize];
                for (int y = 0; y < textureSize; y++)
                {
                    for (int x = 0; x < textureSize; x++)
                    {
                        Vector2 point = new Vector2(x, y);
                        float distance = Vector2.Distance(point, center);
                        float fill = Mathf.InverseLerp(radius, innerRadius, distance);
                        float outline = Mathf.Clamp01(1f - Mathf.Abs(distance - (radius - 2f)) / 4f);
                        float highlight = Mathf.Clamp01(1f - Vector2.Distance(point, center + new Vector2(-24f, 26f)) / 16f);
                        Color color = new Color(1f, 1f, 1f, 0.3f * fill + 0.12f);
                        color = Color.Lerp(color, new Color(1f, 1f, 1f, 0.9f), highlight * 0.85f);
                        color.a = Mathf.Max(color.a, outline * 0.8f);
                        if (distance > radius) color = Color.clear;
                        px[y * textureSize + x] = color;
                    }
                }

                texture.SetPixels32(px);
                texture.Apply(false, false);
                bubbleSprite = Sprite.Create(texture, new Rect(0f, 0f, textureSize, textureSize), new Vector2(0.5f, 0.5f), textureSize);
                bubbleSprite.name = "Generated Bubble";
            }

            return bubbleSprite;
        }
    }

    public static Sprite StarSprite => ShapeSprite("star", 128, p => InsidePolygon(p, StarPoints(5, 0.96f, 0.45f)) ? 1f : 0f);
    public static Sprite HeartSprite => ShapeSprite("heart", 128, p => InsideHeart(p) ? 1f : 0f);
    public static Sprite DiamondSprite => ShapeSprite("diamond", 128, p => Mathf.Abs(p.x) * 1.1f + Mathf.Abs(p.y) * 0.9f <= 0.95f ? 1f : 0f);
    public static Sprite TriangleSprite => ShapeSprite("triangle", 128, p => InsidePolygon(p, new[] { new Vector2(0f, 0.92f), new Vector2(0.92f, -0.8f), new Vector2(-0.92f, -0.8f) }) ? 1f : 0f);

    /// <summary>A round fruit with a leaf: body is tinted, leaf stays green because it is a separate sprite.</summary>
    public static Sprite FruitSprite => ShapeSprite("fruit", 128, p =>
    {
        Vector2 q = new Vector2(p.x * 0.95f, (p.y + 0.08f) * 1.05f);
        float body = q.magnitude <= 0.82f ? 1f : 0f;
        float dent = new Vector2(p.x, p.y - 0.82f).magnitude < 0.2f ? 0f : 1f;
        return body * dent;
    });

    public static Sprite LeafSprite => ShapeSprite("leaf", 64, p =>
    {
        Vector2 q = Rotate(p, -35f);
        return (q.x * q.x) / 0.8f + (q.y * q.y) / 0.12f <= 1f ? 1f : 0f;
    });

    public static Sprite BalloonSprite => ShapeSprite("balloon", 128, p =>
    {
        Vector2 q = new Vector2(p.x / 0.72f, (p.y - 0.12f) / 0.84f);
        if (q.magnitude <= 1f) return 1f;
        // little knot at the bottom
        return InsidePolygon(p, new[] { new Vector2(0f, -0.74f), new Vector2(0.1f, -0.92f), new Vector2(-0.1f, -0.92f) }) ? 1f : 0f;
    });

    public static Sprite FlowerSprite => ShapeSprite("flower", 128, p =>
    {
        float angle = Mathf.Atan2(p.y, p.x);
        float r = 0.62f + 0.3f * Mathf.Abs(Mathf.Cos(angle * 2.5f));
        return p.magnitude <= r ? 1f : 0f;
    });

    public static Sprite ShapeSprite(string key, int size, Func<Vector2, float> alphaAt)
    {
        if (shapeSprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        Texture2D tex = NewTexture(size, size, key);
        Color32[] px = new Color32[size * size];
        const int ss = 3; // supersampling for smooth edges
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float sum = 0f;
                for (int sy = 0; sy < ss; sy++)
                {
                    for (int sx = 0; sx < ss; sx++)
                    {
                        Vector2 p = new Vector2(
                            ((x + (sx + 0.5f) / ss) / size) * 2f - 1f,
                            ((y + (sy + 0.5f) / ss) / size) * 2f - 1f);
                        sum += alphaAt(p);
                    }
                }

                px[y * size + x] = new Color(1f, 1f, 1f, sum / (ss * ss));
            }
        }

        tex.SetPixels32(px);
        tex.Apply(false, false);
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = "Generated " + key;
        shapeSprites[key] = sprite;
        return sprite;
    }

    public static Texture2D NewTexture(int w, int h, string name)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        return tex;
    }

    public static Vector2[] StarPoints(int tips, float outer, float inner)
    {
        Vector2[] pts = new Vector2[tips * 2];
        for (int i = 0; i < tips * 2; i++)
        {
            float a = Mathf.PI * 0.5f + i * Mathf.PI / tips;
            float r = i % 2 == 0 ? outer : inner;
            pts[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        return pts;
    }

    public static bool InsidePolygon(Vector2 p, IList<Vector2> poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    public static bool InsideHeart(Vector2 p)
    {
        float x = p.x * 1.2f;
        float y = p.y * 1.25f + 0.25f;
        float a = x * x + y * y - 1f;
        return a * a * a - x * x * y * y * y <= 0f;
    }

    public static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r);
        float s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    // ---------- Tweens ----------

    public static IEnumerator ScaleTo(Transform t, Vector3 to, float duration, bool overshoot = false)
    {
        if (t == null) yield break;
        Vector3 from = t.localScale;
        float e = 0f;
        while (e < duration && t != null)
        {
            e += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(e / duration);
            float eased = overshoot ? EaseOutBack(k) : 1f - (1f - k) * (1f - k);
            t.localScale = Vector3.LerpUnclamped(from, to, eased);
            yield return null;
        }

        if (t != null) t.localScale = to;
    }

    public static IEnumerator MoveTo(RectTransform t, Vector2 to, float duration)
    {
        if (t == null) yield break;
        Vector2 from = t.anchoredPosition;
        float e = 0f;
        while (e < duration && t != null)
        {
            e += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(e / duration);
            float eased = k * k * (3f - 2f * k);
            t.anchoredPosition = Vector2.LerpUnclamped(from, to, eased);
            yield return null;
        }

        if (t != null) t.anchoredPosition = to;
    }

    public static IEnumerator Punch(Transform t, float amount = 0.18f, float duration = 0.3f)
    {
        if (t == null) yield break;
        Vector3 baseScale = t.localScale;
        float e = 0f;
        while (e < duration && t != null)
        {
            e += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(e / duration);
            t.localScale = baseScale * (1f + Mathf.Sin(k * Mathf.PI) * amount);
            yield return null;
        }

        if (t != null) t.localScale = baseScale;
    }

    public static IEnumerator Shake(RectTransform t, float distance = 22f, float duration = 0.35f)
    {
        if (t == null) yield break;
        Vector2 start = t.anchoredPosition;
        float e = 0f;
        while (e < duration && t != null)
        {
            e += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(e / duration);
            t.anchoredPosition = start + new Vector2(Mathf.Sin(k * Mathf.PI * 6f) * distance * (1f - k), 0f);
            yield return null;
        }

        if (t != null) t.anchoredPosition = start;
    }

    public static IEnumerator Fade(CanvasGroup g, float to, float duration)
    {
        if (g == null) yield break;
        float from = g.alpha;
        float e = 0f;
        while (e < duration && g != null)
        {
            e += Time.unscaledDeltaTime;
            g.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(e / duration));
            yield return null;
        }

        if (g != null) g.alpha = to;
    }

    public static float EaseOutBack(float k)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
    }
}

/// <summary>Squishes a button a little while it is held, like the rest of the app's buttons.</summary>
public class LearningPressBounce : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public float pressedScale = 0.92f;
    private Vector3 baseScale = Vector3.one;
    private bool pressed;

    private void Awake()
    {
        baseScale = transform.localScale;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        Selectable s = GetComponent<Selectable>();
        if (s != null && !s.interactable) return;
        pressed = true;
        transform.localScale = baseScale * pressedScale;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        Release();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Release();
    }

    private void Release()
    {
        if (!pressed) return;
        pressed = false;
        transform.localScale = baseScale;
    }
}

/// <summary>Gently bobs or spins a decoration so screens feel alive.</summary>
public class LearningFloat : MonoBehaviour
{
    public float amplitude = 10f;
    public float speed = 1.2f;
    public float spin;
    private RectTransform rt;
    private Vector2 start;
    private float seed;

    private void Start()
    {
        rt = transform as RectTransform;
        start = rt != null ? rt.anchoredPosition : Vector2.zero;
        seed = UnityEngine.Random.Range(0f, 10f);
    }

    private void Update()
    {
        if (rt == null) return;
        rt.anchoredPosition = start + new Vector2(0f, Mathf.Sin((Time.unscaledTime + seed) * speed) * amplitude);
        if (spin != 0f) rt.Rotate(0f, 0f, spin * Time.unscaledDeltaTime);
    }
}

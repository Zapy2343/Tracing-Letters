using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Only authored differences are serialized. A generated question, shuffled letter,
// score or progress value must never become the template for the next round.
[Serializable]
public sealed class LearningLayoutEdit
{
    public string path;
    public Vector2 offset, resize, anchorMin, anchorMax, pivot;
    public bool anchors, changePivot, rotate, tint, replaceSprite, changeFont, changeSize, changeText, align;
    public Quaternion rotation;
    public Color color;
    public Sprite sprite;
    public TMP_FontAsset font;
    public float size;
    public TextAlignmentOptions alignment;
    public string original, text;

    public void Apply(RectTransform rect)
    {
        if (anchors) { rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; }
        if (changePivot) rect.pivot = pivot;
        if (rotate) rect.localRotation = rotation;
        rect.anchoredPosition += offset;
        rect.sizeDelta += resize;
        var graphic = rect.GetComponent<Graphic>();
        if (graphic == null) return;
        if (tint) graphic.color = color;
        if (replaceSprite && graphic is Image image) image.sprite = sprite;
        if (graphic is TMP_Text label)
        {
            if (changeFont) label.font = font;
            if (changeSize)
            {
                label.fontSizeMin = Mathf.Min(label.fontSizeMin, size);
                label.fontSizeMax = size;
                label.fontSize = size;
            }
            if (align) label.alignment = alignment;
            if (changeText && label.text == original) label.text = text;
        }
    }
}

public partial class LearningGamesApp
{
    public int PreviewVariant { get; private set; }
    private int layoutVersion = -1;
    private readonly Dictionary<string, RectTransform> applied = new Dictionary<string, RectTransform>();

    private string LayoutCaption(TMP_Text label, string value)
    {
        // The same toolbar survives page changes. Match its source text every time.
        if (Application.isPlaying)
            foreach (var edit in content.layoutEdits)
                if (edit.changeText && edit.original == value && Resolve(edit.path) == label.rectTransform)
                    return edit.text;
        return value;
    }

    private void ForgetScreenLayout()
    {
        // Background and toolbar survive navigation. Never add their offsets twice.
        layoutVersion = -1;
    }

    private void LateUpdate()
    {
        if (layoutVersion == LearningUI.LayoutVersion || canvasRoot == null || content == null) return;
        layoutVersion = LearningUI.LayoutVersion;
        ApplyLayout();
    }

    private void ApplyLayout()
    {
        foreach (var edit in content.layoutEdits)
        {
            if (applied.TryGetValue(edit.path, out var last) && last != null && last.IsChildOf(canvasRoot)) continue;
            var node = Resolve(edit.path);
            if (node == null) continue;
            edit.Apply(node);
            applied[edit.path] = node;
        }
    }

    // Names plus same-name ordinal keep repeated choices separate even when
    // an unrelated decoration is added or a score badge is absent.
    private RectTransform Resolve(string path)
    {
        RectTransform parent = canvasRoot;
        foreach (string part in path.Split('/'))
        {
            int split = part.LastIndexOf('#');
            if (split < 0 || !int.TryParse(part.Substring(split + 1), out int ordinal)) return null;
            string name = part.Substring(0, split);
            RectTransform found = null;
            foreach (Transform child in parent)
                if (child.name == name && ordinal-- == 0) { found = child as RectTransform; break; }
            if (found == null) return null;
            parent = found;
        }
        return parent;
    }

#if UNITY_EDITOR
    public enum LayoutPage { Hub, Sets, Game, BubbleLevels, Celebration }
    private Dictionary<string, LearningLayoutSnapshot> previewDefaults;
    private Dictionary<string, LearningLayoutSnapshot> previewShown;
    public bool HasLayoutPreview => previewDefaults != null && canvasRoot != null;
    public RectTransform PreviewRoot => HasLayoutPreview ? canvasRoot : null;

    public void PreviewLayout(LayoutPage page, LearningGameKind kind, LearningSetId id, int variant)
    {
        if (Application.isPlaying || !gameObject.scene.IsValid()) return;
        if (page == LayoutPage.Game && kind == LearningGameKind.ClassicBubblePop)
            page = LayoutPage.BubbleLevels;
        if (content == null) content = LearningGamesContent.Load();
        if (content == null) return;
        ClearPreview();
        var state = UnityEngine.Random.state;
        try
        {
            UnityEngine.Random.InitState(103);
            PreviewVariant = variant;
            hubPosition = 1f;
            applied.Clear();
            LearningUI.UseTheme(content);
            BuildCanvas();
            canvasRoot.name = "Learning layout preview";
            canvasRoot.gameObject.hideFlags = HideFlags.DontSave;
            Canvas.ForceUpdateCanvases();
            var set = content.GetSet(id);
            switch (page)
            {
                case LayoutPage.Hub: ShowHub(); break;
                case LayoutPage.Sets: OpenGame(kind); break;
                case LayoutPage.BubbleLevels: ShowBubbleLevels(set); break;
                case LayoutPage.Game: StartGame(kind, GameUsesSets(kind) ? set : null); break;
                case LayoutPage.Celebration:
                    ShowHub();
                    CelebrateRoutine("Great job!", 3, null, 0f).MoveNext();
                    break;
            }
            Canvas.ForceUpdateCanvases();
            previewDefaults = LearningLayoutSnapshot.Capture(canvasRoot);
            ApplyLayout();
            Canvas.ForceUpdateCanvases();
            previewShown = LearningLayoutSnapshot.Capture(canvasRoot);
        }
        finally { UnityEngine.Random.state = state; }
    }

    public bool LayoutChanged()
    {
        if (!HasLayoutPreview) return false;
        foreach (var pair in LearningLayoutSnapshot.Capture(canvasRoot))
            if (previewShown.TryGetValue(pair.Key, out var original) && pair.Value.Difference(original, pair.Key) != null) return true;
        return false;
    }

    public bool ResetElement(Transform selected)
    {
        if (!HasLayoutPreview || selected == null || !selected.IsChildOf(canvasRoot)) return false;
        int index = content.layoutEdits.FindIndex(e => Resolve(e.path) == selected);
        if (index < 0) return false;
        UnityEditor.Undo.RecordObject(content, "Reset layout element");
        content.layoutEdits.RemoveAt(index);
        UnityEditor.EditorUtility.SetDirty(content);
        if (UnityEditor.EditorUtility.IsPersistent(content)) UnityEditor.AssetDatabase.SaveAssetIfDirty(content);
        return true;
    }

    public int SaveLayout()
    {
        if (!HasLayoutPreview || Application.isPlaying) return 0;
        Canvas.ForceUpdateCanvases();
        var now = LearningLayoutSnapshot.Capture(canvasRoot);
        UnityEditor.Undo.RecordObject(content, "Edit learning layouts");
        int changed = 0;
        foreach (var pair in now)
        {
            if (!previewDefaults.TryGetValue(pair.Key, out var initial) ||
                !previewShown.TryGetValue(pair.Key, out var shown) || pair.Value.Difference(shown, pair.Key) == null) continue;
            var edit = pair.Value.Difference(initial, pair.Key);
            content.layoutEdits.RemoveAll(e => e.path == pair.Key);
            if (edit != null) content.layoutEdits.Add(edit);
            changed++;
        }
        previewShown = now;
        UnityEditor.EditorUtility.SetDirty(content);
        if (UnityEditor.EditorUtility.IsPersistent(content)) UnityEditor.AssetDatabase.SaveAssetIfDirty(content);
        return changed;
    }
#endif
}

#if UNITY_EDITOR
internal sealed class LearningLayoutSnapshot
{
    private Vector2 position, size, min, max, pivot;
    private Quaternion rotation;
    private Color color;
    private Sprite sprite;
    private TMP_FontAsset font;
    private float fontSize;
    private string text;
    private TextAlignmentOptions alignment;

    public static Dictionary<string, LearningLayoutSnapshot> Capture(RectTransform root)
    {
        var result = new Dictionary<string, LearningLayoutSnapshot>();
        Visit(root, "", result);
        return result;
    }

    private static void Visit(RectTransform parent, string prefix, Dictionary<string, LearningLayoutSnapshot> result)
    {
        var counts = new Dictionary<string, int>();
        foreach (Transform child in parent)
        {
            if (!(child is RectTransform rect)) continue;
            counts.TryGetValue(rect.name, out int ordinal);
            counts[rect.name] = ordinal + 1;
            string path = prefix + rect.name + "#" + ordinal;
            var value = new LearningLayoutSnapshot
            {
                position = rect.anchoredPosition, size = rect.sizeDelta, min = rect.anchorMin,
                max = rect.anchorMax, pivot = rect.pivot, rotation = rect.localRotation
            };
            var graphic = rect.GetComponent<Graphic>();
            if (graphic != null) value.color = graphic.color;
            if (graphic is Image image) value.sprite = image.sprite;
            if (graphic is TMP_Text label)
            {
                value.font = label.font;
                value.fontSize = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
                value.text = label.text;
                value.alignment = label.alignment;
            }
            result.Add(path, value);
            Visit(rect, path + "/", result);
        }
    }

    public LearningLayoutEdit Difference(LearningLayoutSnapshot baseline, string path)
    {
        var edit = new LearningLayoutEdit
        {
            path = path, offset = position - baseline.position, resize = size - baseline.size,
            anchors = min != baseline.min || max != baseline.max, anchorMin = min, anchorMax = max,
            changePivot = pivot != baseline.pivot, pivot = pivot,
            rotate = rotation != baseline.rotation, rotation = rotation,
            tint = color != baseline.color, color = color,
            replaceSprite = sprite != baseline.sprite && (sprite == null || UnityEditor.EditorUtility.IsPersistent(sprite)),
            changeFont = font != baseline.font && UnityEditor.EditorUtility.IsPersistent(font),
            changeSize = fontSize != baseline.fontSize, size = fontSize,
            changeText = text != baseline.text, original = baseline.text, text = text,
            align = alignment != baseline.alignment, alignment = alignment
        };
        if (edit.replaceSprite) edit.sprite = sprite;
        if (edit.changeFont) edit.font = font;
        return edit.offset != Vector2.zero || edit.resize != Vector2.zero || edit.anchors || edit.changePivot ||
            edit.rotate || edit.tint || edit.replaceSprite || edit.changeFont || edit.changeSize || edit.changeText || edit.align
            ? edit : null;
    }
}
#endif

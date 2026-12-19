using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Base for every game in the Learning Games scene. The app creates the game's root rect (the area under the top bar),
/// adds the game component to it and calls <see cref="Begin"/>.
/// </summary>
public abstract class LearningMiniGame : MonoBehaviour
{
    protected LearningGamesApp App { get; private set; }
    protected RectTransform Root { get; private set; }
    protected LearningSet Set { get; private set; }
    protected LearningGameKind Kind { get; private set; }
    protected LearningGamesContent Content => App != null ? App.Content : null;

    /// <summary>Index of the round being played, starting at 0. Rounds go on until the child leaves.</summary>
    protected int Round { get; set; }

    public void Begin(LearningGamesApp app, RectTransform root, LearningSet set, LearningGameKind kind)
    {
        App = app;
        Root = root;
        Set = set;
        Kind = kind;
        Round = Application.isPlaying ? 0 : app.PreviewVariant;
        OnBegin();
    }

    protected abstract void OnBegin();

    /// <summary>Size of the play area in canvas units.</summary>
    protected Vector2 AreaSize
    {
        get
        {
            Rect r = Root.rect;
            if (r.width > 1f && r.height > 1f) return r.size;
            Vector2 reference = App != null ? App.ReferenceResolution : new Vector2(1920f, 1080f);
            return new Vector2(reference.x, reference.y - 200f);
        }
    }

    protected void ClearRoot()
    {
        LearningUI.DestroyChildren(Root);
    }

    private static string KeyFor(LearningGameKind kind, LearningSet set) =>
        "learning_games_progress_" + (int)kind + "_" + (set != null ? ((int)set.id).ToString() : "none");
    protected string ProgressKey => KeyFor(Kind, Set);

    protected int CurrentItemIndex() => CurrentItemIndex(Kind, Set);

    public static int CurrentItemIndex(LearningGameKind kind, LearningSet set)
    {
        int count = set != null ? Mathf.Max(1, set.Count) : 1;
        int index = PlayerPrefs.GetInt(KeyFor(kind, set), 0);
        if (index < 0 || index >= count) index = 0;
        return index;
    }

    protected void AdvanceItemIndex(int index)
    {
        PlayerPrefs.SetInt(ProgressKey, (index + 1) % Mathf.Max(1, Set?.Count ?? 1));
    }

    protected int TakeNextItemIndex()
    {
        if (!Application.isPlaying) return 0;
        int index = CurrentItemIndex();
        AdvanceItemIndex(index);
        return index;
    }

    protected void Win(int stars, Action next, string message = null)
    {
        if (message == null)
        {
            string[] cheers = { "Great job!", "Well done!", "Super!", "Amazing!", "You did it!", "Wonderful!" };
            message = cheers[UnityEngine.Random.Range(0, cheers.Length)];
        }

        App.Celebrate(message, stars, next);
    }

    protected Vector2 ScreenToLocal(RectTransform space, PointerEventData eventData)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(space, eventData.position, eventData.pressEventCamera, out Vector2 local);
        return local;
    }

    /// <summary>Picks <paramref name="count"/> distinct indexes in [0, total), always including <paramref name="mustInclude"/> when it is >= 0.</summary>
    protected static List<int> PickDistinct(int total, int count, int mustInclude = -1)
    {
        List<int> pool = new List<int>();
        for (int i = 0; i < total; i++)
        {
            if (i != mustInclude) pool.Add(i);
        }

        LearningUI.Shuffle(pool);
        List<int> result = new List<int>();
        if (mustInclude >= 0) result.Add(mustInclude);
        for (int i = 0; i < pool.Count && result.Count < count; i++) result.Add(pool[i]);
        LearningUI.Shuffle(result);
        return result;
    }

    /// <summary>White card with a glyph centered inside.</summary>
    protected Image MakeGlyphCard(Transform parent, string name, Sprite glyph, Vector2 position, Vector2 size, Color cardColor, float padding = 18f)
    {
        Image card = LearningUI.AddPanel(parent, name, cardColor, 1f, true);
        LearningUI.Place(card.rectTransform, position, size);
        Image shadow = LearningUI.AddPanel(card.rectTransform, "Shadow", new Color32(26, 76, 132, 74));
        LearningUI.Stretch(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(0f, -10f);
        shadow.rectTransform.offsetMax = new Vector2(0f, -10f);
        shadow.transform.SetAsFirstSibling();
        // Shadow must sit behind the card, so move it out to the parent right before the card.
        shadow.transform.SetParent(parent, true);
        shadow.transform.SetSiblingIndex(card.transform.GetSiblingIndex());
        shadow.gameObject.AddComponent<FollowTarget>().target = card.rectTransform;

        Image paper = LearningUI.AddPanel(card.rectTransform, "Paper inset", new Color32(255, 253, 243, 239));
        LearningUI.Stretch(paper.rectTransform, Mathf.Min(10f, padding * .5f));
        Image g = LearningUI.AddGlyph(card.rectTransform, "Glyph", glyph);
        LearningUI.Stretch(g.rectTransform, padding);
        return card;
    }
}

/// <summary>Keeps a decoration (like a drop shadow) glued to another rect and alive only while it is.</summary>
public class FollowTarget : MonoBehaviour
{
    public RectTransform target;
    public Vector2 offset = new Vector2(0f, -10f);
    private RectTransform self;

    private void LateUpdate()
    {
        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        if (self == null) self = (RectTransform)transform;
        self.gameObject.SetActive(target.gameObject.activeInHierarchy);
        self.anchorMin = target.anchorMin;
        self.anchorMax = target.anchorMax;
        self.pivot = target.pivot;
        self.sizeDelta = target.sizeDelta;
        self.anchoredPosition = target.anchoredPosition + offset;
        self.localScale = target.localScale;
        self.localRotation = target.localRotation;
    }
}

/// <summary>A speaker drawn from basic shapes, used on "play sound" buttons.</summary>
public static class SpeakerIcon
{
    public static void Build(RectTransform parent, Color color)
    {
        Image body = LearningUI.AddImage(parent, "Speaker Body", LearningUI.RoundedSprite, color);
        body.type = Image.Type.Sliced;
        body.pixelsPerUnitMultiplier = 4f;
        LearningUI.Anchor(body.rectTransform, new Vector2(0.24f, 0.4f), new Vector2(0.38f, 0.6f));

        Image cone = LearningUI.AddImage(parent, "Speaker Cone", LearningUI.ShapeSprite("cone", 64, p =>
            LearningUI.InsidePolygon(p, new[] { new Vector2(-1f, -0.35f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 0.35f) }) ? 1f : 0f), color);
        LearningUI.Anchor(cone.rectTransform, new Vector2(0.33f, 0.28f), new Vector2(0.52f, 0.72f));

        for (int i = 0; i < 2; i++)
        {
            float r = 0.18f + i * 0.13f;
            Image wave = LearningUI.AddImage(parent, "Wave", LearningUI.ShapeSprite("wave" + i, 128, p =>
            {
                float d = p.magnitude;
                float angle = Mathf.Abs(Mathf.Atan2(p.y, p.x));
                return d > 0.78f && d < 0.98f && p.x > 0f && angle < 0.9f ? 1f : 0f;
            }), color);
            LearningUI.Anchor(wave.rectTransform, new Vector2(0.5f - r, 0.5f - r), new Vector2(0.5f + r, 0.5f + r));
            wave.rectTransform.anchoredPosition = new Vector2(10f, 0f);
        }
    }
}

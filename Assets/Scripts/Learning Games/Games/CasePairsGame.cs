using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Big & small letters: connect each uppercase letter to its lowercase partner by dragging a line
/// (or tapping one, then the other). Matched pairs stay joined with a colored UILine.
/// </summary>
public class CasePairsGame : LearningMiniGame
{
    private const string StartKey = "learning_games_case_pairs_start";

    private LearningSet upper;
    private LearningSet lower;
    private RectTransform linesLayer;
    private RectTransform cardsLayer;
    private UILine dragLine;
    private CasePairCard dragFrom;
    private CasePairCard selected;
    private readonly List<CasePairCard> cards = new List<CasePairCard>();
    private int pairs;
    private int matched;
    private int mistakes;

    protected override void OnBegin()
    {
        upper = Content.GetSet(LearningSetId.Uppercase);
        lower = Content.GetSet(LearningSetId.Lowercase);
        if (upper == null || lower == null || upper.Count == 0 || lower.Count == 0)
        {
            App.SetInstruction("Letters are missing. Rebuild the Learning Games content.");
            return;
        }

        NewRound();
    }

    private void NewRound()
    {
        StopAllCoroutines();
        ClearRoot();
        cards.Clear();
        dragFrom = null;
        selected = null;
        matched = 0;
        mistakes = 0;
        App.SetInstruction("Join each big letter to its small letter!");

        int total = Mathf.Min(upper.Count, lower.Count);
        pairs = Mathf.Min(Round < 2 ? 4 : 5, total);
        int start = PlayerPrefs.GetInt(StartKey, 0);
        if (start < 0 || start >= total) start = 0;
        if (Application.isPlaying) PlayerPrefs.SetInt(StartKey, (start + pairs) % total);

        List<int> letters = new List<int>();
        for (int i = 0; i < pairs; i++) letters.Add((start + i) % total);
        List<int> lowerOrder = new List<int>(letters);
        // Shuffle until at least one letter moved, so the columns never line up exactly.
        for (int guard = 0; guard < 10; guard++)
        {
            LearningUI.Shuffle(lowerOrder);
            bool same = true;
            for (int i = 0; i < letters.Count; i++)
            {
                if (letters[i] != lowerOrder[i]) same = false;
            }

            if (!same || pairs < 2) break;
        }

        Vector2 area = AreaSize;
        float colX = Mathf.Min(area.x * .23f, 435f);
        var board = LearningUI.AddBoard(Root, "Matching board");
        LearningUI.Place(board.rectTransform, Vector2.zero, new Vector2(colX * 2 + 310f, area.y - 32f));
        linesLayer = LearningUI.Stretch(LearningUI.NewRect("Lines", Root));
        cardsLayer = LearningUI.Stretch(LearningUI.NewRect("Cards", Root));

        float cardSize = Mathf.Min(166f, (area.y - 140f) / pairs - 18f);
        float gap = cardSize + 18f;
        BuildColumnHeader(new Vector2(-colX, area.y * .5f - 65f), new Color32(255, 220, 156, 255), "Big");
        BuildColumnHeader(new Vector2(colX, area.y * .5f - 65f), new Color32(174, 229, 255, 255), "Small");

        for (int i = 0; i < pairs; i++)
        {
            float y = ((pairs - 1) * 0.5f - i) * gap - 38f;
            cards.Add(BuildCard(true, letters[i], new Vector2(-colX, y), cardSize, i));
            cards.Add(BuildCard(false, lowerOrder[i], new Vector2(colX, y), cardSize, i));
        }

        RectTransform dl = LearningUI.Stretch(LearningUI.NewRect("Drag Line", linesLayer));
        dragLine = dl.gameObject.AddComponent<UILine>();
        dragLine.thickness = 14f;
        dragLine.color = new Color(0.35f, 0.2f, 0.6f, 0.6f);
        dragLine.raycastTarget = false;
    }

    private void BuildColumnHeader(Vector2 pos, Color tint, string text)
    {
        var tab = LearningUI.AddPanel(Root, text, tint);
        LearningUI.Place(tab.rectTransform, pos, new Vector2(242f, 68f));
        var label = LearningUI.AddText(tab.transform, "Title", text, 44f, LearningUI.Ink);
        LearningUI.Stretch(label.rectTransform);
    }

    private CasePairCard BuildCard(bool isUpper, int index, Vector2 pos, float size, int order)
    {
        LearningSet set = isUpper ? upper : lower;
        Color tint = isUpper ? new Color32(255, 166, 46, 255) : new Color32(55, 166, 244, 255);
        Image card = MakeGlyphCard(cardsLayer, isUpper ? "Upper" : "Lower", set.Get(index).glyph, pos, new Vector2(size, size), tint, size * 0.12f);
        Image letter = card.transform.Find("Glyph").GetComponent<Image>();
        letter.material = Content.lessonLetter;
        letter.color = LearningUI.Ink;
        CasePairCard c = card.gameObject.AddComponent<CasePairCard>();
        c.Init(this, isUpper, index, card);

        // Small connector dot on the inner side.
        Image dot = LearningUI.AddGlyph(card.rectTransform, "Dot", LearningUI.CircleSprite, LearningUI.Darken(tint, 0.22f));
        LearningUI.Place(dot.rectTransform, new Vector2((isUpper ? 0.5f : -0.5f) * size, 0f), new Vector2(30f, 30f));

        if (!Application.isPlaying) return c;
        card.rectTransform.localScale = Vector3.zero;
        StartCoroutine(PopIn(card.rectTransform, order * 0.06f));
        return c;
    }

    private IEnumerator PopIn(Transform t, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        yield return LearningUI.ScaleTo(t, Vector3.one, 0.3f, true);
    }

    private Vector2 Anchor(CasePairCard card)
    {
        RectTransform rt = card.Rect;
        return rt.anchoredPosition + new Vector2((card.IsUpper ? 0.5f : -0.5f) * rt.sizeDelta.x, 0f);
    }

    // ---------- input from cards

    public void BeginLink(CasePairCard card, PointerEventData eventData)
    {
        if (card.Matched || App.IsCelebrating) return;
        dragFrom = card;
        App.PlayVoice((card.IsUpper ? upper : lower).Get(card.Index).sound);
        StartCoroutine(LearningUI.Punch(card.Rect, 0.08f, 0.2f));
    }

    public void DragLink(PointerEventData eventData)
    {
        if (dragFrom == null || dragLine == null) return;
        dragLine.points.Clear();
        dragLine.points.Add(Anchor(dragFrom));
        dragLine.points.Add(ScreenToLocal(linesLayer, eventData));
        dragLine.SetVerticesDirty();
    }

    public void EndLink(PointerEventData eventData)
    {
        CasePairCard from = dragFrom;
        dragFrom = null;
        if (dragLine != null)
        {
            dragLine.points.Clear();
            dragLine.SetVerticesDirty();
        }

        if (from == null || from.Matched || App.IsCelebrating) return;

        GameObject hit = eventData.pointerCurrentRaycast.gameObject;
        CasePairCard over = hit != null ? hit.GetComponentInParent<CasePairCard>() : null;
        if (over != null && over != from && !over.Matched)
        {
            Select(null);
            TryPair(from, over);
            return;
        }

        // Plain tap: select, or complete a pair with the previously selected card.
        if (selected == null || selected == from)
        {
            Select(selected == from ? null : from);
        }
        else if (selected.IsUpper != from.IsUpper)
        {
            CasePairCard a = selected;
            Select(null);
            TryPair(a, from);
        }
        else
        {
            Select(from);
        }
    }

    private void Select(CasePairCard card)
    {
        if (selected != null) selected.SetHighlight(false);
        selected = card;
        if (selected != null) selected.SetHighlight(true);
    }

    private void TryPair(CasePairCard a, CasePairCard b)
    {
        if (a.IsUpper == b.IsUpper || a.Index != b.Index)
        {
            mistakes++;
            App.PlaySfx(Content.wrongClip, 0.7f);
            StartCoroutine(LearningUI.Shake(a.Rect, 14f, 0.3f));
            StartCoroutine(LearningUI.Shake(b.Rect, 14f, 0.3f));
            return;
        }

        CasePairCard up = a.IsUpper ? a : b;
        CasePairCard low = a.IsUpper ? b : a;
        Color color = LearningUI.PaletteColor(matched);
        up.SetMatched(color);
        low.SetMatched(color);

        RectTransform lr = LearningUI.Stretch(LearningUI.NewRect("Match Line", linesLayer));
        UILine line = lr.gameObject.AddComponent<UILine>();
        line.thickness = 18f;
        line.color = color;
        line.raycastTarget = false;
        StartCoroutine(GrowLine(line, Anchor(up), Anchor(low)));

        matched++;
        App.PlaySfx(Content.correctClip);
        App.PlayVoice(upper.Get(up.Index).sound);
        App.Sparkle(cardsLayer, low.Rect.anchoredPosition, color);
        StartCoroutine(LearningUI.Punch(up.Rect, 0.15f, 0.3f));
        StartCoroutine(LearningUI.Punch(low.Rect, 0.15f, 0.3f));

        if (matched >= pairs) StartCoroutine(Finish());
    }

    private IEnumerator GrowLine(UILine line, Vector2 from, Vector2 to)
    {
        float t = 0f;
        const float duration = 0.25f;
        while (t < duration && line != null)
        {
            t += Time.unscaledDeltaTime;
            line.points.Clear();
            line.points.Add(from);
            line.points.Add(Vector2.Lerp(from, to, Mathf.Clamp01(t / duration)));
            line.SetVerticesDirty();
            yield return null;
        }
    }

    private IEnumerator Finish()
    {
        yield return new WaitForSecondsRealtime(0.9f);
        Round++;
        Win(mistakes == 0 ? 3 : (mistakes <= 2 ? 2 : 1), NewRound);
    }
}

/// <summary>A letter card in the Big & Small game. Forwards drags and taps to the game.</summary>
public class CasePairCard : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public bool IsUpper { get; private set; }
    public int Index { get; private set; }
    public bool Matched { get; private set; }
    public RectTransform Rect { get; private set; }

    private CasePairsGame game;
    private Image image;
    private Color baseColor;
    private Image highlight;

    public void Init(CasePairsGame owner, bool isUpper, int index, Image cardImage)
    {
        game = owner;
        IsUpper = isUpper;
        Index = index;
        image = cardImage;
        baseColor = cardImage.color;
        Rect = cardImage.rectTransform;
    }

    public void OnPointerDown(PointerEventData eventData) => game.BeginLink(this, eventData);
    public void OnDrag(PointerEventData eventData) => game.DragLink(eventData);
    public void OnPointerUp(PointerEventData eventData) => game.EndLink(eventData);

    public void SetHighlight(bool on)
    {
        if (Matched) return;
        if (on && highlight == null)
        {
            highlight = LearningUI.AddPanel(Rect, "Highlight", new Color(1f, 0.8f, 0.2f, 0.45f));
            LearningUI.Stretch(highlight.rectTransform, -10f);
            highlight.transform.SetAsFirstSibling();
        }

        if (highlight != null) highlight.gameObject.SetActive(on);
        image.color = on ? LearningUI.Lighten(new Color(1f, 0.85f, 0.4f, 1f), 0.5f) : baseColor;
    }

    public void SetMatched(Color color)
    {
        SetHighlight(false);
        Matched = true;
        image.color = LearningUI.Lighten(color, 0.6f);
        image.raycastTarget = true;
    }
}

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Memory cards: flip two cards at a time and find the matching letters. Grows from 3 to 6 pairs.
/// </summary>
public class MemoryCardsGame : LearningMiniGame
{
    private class Card
    {
        public int ItemIndex;
        public RectTransform Rect;
        public GameObject Front;
        public GameObject Back;
        public Button Button;
        public bool FaceUp;
        public bool Matched;
    }

    private readonly List<Card> cards = new List<Card>();
    private Card first;
    private Card second;
    private bool busy;
    private int pairs;
    private int matched;
    private int moves;
    private TextMeshProUGUI movesText;

    protected override void OnBegin()
    {
        NewBoard();
    }

    private void NewBoard()
    {
        StopAllCoroutines();
        ClearRoot();
        cards.Clear();
        first = second = null;
        busy = false;
        matched = 0;
        moves = 0;
        App.SetInstruction("Flip two cards. Can you find the pairs?");

        pairs = Round == 0 ? 3 : (Round == 1 ? 4 : 6);
        pairs = Mathf.Min(pairs, Set.Count);

        // Take a run of letters so each board teaches neighbours from the set.
        int start = TakeNextItemIndex();
        List<int> itemIndexes = new List<int>();
        for (int i = 0; i < pairs; i++) itemIndexes.Add((start + i) % Set.Count);
        List<int> deck = new List<int>();
        foreach (int i in itemIndexes)
        {
            deck.Add(i);
            deck.Add(i);
        }

        LearningUI.Shuffle(deck);

        int count = deck.Count;
        int cols = count <= 6 ? 3 : (count <= 8 ? 4 : 4);
        int rows = Mathf.CeilToInt(count / (float)cols);
        Vector2 area = AreaSize;
        float maxW = (area.x - 420f) / cols;
        float maxH = (area.y - 60f) / rows;
        float cardH = Mathf.Min(maxH - 24f, (maxW - 24f) * 1.25f, 300f);
        float cardW = cardH / 1.25f;
        float gapX = cardW + 34f;
        float gapY = cardH + 28f;

        for (int i = 0; i < count; i++)
        {
            int r = i / cols;
            int c = i % cols;
            int inRow = Mathf.Min(cols, count - r * cols);
            Vector2 pos = new Vector2((c - (inRow - 1) * 0.5f) * gapX, ((rows - 1) * 0.5f - r) * gapY - 10f);
            cards.Add(BuildCard(deck[i], pos, new Vector2(cardW, cardH), i));
        }

        // Moves counter on the left.
        Image movesPill = LearningUI.AddPanel(Root, "Moves", new Color(1f, 1f, 1f, 0.9f));
        LearningUI.Place(movesPill.rectTransform, new Vector2(-area.x * 0.5f + 170f, 0f), new Vector2(240f, 150f));
        TextMeshProUGUI title = LearningUI.AddText(movesPill.rectTransform, "Title", "Tries", 36f, LearningUI.Ink);
        LearningUI.Anchor(title.rectTransform, new Vector2(0f, 0.55f), new Vector2(1f, 0.95f));
        movesText = LearningUI.AddText(movesPill.rectTransform, "Count", "0", 64f, LearningUI.Ink);
        LearningUI.Anchor(movesText.rectTransform, new Vector2(0f, 0.05f), new Vector2(1f, 0.6f));

        StartCoroutine(Preview());
    }

    private Card BuildCard(int itemIndex, Vector2 pos, Vector2 size, int order)
    {
        Card card = new Card { ItemIndex = itemIndex };
        Image root = LearningUI.AddImage(Root, "Card", null, new Color(0f, 0f, 0f, 0f), true);
        card.Rect = root.rectTransform;
        LearningUI.Place(card.Rect, pos, size);

        Image shadow = LearningUI.AddPanel(card.Rect, "Shadow", new Color(0.2f, 0.08f, 0.35f, 0.2f));
        LearningUI.Stretch(shadow.rectTransform);
        shadow.rectTransform.offsetMin = new Vector2(0f, -10f);
        shadow.rectTransform.offsetMax = new Vector2(0f, -10f);

        // Back
        Color backColor = Set.color;
        Image back = LearningUI.AddPanel(card.Rect, "Back", backColor);
        LearningUI.Stretch(back.rectTransform);
        Image inner = LearningUI.AddPanel(back.rectTransform, "Inner", LearningUI.Lighten(backColor, 0.25f));
        LearningUI.Stretch(inner.rectTransform, 14f);
        Image star = LearningUI.AddGlyph(back.rectTransform, "Star", LearningUI.StarSprite, new Color(1f, 1f, 1f, 0.85f));
        LearningUI.Place(star.rectTransform, Vector2.zero, Vector2.one * size.x * 0.55f);
        TextMeshProUGUI q = LearningUI.AddText(back.rectTransform, "?", "?", 64f, backColor);
        LearningUI.Place(q.rectTransform, new Vector2(0f, -4f), Vector2.one * size.x * 0.4f);
        card.Back = back.gameObject;

        // Front
        Image front = LearningUI.AddPanel(card.Rect, "Front", Color.white);
        LearningUI.Stretch(front.rectTransform);
        Image glyph = LearningUI.AddGlyph(front.rectTransform, "Glyph", Set.Get(itemIndex).glyph);
        LearningUI.Stretch(glyph.rectTransform, size.x * 0.1f);
        card.Front = front.gameObject;
        card.Front.SetActive(false);

        card.Button = root.gameObject.AddComponent<Button>();
        card.Button.transition = Selectable.Transition.None;
        card.Button.onClick.AddListener(() => OnCardTapped(card));
        root.gameObject.AddComponent<LearningPressBounce>().pressedScale = 0.95f;

        card.Rect.localScale = Vector3.zero;
        StartCoroutine(PopIn(card.Rect, order * 0.05f));
        return card;
    }

    private IEnumerator PopIn(Transform t, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        yield return LearningUI.ScaleTo(t, Vector3.one, 0.3f, true);
    }

    /// <summary>Quick peek at all cards at the start of the first easy boards.</summary>
    private IEnumerator Preview()
    {
        busy = true;
        yield return new WaitForSecondsRealtime(0.6f + cards.Count * 0.05f);
        if (Round < 2)
        {
            foreach (Card c in cards) StartCoroutine(Flip(c, true, false));
            yield return new WaitForSecondsRealtime(1.6f);
            foreach (Card c in cards) StartCoroutine(Flip(c, false, false));
            yield return new WaitForSecondsRealtime(0.35f);
        }

        busy = false;
    }

    private void OnCardTapped(Card card)
    {
        if (busy || card.FaceUp || card.Matched || App.IsCelebrating) return;
        StartCoroutine(Flip(card, true, true));
        App.PlayVoice(Set.Get(card.ItemIndex).sound);

        if (first == null)
        {
            first = card;
            return;
        }

        second = card;
        moves++;
        if (movesText != null) movesText.text = moves.ToString();
        StartCoroutine(CheckPair());
    }

    private IEnumerator CheckPair()
    {
        busy = true;
        yield return new WaitForSecondsRealtime(0.55f);
        if (first.ItemIndex == second.ItemIndex)
        {
            first.Matched = second.Matched = true;
            App.PlaySfx(Content.cardMatchClip != null ? Content.cardMatchClip : Content.correctClip);
            foreach (Card c in new[] { first, second })
            {
                StartCoroutine(LearningUI.Punch(c.Rect, 0.15f, 0.35f));
                App.Sparkle(Root, c.Rect.anchoredPosition, LearningUI.Good);
                Image frontImg = c.Front.GetComponent<Image>();
                if (frontImg != null) frontImg.color = new Color(0.86f, 1f, 0.86f, 1f);
            }

            matched++;
            first = second = null;
            busy = false;
            if (matched >= pairs)
            {
                yield return new WaitForSecondsRealtime(0.6f);
                int stars = moves <= pairs + 1 ? 3 : (moves <= pairs * 2 ? 2 : 1);
                Round++;
                Win(stars, NewBoard);
            }
        }
        else
        {
            App.PlaySfx(Content.wrongClip, 0.6f);
            StartCoroutine(LearningUI.Shake(first.Rect, 14f, 0.3f));
            StartCoroutine(LearningUI.Shake(second.Rect, 14f, 0.3f));
            yield return new WaitForSecondsRealtime(0.75f);
            StartCoroutine(Flip(first, false, false));
            StartCoroutine(Flip(second, false, false));
            yield return new WaitForSecondsRealtime(0.3f);
            first = second = null;
            busy = false;
        }
    }

    private IEnumerator Flip(Card card, bool faceUp, bool sound)
    {
        if (card.Rect == null) yield break;
        if (sound) App.PlaySfx(Content.cardFlipClip, 0.7f);
        card.FaceUp = faceUp;
        const float half = 0.13f;
        float t = 0f;
        while (t < half && card.Rect != null)
        {
            t += Time.unscaledDeltaTime;
            card.Rect.localScale = new Vector3(Mathf.Lerp(1f, 0f, t / half), 1f, 1f);
            yield return null;
        }

        if (card.Rect == null) yield break;
        card.Front.SetActive(faceUp);
        card.Back.SetActive(!faceUp);
        t = 0f;
        while (t < half && card.Rect != null)
        {
            t += Time.unscaledDeltaTime;
            card.Rect.localScale = new Vector3(Mathf.Lerp(0f, 1f, t / half), 1f, 1f);
            yield return null;
        }

        if (card.Rect != null) card.Rect.localScale = Vector3.one;
    }
}

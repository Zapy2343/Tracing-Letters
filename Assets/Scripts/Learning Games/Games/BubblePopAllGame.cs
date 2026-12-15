using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bubble pop for every set (क ख, vowels, ABC, abc, 123, १२३). A target letter is shown and spoken;
/// pop the bubbles that carry it. Reuses the existing <see cref="BubblePopBubble"/> for movement and pop animation.
/// </summary>
public class BubblePopAllGame : LearningMiniGame
{
    private const int PopsPerRound = 5;
    private const int MaxActive = 8;
    private const float CorrectChance = 0.42f;

    private RectTransform playArea;
    private RectTransform targetCard;
    private readonly List<Image> progressDots = new List<Image>();
    private readonly Dictionary<BubblePopBubble, int> bubbleItems = new Dictionary<BubblePopBubble, int>();
    private readonly List<float> recentX = new List<float>();
    private int targetIndex;
    private int pops;
    private bool roundOver;
    private Coroutine spawnLoop;

    protected override void OnBegin()
    {
        NextTarget();
    }

    private LearningItem Target => Set.Get(targetIndex);

    private void NextTarget()
    {
        StopAllCoroutines();
        ClearRoot();
        bubbleItems.Clear();
        progressDots.Clear();
        recentX.Clear();
        pops = 0;
        roundOver = false;
        targetIndex = TakeNextItemIndex();
        App.SetInstruction("Pop only the bubbles that match!");

        playArea = LearningUI.Stretch(LearningUI.NewRect("Bubbles", Root));
        playArea.offsetMin = new Vector2(360f, 0f);

        // Target card on the left.
        Image card = LearningUI.AddPanel(Root, "Target", new Color(1f, 1f, 1f, 0.94f), 1f, true);
        targetCard = card.rectTransform;
        targetCard.anchorMin = new Vector2(0f, 0.5f);
        targetCard.anchorMax = new Vector2(0f, 0.5f);
        targetCard.pivot = new Vector2(0f, 0.5f);
        targetCard.sizeDelta = new Vector2(300f, 520f);
        targetCard.anchoredPosition = new Vector2(40f, 0f);
        TextMeshProUGUI find = LearningUI.AddText(targetCard, "Find", "Find", 52f, LearningUI.Ink);
        LearningUI.Anchor(find.rectTransform, new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.97f));
        Image bubble = LearningUI.AddImage(targetCard, "Bubble", LearningUI.BubbleSprite, LearningUI.Lighten(Set.color, 0.1f));
        LearningUI.Place(bubble.rectTransform, new Vector2(0f, 40f), new Vector2(250f, 250f));
        Image glyph = LearningUI.AddGlyph(bubble.rectTransform, "Glyph", Target.glyph);
        LearningUI.Stretch(glyph.rectTransform, 45f);
        bubble.gameObject.AddComponent<LearningFloat>().amplitude = 8f;

        Button replay = card.gameObject.AddComponent<Button>();
        replay.transition = Selectable.Transition.None;
        replay.onClick.AddListener(() => App.PlayVoice(Target.sound));
        card.gameObject.AddComponent<LearningPressBounce>();

        if (Target.sound != null)
        {
            RectTransform speaker = LearningUI.NewRect("Speaker", targetCard);
            LearningUI.Place(speaker, new Vector2(0f, -120f), new Vector2(90f, 90f));
            SpeakerIcon.Build(speaker, LearningUI.Ink);
        }

        for (int i = 0; i < PopsPerRound; i++)
        {
            Image dot = LearningUI.AddGlyph(targetCard, "Progress", LearningUI.StarSprite, new Color(0.3f, 0.2f, 0.5f, 0.18f));
            LearningUI.Place(dot.rectTransform, new Vector2((i - (PopsPerRound - 1) * 0.5f) * 52f, -205f), new Vector2(46f, 46f));
            progressDots.Add(dot);
        }

        App.PlayVoice(Target.sound);
        spawnLoop = StartCoroutine(SpawnLoop());
    }

    private IEnumerator SpawnLoop()
    {
        yield return new WaitForSecondsRealtime(0.4f);
        // Guarantee a target bubble early so kids see what to do.
        SpawnBubble(true);
        while (!roundOver)
        {
            yield return new WaitForSeconds(Random.Range(0.55f, 1.05f));
            if (roundOver) break;
            if (bubbleItems.Count >= MaxActive) continue;
            SpawnBubble(Random.value < CorrectChance);
        }
    }

    private void SpawnBubble(bool correct)
    {
        int itemIndex = targetIndex;
        if (!correct && Set.Count > 1)
        {
            do
            {
                itemIndex = Random.Range(0, Set.Count);
            } while (itemIndex == targetIndex);
        }

        float size = Random.Range(150f, 220f);
        GameObject go = new GameObject("Bubble", typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = 5;
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(playArea, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(size, size);
        Image shell = go.GetComponent<Image>();
        shell.sprite = LearningUI.BubbleSprite;
        Button button = go.GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        BubblePopBubble bubble = go.AddComponent<BubblePopBubble>();

        bubble.Configure(
            playArea,
            LearningUI.BubbleSprite,
            Set.Get(itemIndex).glyph,
            null,
            Content.bubblePopAnimator,
            Random.Range(110f, 190f),
            Random.Range(15f, 40f),
            Random.Range(1.2f, 2.6f),
            120f,
            OnBubblePopped,
            OnBubbleReleased,
            CanPop,
            OnRejected);
        bubble.SetContentFill(0.62f);
        bubble.SetShellTint(LearningUI.Lighten(LearningUI.PaletteColor(Random.Range(0, 7)), 0.15f));

        Rect area = playArea.rect;
        float halfW = Mathf.Max(10f, area.width * 0.5f - size * 0.5f - 40f);
        float x = 0f;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            x = Random.Range(-halfW, halfW);
            bool clear = true;
            foreach (float rx in recentX)
            {
                if (Mathf.Abs(rx - x) < size) clear = false;
            }

            if (clear) break;
        }

        recentX.Add(x);
        if (recentX.Count > 3) recentX.RemoveAt(0);
        rt.anchoredPosition = new Vector2(x, area.yMin - size * 0.6f);
        bubble.SetBaseX(x);
        bubbleItems[bubble] = itemIndex;
    }

    private bool CanPop(BubblePopBubble bubble)
    {
        return !roundOver && bubbleItems.TryGetValue(bubble, out int index) && index == targetIndex;
    }

    private void OnRejected(BubblePopBubble bubble)
    {
        if (roundOver) return;
        bubble.PlayRejectedTapFeedback();
        App.PlaySfx(Content.wrongClip, 0.5f);
    }

    private void OnBubblePopped(BubblePopBubble bubble)
    {
        pops++;
        App.PlaySfx(Content.popClip);
        App.PlayVoice(Target.sound);
        RectTransform rt = (RectTransform)bubble.transform;
        App.Sparkle(playArea, rt.anchoredPosition, LearningUI.PaletteColor(pops));
        if (pops - 1 < progressDots.Count)
        {
            Image dot = progressDots[pops - 1];
            dot.color = new Color(1f, 0.8f, 0.2f, 1f);
            StartCoroutine(LearningUI.Punch(dot.transform, 0.5f, 0.35f));
        }

        if (pops >= PopsPerRound && !roundOver)
        {
            roundOver = true;
            StartCoroutine(FinishRound());
        }
    }

    private void OnBubbleReleased(BubblePopBubble bubble)
    {
        bubbleItems.Remove(bubble);
        if (bubble != null) Destroy(bubble.gameObject);
    }

    private IEnumerator FinishRound()
    {
        if (spawnLoop != null) StopCoroutine(spawnLoop);
        yield return new WaitForSecondsRealtime(0.4f);
        // Float the rest away quickly.
        foreach (BubblePopBubble b in new List<BubblePopBubble>(bubbleItems.Keys))
        {
            if (b == null) continue;
            CanvasGroup g = b.GetComponent<CanvasGroup>();
            if (g != null) StartCoroutine(LearningUI.Fade(g, 0f, 0.3f));
        }

        yield return new WaitForSecondsRealtime(0.35f);
        if (Target.wordSound != null) App.PlayVoice(Target.wordSound);
        Round++;
        Win(3, NextTarget);
    }
}

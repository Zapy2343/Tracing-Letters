using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Letter sound match: hear a letter (or number) and tap the card that shows it.
/// Five right answers fill the star bar and earn a celebration.
/// </summary>
public class LetterSoundMatchGame : LearningMiniGame
{
    private const int QuestionsPerRound = 5;

    private readonly List<int> recent = new List<int>();
    private readonly List<Image> stars = new List<Image>();
    private RectTransform speakerButton;
    private RectTransform optionsRow;
    private int targetIndex;
    private int answered;
    private int mistakes;
    private bool locked;

    protected override void OnBegin()
    {
        BuildRound();
    }

    private void BuildRound()
    {
        StopAllCoroutines();
        ClearRoot();
        stars.Clear();
        answered = 0;
        mistakes = 0;
        App.SetInstruction("Listen and tap the match!");

        Vector2 area = AreaSize;

        // Speaker
        Image speaker = LearningUI.AddImage(Root, "Speaker", LearningUI.CircleSprite, Color.white, true);
        speakerButton = speaker.rectTransform;
        LearningUI.Place(speakerButton, new Vector2(0f, area.y * .31f), Vector2.one * Mathf.Min(210f, area.y * .24f));
        Image ring = LearningUI.AddGlyph(speakerButton, "Ring", LearningUI.SoftCircleSprite, LearningUI.Lighten(Set.color, 0.2f));
        LearningUI.Stretch(ring.rectTransform, -40f);
        ring.transform.SetAsFirstSibling();
        RectTransform icon = LearningUI.NewRect("Icon", speakerButton);
        LearningUI.Stretch(icon, 30f);
        SpeakerIcon.Build(icon, LearningUI.Darken(Set.color, 0.25f));
        Button sb = speaker.gameObject.AddComponent<Button>();
        sb.transition = Selectable.Transition.None;
        sb.onClick.AddListener(PlayTarget);
        speaker.gameObject.AddComponent<LearningPressBounce>();
        speaker.gameObject.AddComponent<PulseScale>().amount = 0.05f;

        // Star bar
        Image bar = LearningUI.AddPanel(Root, "Stars", LearningUI.Ink);
        LearningUI.Place(bar.rectTransform, new Vector2(0f, -area.y * .395f), new Vector2(510f, 108f));
        for (int i = 0; i < QuestionsPerRound; i++)
        {
            Image s = LearningUI.AddGlyph(bar.transform, "Star Slot", LearningUI.StarSprite, new Color32(183, 216, 248, 255));
            LearningUI.Place(s.rectTransform, new Vector2((i - (QuestionsPerRound - 1) * .5f) * 94f, 0f), Vector2.one * 76f);
            stars.Add(s);
        }

        optionsRow = LearningUI.NewRect("Options", Root);
        LearningUI.Place(optionsRow, new Vector2(0f, -area.y * .07f), new Vector2(area.x, 420f));

        NextQuestion();
    }

    private void NextQuestion()
    {
        LearningUI.DestroyChildren(optionsRow);
        locked = false;

        int guard = 0;
        do
        {
            targetIndex = Random.Range(0, Set.Count);
            guard++;
        } while (recent.Contains(targetIndex) && guard < 30);

        recent.Add(targetIndex);
        if (recent.Count > Mathf.Min(4, Set.Count - 1)) recent.RemoveAt(0);

        int optionCount = Round == 0 ? 3 : 4;
        List<int> options = PickDistinct(Set.Count, optionCount, targetIndex);
        float cardSize = Mathf.Min(330f, AreaSize.y * .38f, (AreaSize.x - 200f) / options.Count - 40f);
        for (int i = 0; i < options.Count; i++)
        {
            int index = options[i];
            Vector2 pos = new Vector2((i - (options.Count - 1) * 0.5f) * (cardSize + 50f), 0f);
            Image card = MakeGlyphCard(optionsRow, "Option", Set.Get(index).glyph, pos, new Vector2(cardSize, cardSize), Color.white, cardSize * 0.1f);
            var glyph = card.transform.Find("Glyph").GetComponent<Image>();
            glyph.material = Content.lessonLetter;
            glyph.color = LearningUI.Ink;
            Button b = card.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            card.gameObject.AddComponent<LearningPressBounce>();
            RectTransform rect = card.rectTransform;
            b.onClick.AddListener(() => OnPick(index, card));
            if (!Application.isPlaying) continue;
            rect.localScale = Vector3.zero;
            StartCoroutine(PopIn(rect, 0.1f + i * 0.07f));
        }

        if (Application.isPlaying) StartCoroutine(PlayAfter(0.5f));
    }

    private IEnumerator PopIn(Transform t, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        yield return LearningUI.ScaleTo(t, Vector3.one, 0.3f, true);
    }

    private IEnumerator PlayAfter(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        PlayTarget();
    }

    private void PlayTarget()
    {
        App.PlayVoice(Set.Get(targetIndex).sound);
        if (speakerButton != null) StartCoroutine(LearningUI.Punch(speakerButton, 0.12f, 0.3f));
    }

    private void OnPick(int index, Image card)
    {
        if (locked || App.IsCelebrating) return;
        if (index != targetIndex)
        {
            mistakes++;
            App.PlaySfx(Content.wrongClip, 0.7f);
            StartCoroutine(Wrong(card));
            return;
        }

        locked = true;
        StartCoroutine(Right(card));
    }

    private IEnumerator Wrong(Image card)
    {
        Color baseColor = card.color;
        card.color = new Color(1f, 0.85f, 0.85f, 1f);
        yield return LearningUI.Shake(card.rectTransform);
        if (card != null) card.color = baseColor;
        PlayTarget();
    }

    private IEnumerator Right(Image card)
    {
        App.PlaySfx(Content.correctClip);
        card.color = new Color(0.82f, 1f, 0.82f, 1f);
        App.Sparkle(optionsRow, card.rectTransform.anchoredPosition, LearningUI.Good);
        StartCoroutine(LearningUI.Punch(card.rectTransform, 0.18f, 0.4f));

        // Fade the wrong options away.
        foreach (Transform child in optionsRow)
        {
            if (child == card.transform || child.GetComponent<Button>() == null) continue;
            CanvasGroup g = child.gameObject.AddComponent<CanvasGroup>();
            StartCoroutine(LearningUI.Fade(g, 0.25f, 0.25f));
        }

        if (answered < stars.Count)
        {
            Image s = stars[answered];
            if (Content.starSprite != null) s.sprite = Content.starSprite;
            s.color = Content.starSprite != null ? Color.white : new Color32(255, 190, 25, 255);
            StartCoroutine(LearningUI.Punch(s.transform, 0.5f, 0.4f));
        }

        answered++;
        LearningItem item = Set.Get(targetIndex);
        float len = App.PlayVoice(item.wordSound != null ? item.wordSound : item.sound);
        yield return new WaitForSecondsRealtime(Mathf.Clamp(len + 0.2f, 0.9f, 2.6f));

        if (answered >= QuestionsPerRound)
        {
            Round++;
            Win(mistakes == 0 ? 3 : (mistakes <= 2 ? 2 : 1), BuildRound);
        }
        else
        {
            NextQuestion();
        }
    }
}

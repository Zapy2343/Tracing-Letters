using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class BeforeAfterGame : LearningMiniGame
{
    private const int Questions = 6;
    private readonly List<Image> stars = new List<Image>();
    private RectTransform question;
    private RectTransform missing;
    private Image questionMark;
    private int solved;
    private int answer;
    private int previous = -1;
    private enum Prompt { Before, After, Between }
    private Prompt prompt;
    private Coroutine narration;
    private bool busy;
    private static readonly Color Blue = new Color32(28, 105, 194, 255);
    private static readonly Color Purple = new Color32(116, 64, 184, 255);

    public static void BuildIcon(RectTransform parent)
    {
        for (int i = 0; i < 3; i++)
        {
            var block = LearningUI.AddPanel(parent, "Block", i == 0 ? Blue : i == 1 ? Purple : new Color32(0, 143, 116, 255));
            float x = .095f + i * .275f;
            float y = i == 1 ? .46f : .38f;
            LearningUI.Anchor(block.rectTransform, new Vector2(x, y), new Vector2(x + .25f, y + .40f));
            block.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (1 - i) * 8f);
            var text = LearningUI.AddText(block.transform, "Letter", i == 0 ? "A" : i == 1 ? "?" : "C", 99f, Color.white);
            LearningUI.Stretch(text.rectTransform, 4f);
        }
    }

    protected override void OnBegin() => StartRound();

    private void StartRound()
    {
        ClearRoot();
        solved = 0;
        stars.Clear();
        prompt = Application.isPlaying ? (Prompt)Random.Range(0, 3) : (Prompt)(App.PreviewVariant % 3);
        var bar = LearningUI.AddPanel(Root, "Progress", LearningUI.Ink);
        LearningUI.Anchor(bar.rectTransform, new Vector2(.35f, .025f), new Vector2(.65f, .14f));
        for (int i = 0; i < Questions; i++)
        {
            var star = LearningUI.AddGlyph(bar.transform, "Star", LearningUI.StarSprite, new Color32(173, 204, 240, 255));
            LearningUI.Anchor(star.rectTransform, new Vector2((i + .12f) / Questions, .13f),
                new Vector2((i + .88f) / Questions, .87f));
            stars.Add(star);
        }
        question = LearningUI.Stretch(LearningUI.NewRect("Question", Root));
        Ask();
    }

    private void Ask()
    {
        LearningUI.DestroyChildren(question);
        busy = false;
        bool between = prompt == Prompt.Between;
        App.SetInstruction(between ? "What comes in between?" :
            prompt == Prompt.Before ? "What comes before?" : "What comes after?");
        int slots = between ? 3 : 2;
        int starts = Set.Count - slots + 1;
        int first = Random.Range(0, starts);
        if (first == previous) first = (first + 1) % starts;
        previous = first;
        answer = prompt == Prompt.Before ? first : first + 1;
        float size = Mathf.Min(AreaSize.y * .32f, AreaSize.x * .20f);
        var board = LearningUI.AddBoard(question, "Sequence");
        float gap = size * 1.6f;
        float span = (slots - 1) * gap;
        LearningUI.Place(board.rectTransform, new Vector2(0, AreaSize.y * .249f), new Vector2(span + size * 1.38f, size * 1.24f));
        for (int i = 0; i < slots; i++)
        {
            float x = i * gap - span * .5f;
            if (i > 0)
            {
                var arrow = LearningUI.AddGlyph(board.transform, "Next", Content.arrow ?? LearningUI.TriangleSprite, LearningUI.Ink);
                LearningUI.Place(arrow.rectTransform, new Vector2(x - gap * .5f, 0), Vector2.one * size * .38f);
                arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Content.arrow != null ? 180f : -90f);
            }
            int clue = first + i;
            if (clue == answer) continue;
            var known = LearningUI.AddPanel(board.transform, "Clue", new Color32(211, 239, 255, 255), 1f, true);
            LearningUI.Place(known.rectTransform, new Vector2(x, 0f), Vector2.one * size);
            AddLetter(known.rectTransform, clue, Blue);
            known.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (busy) return;
                StopNarration();
                App.PlayVoice(Set.Get(clue).sound);
            });
        }
        questionMark = LearningUI.AddPanel(board.transform, "Missing", new Color32(255, 226, 135, 255));
        missing = questionMark.rectTransform;
        LearningUI.Place(missing, new Vector2((answer - first) * gap - span * .5f, 0f), Vector2.one * size);
        var mark = LearningUI.AddText(missing, "Question mark", "?", size * .85f, Purple);
        LearningUI.Stretch(mark.rectTransform);

        var options = new List<int>();
        for (int i = 0; i < Set.Count; i++)
            if (i < first || i >= first + slots) options.Add(i);
        LearningUI.Shuffle(options);
        options.RemoveRange(2, options.Count - 2);
        options.Add(answer);
        LearningUI.Shuffle(options);
        for (int i = 0; i < options.Count; i++)
        {
            int index = options[i];
            var button = LearningUI.AddButton(question, "Choice", null, Blue, null);
            var rect = (RectTransform)button.transform;
            LearningUI.Place(rect, new Vector2((i - 1) * size * 1.29f, -AreaSize.y * .146f), Vector2.one * size);
            var face = (Image)button.targetGraphic;
            LearningUI.StyleCard(face, i + 1);
            var paper = LearningUI.AddPanel(face.transform, "Paper", Color.white);
            LearningUI.Stretch(paper.rectTransform, size * .06f);
            AddLetter(paper.rectTransform, index, LearningUI.Ink);
            button.onClick.AddListener(() =>
            {
                if (!busy) StartCoroutine(Check(index, rect, mark.gameObject));
            });
        }
        if (Application.isPlaying) narration = StartCoroutine(ReadClues(first, slots));
    }

    private IEnumerator ReadClues(int first, int slots)
    {
        for (int i = first; i < first + slots; i++)
        {
            if (i == answer) continue;
            App.PlayVoice(Set.Get(i).sound);
            while (App.IsVoicePlaying) yield return null;
        }
    }

    private void StopNarration()
    {
        if (narration != null) StopCoroutine(narration);
        narration = null;
        App.StopVoice();
    }

    private void AddLetter(RectTransform parent, int index, Color color)
    {
        var glyph = LearningUI.AddGlyph(parent, "Letter", Set.Get(index).glyph, color);
        glyph.material = Content.lessonLetter;
        LearningUI.Anchor(glyph.rectTransform, Vector2.one * .11f, Vector2.one * .89f);
    }

    private IEnumerator Check(int index, RectTransform choice, GameObject mark)
    {
        busy = true;
        StopNarration();
        if (index != answer)
        {
            App.PlaySfx(Content.wrongClip, .45f);
            yield return LearningUI.Shake(choice);
            busy = false;
            yield break;
        }
        mark.SetActive(false);
        questionMark.color = new Color32(201, 250, 211, 255);
        AddLetter(missing, answer, new Color32(13, 116, 77, 255));
        App.PlaySfx(Content.correctClip, .55f);
        App.PlayVoice(Set.Get(answer).sound);
        App.Sparkle(missing, Vector2.zero, LearningUI.Good);
        var star = stars[solved++];
        if (Content.starSprite != null) star.sprite = Content.starSprite;
        star.color = Content.starSprite != null ? Color.white : new Color32(255, 191, 32, 255);
        StartCoroutine(LearningUI.Punch(star.transform, .3f, .35f));
        yield return new WaitForSecondsRealtime(.9f);
        while (App.IsVoicePlaying) yield return null;
        if (solved == Questions) Win(3, StartRound);
        else
        {
            prompt = (Prompt)(((int)prompt + 1) % 3);
            Ask();
        }
    }
}

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Reading material without questions or stars. The vowel set shows every vowel at once. The Ka Kha set shows one
/// letter at a time with its barakhari. Tapping a letter shows it large and says it when a recording exists.
/// </summary>
public class LearnNepaliGame : LearningMiniGame
{
    private static readonly Color Selected = new Color32(255, 226, 135, 255);
    private static readonly Color Paper = new Color32(255, 253, 243, 255);

    private readonly List<Image> letterCards = new List<Image>();
    private readonly List<Image> formCards = new List<Image>();
    private readonly List<RawImage> formPictures = new List<RawImage>();
    private readonly List<TextMeshProUGUI> formNames = new List<TextMeshProUGUI>();
    private RectTransform bigLetter;
    private Image bigVowel;
    private RawImage bigForm;
    private TextMeshProUGUI bigName;
    private ScrollRect strip;
    private Texture2D sheet;
    private int letter;
    private int form;

    private bool ShowsForms => Set.id == LearningSetId.KaKha;

    /// <summary>Hub picture made from the first vowel and the first consonant.</summary>
    public static void BuildIcon(RectTransform parent, LearningGamesContent content)
    {
        LearningItem vowel = content.GetSet(LearningSetId.NepaliVowels)?.Get(0);
        LearningItem consonant = content.GetSet(LearningSetId.KaKha)?.Get(0);
        if (vowel == null || consonant == null) return;
        Image left = LearningUI.AddGlyph(parent, "Vowel", vowel.glyph);
        LearningUI.Anchor(left.rectTransform, new Vector2(.06f, .30f), new Vector2(.53f, .94f));
        Image right = LearningUI.AddGlyph(parent, "Consonant", consonant.glyph);
        LearningUI.Anchor(right.rectTransform, new Vector2(.54f, .34f), new Vector2(.93f, .88f));
    }

    protected override void OnBegin()
    {
        App.SetInstruction("Tap a letter to see it big");
        letter = Application.isPlaying ? App.Progress.CurrentItem(Kind, Set) : 0;

        float top = ShowsForms ? .77f : .95f;
        BuildBigCard(top);
        if (ShowsForms)
        {
            BuildLetterStrip();
            BuildForms(top);
        }
        else BuildVowels(top);
        ShowLetter(letter);
    }

    private void BuildBigCard(float top)
    {
        Image board = LearningUI.AddBoard(Root, "Big letter");
        LearningUI.Anchor(board.rectTransform, new Vector2(.045f, .05f), new Vector2(.345f, top));

        bigLetter = LearningUI.NewRect("Letter", board.transform);
        LearningUI.Anchor(bigLetter, new Vector2(.06f, .30f), new Vector2(.94f, .95f));
        if (ShowsForms) bigForm = AddForm(bigLetter);
        else
        {
            bigVowel = LearningUI.AddGlyph(bigLetter, "Vowel", null);
            LearningUI.Stretch(bigVowel.rectTransform);
        }
        var button = board.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        board.raycastTarget = true;
        button.onClick.AddListener(Say);

        bigName = LearningUI.AddText(board.transform, "Spelling", "", 84f, LearningUI.Ink);
        LearningUI.Anchor(bigName.rectTransform, new Vector2(.28f, .05f), new Vector2(.72f, .27f));
        bigName.textWrappingMode = TextWrappingModes.NoWrap;
        AddArrow(board.transform, "Previous", -1, new Vector2(.04f, .05f), new Vector2(.27f, .27f));
        AddArrow(board.transform, "Next", 1, new Vector2(.73f, .05f), new Vector2(.96f, .27f));
    }

    private void AddArrow(Transform parent, string name, int step, Vector2 min, Vector2 max)
    {
        Button button = LearningUI.AddButton(parent, name, null, Color.white, () =>
        {
            ShowLetter((letter + step + Set.Count) % Set.Count);
            Say();
        });
        LearningUI.Anchor((RectTransform)button.transform, min, max);
        LearningUI.StyleCard((Image)button.targetGraphic, 1);
        bool themed = Content.arrow != null;
        Image arrow = LearningUI.AddGlyph(button.targetGraphic.transform, "Arrow", themed ? Content.arrow : LearningUI.TriangleSprite);
        LearningUI.Stretch(arrow.rectTransform, 22f);
        // The themed arrow points left, the generated triangle points up.
        arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, themed ? (step < 0 ? 0f : 180f) : (step < 0 ? 90f : -90f));
    }

    private void BuildVowels(float top)
    {
        const int columns = 5;
        RectTransform grid = LearningUI.NewRect("Vowels", Root);
        LearningUI.Anchor(grid, new Vector2(.36f, .04f), new Vector2(.965f, top));
        int rows = Mathf.CeilToInt(Set.Count / (float)columns);
        for (int i = 0; i < Set.Count; i++)
        {
            int index = i;
            Image card = AddCard(grid, i, columns, rows, Set.Count, out RectTransform picture, out TextMeshProUGUI name);
            AddLetterGlyph(picture, Set.Get(i));
            name.text = VowelName(Set.Get(i));
            card.GetComponent<Button>().onClick.AddListener(() =>
            {
                ShowLetter(index);
                Say();
            });
            letterCards.Add(card);
        }
    }

    private void BuildForms(float top)
    {
        RectTransform grid = LearningUI.NewRect("Barakhari", Root);
        LearningUI.Anchor(grid, new Vector2(.36f, .04f), new Vector2(.965f, top));
        for (int i = 0; i < Barakhari.Count; i++)
        {
            int index = i;
            Image card = AddCard(grid, i, Barakhari.Columns, Barakhari.Rows, Barakhari.Count, out RectTransform picture, out TextMeshProUGUI name);
            RawImage image = AddForm(picture);
            image.uvRect = Barakhari.Cell(i);
            card.GetComponent<Button>().onClick.AddListener(() =>
            {
                ShowForm(index);
                Say();
            });
            formCards.Add(card);
            formPictures.Add(image);
            formNames.Add(name);
        }
    }

    private void BuildLetterStrip()
    {
        Image track = LearningUI.AddPanel(Root, "Letter strip", new Color32(255, 255, 255, 150), 1f, true);
        LearningUI.Anchor(track.rectTransform, new Vector2(.045f, .795f), new Vector2(.955f, .965f));
        RectTransform viewport = LearningUI.Stretch(LearningUI.NewRect("Viewport", track.transform), 10f);
        viewport.gameObject.AddComponent<RectMask2D>();

        float size = AreaSize.y * .17f - 20f;
        float step = size + 12f;
        RectTransform row = LearningUI.NewRect("Letters", viewport);
        row.anchorMin = Vector2.zero;
        row.anchorMax = new Vector2(0f, 1f);
        row.pivot = new Vector2(0f, .5f);
        row.sizeDelta = new Vector2(Set.Count * step - 12f, 0f);
        for (int i = 0; i < Set.Count; i++)
        {
            int index = i;
            Image chip = LearningUI.AddPanel(row, "Letter", Paper, 1f, true);
            chip.rectTransform.anchorMin = Vector2.zero;
            chip.rectTransform.anchorMax = new Vector2(0f, 1f);
            chip.rectTransform.pivot = new Vector2(0f, .5f);
            chip.rectTransform.sizeDelta = new Vector2(size, 0f);
            chip.rectTransform.anchoredPosition = new Vector2(i * step, 0f);
            RectTransform picture = LearningUI.NewRect("Picture", chip.transform);
            LearningUI.Anchor(picture, new Vector2(.16f, .16f), new Vector2(.84f, .84f));
            // The lesson letter shader ignores RectMask2D, so the scrolling strip shows the original artwork.
            LearningUI.Stretch(LearningUI.AddGlyph(picture, "Letter", Set.Get(i).glyph).rectTransform);
            var button = chip.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() =>
            {
                ShowLetter(index);
                Say();
            });
            letterCards.Add(chip);
        }

        strip = track.gameObject.AddComponent<ScrollRect>();
        strip.viewport = viewport;
        strip.content = row;
        strip.vertical = false;
        strip.movementType = ScrollRect.MovementType.Clamped;
        strip.scrollSensitivity = 65f;
    }

    /// <summary>One tappable card in a grid. A short last row is centered.</summary>
    private static Image AddCard(RectTransform grid, int index, int columns, int rows, int total, out RectTransform picture, out TextMeshProUGUI name)
    {
        int row = index / columns;
        int inRow = Mathf.Min(columns, total - row * columns);
        float x = (index % columns + (columns - inRow) * .5f) / columns;
        float y = 1f - (row + 1f) / rows;
        RectTransform cell = LearningUI.NewRect("Cell", grid);
        LearningUI.Anchor(cell, new Vector2(x, y), new Vector2(x + 1f / columns, y + 1f / rows));

        Image card = LearningUI.AddPanel(cell, "Card", Paper, 1f, true);
        LearningUI.Stretch(card.rectTransform, 7f);
        Shadow edge = card.gameObject.AddComponent<Shadow>();
        edge.effectColor = new Color32(26, 76, 132, 90);
        edge.effectDistance = new Vector2(0f, -6f);
        card.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;
        card.gameObject.AddComponent<LearningPressBounce>();

        picture = LearningUI.NewRect("Picture", card.transform);
        LearningUI.Anchor(picture, new Vector2(.05f, .27f), new Vector2(.95f, .96f));
        name = LearningUI.AddText(card.transform, "Spelling", "", 42f, LearningUI.Ink);
        LearningUI.Anchor(name.rectTransform, new Vector2(.05f, .04f), new Vector2(.95f, .27f));
        name.textWrappingMode = TextWrappingModes.NoWrap;
        return card;
    }

    private void AddLetterGlyph(RectTransform parent, LearningItem item)
    {
        Image glyph = LearningUI.AddGlyph(parent, "Letter", item.glyph, LearningUI.Ink);
        glyph.material = Content.lessonLetter;
        LearningUI.Stretch(glyph.rectTransform);
    }

    private static RawImage AddForm(RectTransform parent)
    {
        RawImage image = LearningUI.NewRect("Form", parent).gameObject.AddComponent<RawImage>();
        image.raycastTarget = false;
        var fit = image.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = Barakhari.CellAspect;
        return image;
    }

    private void ShowLetter(int index)
    {
        letter = index;
        for (int i = 0; i < letterCards.Count; i++) letterCards[i].color = i == index ? Selected : Paper;
        // Advance stores the following item, so step back once to reopen the lesson on this letter.
        if (Application.isPlaying) App.Progress.Advance(Kind, Set, index - 1);

        LearningItem item = Set.Get(index);
        if (!ShowsForms)
        {
            bigVowel.sprite = item.glyph;
            bigName.text = VowelName(item);
            Bounce();
            return;
        }

        Texture2D old = sheet;
        sheet = Barakhari.LoadSheet(item.key);
        if (sheet == null) Debug.LogWarning("LearnNepaliGame: missing Resources/Barakhari/" + item.key);
        bigForm.texture = sheet;
        bigForm.enabled = sheet != null;
        for (int i = 0; i < formPictures.Count; i++)
        {
            formPictures[i].texture = sheet;
            formPictures[i].enabled = sheet != null;
            formNames[i].text = Barakhari.Spelling(item.key, i);
        }
        if (old != sheet) Release(old);
        CenterStrip();
        ShowForm(0);
    }

    private void ShowForm(int index)
    {
        form = index;
        for (int i = 0; i < formCards.Count; i++) formCards[i].color = i == index ? Selected : Paper;
        bigForm.uvRect = Barakhari.Cell(index);
        bigName.text = Barakhari.Spelling(Set.Get(letter).key, index);
        Bounce();
    }

    // Only the plain letters are recorded today. Vowels start speaking once their tracing assets have a start sound.
    private void Say()
    {
        AudioClip clip = form == 0 ? Set.Get(letter).sound : null;
        App.StopVoice();
        if (clip != null) App.PlayVoice(clip);
        else App.PlaySfx(Content.popClip, .6f);
    }

    private void Bounce()
    {
        if (!Application.isPlaying) return;
        StopAllCoroutines();
        bigLetter.localScale = Vector3.one;
        StartCoroutine(LearningUI.Punch(bigLetter, .12f, .3f));
    }

    private void CenterStrip()
    {
        Canvas.ForceUpdateCanvases();
        float hidden = strip.content.rect.width - strip.viewport.rect.width;
        if (hidden <= 0f) return;
        RectTransform chip = letterCards[letter].rectTransform;
        float center = chip.anchoredPosition.x + chip.rect.width * .5f - strip.viewport.rect.width * .5f;
        strip.StopMovement();
        strip.horizontalNormalizedPosition = Mathf.Clamp01(center / hidden);
    }

    private static string VowelName(LearningItem item) => item.key.Substring(item.key.IndexOf('_') + 1).ToLowerInvariant();

    // One sheet is enough at a time. The editor preview leaves the shared asset alone.
    private static void Release(Texture2D texture)
    {
        if (texture != null && Application.isPlaying) Resources.UnloadAsset(texture);
    }

    private void OnDestroy() => Release(sheet);
}

using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Builds the same controls in Edit Mode and Play Mode. The host handles navigation and saves.</summary>
internal sealed class LearningMenuView
{
    private readonly RectTransform screenRoot;
    private readonly LearningGamesContent content;
    private readonly Action<IEnumerator> animate;

    public LearningMenuView(RectTransform screenRoot, LearningGamesContent content, Action<IEnumerator> animate)
    {
        this.screenRoot = screenRoot;
        this.content = content;
        this.animate = animate;
    }

    public ScrollRect BuildHub(float hubPosition, Func<LearningGameKind, int> getStars, Action<LearningGameKind> onGame)
    {
        const int columns = 3;
        int rows = Mathf.CeilToInt(LearningGameCatalog.All.Count / (float)columns);
        var list = LearningUI.NewRect("More Games Scroll", screenRoot);
        LearningUI.Anchor(list, new Vector2(.055f, .025f), new Vector2(.965f, 1f));
        list.offsetMax = new Vector2(0f, -176f);
        var viewport = LearningUI.AddImage(list, "Viewport", null, Color.clear, true).rectTransform;
        LearningUI.Stretch(viewport);
        viewport.offsetMax = new Vector2(-44f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();
        var grid = LearningUI.NewRect("Games Grid", viewport);
        grid.pivot = new Vector2(.5f, 1f);
        grid.anchorMin = new Vector2(0f, 1f);
        grid.anchorMax = Vector2.one;
        grid.sizeDelta = new Vector2(0f, rows * 400f);
        grid.anchoredPosition = Vector2.zero;

        var rail = LearningUI.AddPanel(list, "Scroll track", new Color32(255, 255, 255, 190), 1f, true);
        LearningUI.Anchor(rail.rectTransform, new Vector2(1f, .04f), new Vector2(1f, .96f));
        rail.rectTransform.offsetMin = new Vector2(-32f, 0f);
        var handle = LearningUI.AddPanel(rail.transform, "Handle", new Color32(33, 117, 206, 255), 1f, true);
        LearningUI.Stretch(handle.rectTransform, 4f);
        var bar = rail.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.targetGraphic = handle;
        bar.handleRect = handle.rectTransform;
        var hubScroll = list.gameObject.AddComponent<ScrollRect>();
        hubScroll.viewport = viewport;
        hubScroll.content = grid;
        hubScroll.horizontal = false;
        hubScroll.movementType = ScrollRect.MovementType.Clamped;
        hubScroll.scrollSensitivity = 65f;
        hubScroll.verticalScrollbar = bar;
        hubScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        for (int i = 0; i < LearningGameCatalog.All.Count; i++)
        {
            Vector2 min = new Vector2((i % columns) / (float)columns, 1f - (i / columns + 1f) / rows);
            Vector2 max = min + new Vector2(1f / columns, 1f / rows);
            BuildGameTile(grid, LearningGameCatalog.All[i], min, max, i, getStars, onGame);
        }
        Canvas.ForceUpdateCanvases();
        hubScroll.verticalNormalizedPosition = hubPosition;
        return hubScroll;
    }

    private void BuildGameTile(RectTransform parent, LearningGameDefinition info, Vector2 min, Vector2 max, int index, Func<LearningGameKind, int> getStars, Action<LearningGameKind> onGame)
    {
        RectTransform cell = LearningUI.NewRect(info.Title, parent);
        LearningUI.Anchor(cell, min, max);

        Button button = LearningUI.AddButton(cell, "Tile", null, info.Color, () =>
        {
            onGame(info.Kind);
        });
        RectTransform tile = (RectTransform)button.transform;
        LearningUI.Stretch(tile, content.cardInset);
        LearningUI.StyleCard((Image)button.targetGraphic, info.Kind == LearningGameKind.ClassicBubblePop ? 1 : index);

        RectTransform face = (RectTransform)button.targetGraphic.transform;
        // A continuous light face keeps every title readable, including on yellow cards.
        Image paper = LearningUI.AddPanel(face, "Card face", LearningUI.Lighten(info.Color, .92f));
        LearningUI.Anchor(paper.rectTransform, new Vector2(.034f, .065f), new Vector2(.966f, .965f));

        int slot = (int)info.Kind;
        if (content.gameIcons != null && slot < content.gameIcons.Length && content.gameIcons[slot] != null)
        {
            Image icon = LearningUI.AddGlyph(paper.transform, "Illustration", content.gameIcons[slot]);
            LearningUI.Anchor(icon.rectTransform, new Vector2(.105f, .287f), new Vector2(.895f, .913f));
            icon.rectTransform.localScale = Vector3.one * content.iconScale;
        }
        else if (info.Kind == LearningGameKind.BeforeAfter)
        {
            BeforeAfterGame.BuildIcon(paper.rectTransform);
        }
        else if (info.Kind == LearningGameKind.LearnNepali)
        {
            LearnNepaliGame.BuildIcon(paper.rectTransform, content);
        }
        else if (info.Kind == LearningGameKind.DrawingBoard)
        {
            DrawingBoardGame.BuildIcon(paper.rectTransform);
        }

        TextMeshProUGUI label = LearningUI.AddText(paper.transform, "Name", info.Title, 54f, LearningUI.Ink);
        LearningUI.Anchor(label.rectTransform, new Vector2(.035f, .025f), new Vector2(.965f, .286f));
        label.textWrappingMode = TextWrappingModes.NoWrap;

        int stars = getStars(info.Kind);
        if (info.AwardsStars && (stars > 0 || !Application.isPlaying))
        {
            Image badge = LearningUI.AddPanel(face, "Stars Badge", new Color32(255, 248, 218, 255));
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(1f, 1f);
            badge.rectTransform.pivot = new Vector2(1f, 1f);
            badge.rectTransform.sizeDelta = new Vector2(110f, 52f);
            badge.rectTransform.anchoredPosition = new Vector2(3f, 10f);
            Image s = LearningUI.AddGlyph(badge.rectTransform, "Star", content.starSprite != null ? content.starSprite : LearningUI.StarSprite,
                content.starSprite != null ? Color.white : new Color(1f, 0.8f, 0.2f, 1f));
            LearningUI.Place(s.rectTransform, new Vector2(-29f, 0f), new Vector2(42f, 42f));
            TextMeshProUGUI t = LearningUI.AddText(badge.rectTransform, "Count", stars.ToString(), 34f, LearningUI.Ink);
            LearningUI.Place(t.rectTransform, new Vector2(20f, 0f), new Vector2(56f, 48f));
        }

        if (!Application.isPlaying) return;
        tile.localScale = Vector3.zero;
        animate(DelayedPop(tile, 0.05f * index));
    }

    private IEnumerator DelayedPop(Transform t, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        yield return LearningUI.ScaleTo(t, Vector3.one, 0.35f, true);
    }

    public void BuildSets(List<LearningSet> sets, Action<LearningSet> onSet)
    {
        RectTransform area = LearningUI.NewRect("Set Picker", screenRoot);
        if (sets.Count == 2)
            LearningUI.Anchor(area, new Vector2(.10f, .19f), new Vector2(.90f, .68f));
        else
            LearningUI.Anchor(area, new Vector2(.06f, .06f), new Vector2(.94f, .79f));

        int perRow = sets.Count <= 3 ? sets.Count : 3;
        int rows = Mathf.CeilToInt(sets.Count / (float)perRow);
        for (int i = 0; i < sets.Count; i++)
        {
            LearningSet set = sets[i];
            int row = i / perRow;
            int col = i % perRow;
            int inThisRow = Mathf.Min(perRow, sets.Count - row * perRow);
            float cellW = 1f / perRow;
            float startX = (1f - inThisRow * cellW) * 0.5f;
            float cellH = 1f / rows;
            Vector2 min = new Vector2(startX + col * cellW, 1f - (row + 1) * cellH);
            Vector2 max = new Vector2(min.x + cellW, min.y + cellH);

            RectTransform cell = LearningUI.NewRect(set.title, area);
            LearningUI.Anchor(cell, min, max);
            Button b = LearningUI.AddButton(cell, "Set", null, set.color, () =>
            {
                onSet(set);
            });
            RectTransform tile = (RectTransform)b.transform;
            LearningUI.Stretch(tile, content.cardInset);
            LearningUI.StyleCard((Image)b.targetGraphic, (int)set.id);
            RectTransform face = (RectTransform)b.targetGraphic.transform;

            Image paper = LearningUI.AddPanel(face, "Paper", LearningUI.Lighten(set.color, .94f));
            LearningUI.Anchor(paper.rectTransform, new Vector2(.03f, .07f), new Vector2(.97f, .96f));
            int shown = Mathf.Min(3, set.Count);
            for (int k = 0; k < shown; k++)
            {
                LearningItem item = set.FindByNumber(k + 1) ?? set.Get(k);
                Color ink = k == 0 ? new Color32(22, 87, 180, 255) :
                    k == 1 ? new Color32(143, 48, 166, 255) : new Color32(0, 120, 110, 255);
                Image glyph = LearningUI.AddGlyph(paper.transform, item.label, item.glyph, ink);
                glyph.material = content.lessonLetter;
                float x = .05f + k * .9f / shown;
                LearningUI.Anchor(glyph.rectTransform, new Vector2(x, .36f), new Vector2(x + .9f / shown - .01f, .92f));
            }

            var label = LearningUI.AddText(paper.transform, "Title", SetCaption(set), 54f, LearningUI.Ink);
            LearningUI.Anchor(label.rectTransform, new Vector2(.03f, .035f), new Vector2(.97f, .31f));

            if (!Application.isPlaying) continue;
            tile.localScale = Vector3.zero;
            animate(DelayedPop(tile, 0.05f * i));
        }
    }

    public static string SetCaption(LearningSet set)
    {
        switch (set.id)
        {
            case LearningSetId.Uppercase: return "Capital";
            case LearningSetId.Lowercase: return "Small";
            case LearningSetId.NepaliVowels: return "Nepali vowels";
            case LearningSetId.EnglishDigits: return "English numbers";
            case LearningSetId.NepaliDigits: return "Nepali numbers";
            default: return set.title;
        }
    }

    public void BuildBubbleLevels(LearningSet set, Func<int, bool> isDone, Action<int> onLevel)
    {
        var area = LearningUI.NewRect("Bubble levels", screenRoot);
        LearningUI.Anchor(area, new Vector2(.06f, .07f), new Vector2(.94f, .77f));
        int columns = set.Count > 14 ? 9 : set.Count > 10 ? 7 : 5;
        int rows = Mathf.CeilToInt((float)set.Count / columns);
        for (int i = 0; i < set.Count; i++)
        {
            int level = i;
            var item = set.Get(i);
            bool done = isDone(item.bubbleLevelIndex);
            bool open = done || i == 0 || isDone(set.Get(i - 1).bubbleLevelIndex);
            int row = i / columns;
            int count = Mathf.Min(columns, set.Count - row * columns);
            float x = (i % columns + (columns - count) * .5f) / columns;
            float y = 1f - (row + 1f) / rows;
            var cell = LearningUI.NewRect(item.key, area);
            LearningUI.Anchor(cell, new Vector2(x, y), new Vector2(x + 1f / columns, y + 1f / rows));
            var inset = LearningUI.Stretch(LearningUI.NewRect("Inset", cell), 8f);
            var shell = LearningUI.AddImage(inset, "Level", LearningUI.CircleSprite, Color.white, true);
            var fit = shell.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            var button = shell.gameObject.AddComponent<Button>();
            button.targetGraphic = shell;
            button.interactable = open;
            shell.gameObject.AddComponent<LearningPressBounce>();
            button.onClick.AddListener(() =>
            {
                onLevel(level);
            });
            var bubble = LearningUI.AddGlyph(shell.transform, "Bubble", LearningUI.BubbleSprite, open ? set.color : Color.gray);
            LearningUI.Stretch(bubble.rectTransform);
            var glyph = LearningUI.AddGlyph(shell.transform, "Letter", item.glyph, open ? LearningUI.Ink : Color.gray);
            glyph.material = content.lessonLetter;
            LearningUI.Anchor(glyph.rectTransform, new Vector2(.23f, .23f), new Vector2(.77f, .77f));
            if (done)
            {
                var star = LearningUI.AddGlyph(shell.transform, "Completed", content.starSprite ?? LearningUI.StarSprite,
                    content.starSprite != null ? Color.white : new Color32(255, 179, 0, 255));
                LearningUI.Anchor(star.rectTransform, new Vector2(.64f, .02f), new Vector2(.95f, .33f));
            }
            else
            {
                var badge = LearningUI.AddGlyph(shell.transform, open ? "Play" : "Locked", LearningUI.CircleSprite,
                    open ? new Color32(0, 145, 93, 255) : new Color32(83, 104, 138, 255));
                LearningUI.Anchor(badge.rectTransform, new Vector2(.64f, .02f), new Vector2(.96f, .34f));
                var icon = LearningUI.AddGlyph(badge.transform, "Icon", open ? content.arrow : content.levelLock);
                LearningUI.Anchor(icon.rectTransform, Vector2.one * .2f, Vector2.one * .8f);
                if (open) icon.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            }
        }
    }
}

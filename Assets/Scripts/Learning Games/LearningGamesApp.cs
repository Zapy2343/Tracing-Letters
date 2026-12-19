using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public enum LearningGameKind
{
    Jigsaw = 0,
    ShapeTracing = 1,
    MemoryCards = 2,
    CountAndTap = 3,
    BubblePop = 4,
    SoundMatch = 5,
    CasePairs = 6,
    ClassicBubblePop = 7,
    BeforeAfter = 8
}

/// <summary>
/// Root of the "Learning Games" scene. Builds the canvas, the games hub, the letter-set picker and
/// hosts one <see cref="LearningMiniGame"/> at a time. The scene only needs one GameObject with this component.
/// </summary>
public partial class LearningGamesApp : MonoBehaviour
{
    public const string SceneName = "Learning Games";
    public const string StarsKeyPrefix = "learning_games_stars_";
    public const string LastSetKeyPrefix = "learning_games_last_set_";

    /// <summary>Set this before loading the scene to jump straight into one game.</summary>
    public static LearningGameKind? PendingGame;

    [SerializeField] private LearningGamesContent content;
    [SerializeField] private string mainSceneName = "MainScreen";
    [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
    [SerializeField] private Color skyTop = new Color(0.55f, 0.8f, 1f, 1f);
    [SerializeField] private Color skyBottom = new Color(0.86f, 0.8f, 1f, 1f);

    private RectTransform canvasRoot;
    private RectTransform screenRoot;
    private RectTransform overlayRoot;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI instructionText;
    private TextMeshProUGUI starsText;
    private RectTransform topBar;
    private AudioSource voiceSource;
    private AudioSource sfxSource;
    private LearningMiniGame activeGame;
    private LearningGameKind activeKind;
    private bool inGame;
    private bool choosingBubbleLevel;
    private bool celebrating;

    public LearningGamesContent Content => content;
    public RectTransform CanvasRoot => canvasRoot;
    public RectTransform OverlayRoot => overlayRoot;
    public Vector2 ReferenceResolution => referenceResolution;
    public bool IsCelebrating => celebrating;

    private struct GameInfo
    {
        public LearningGameKind Kind;
        public string Title;
        public string Hint;
        public Color Color;

        public GameInfo(LearningGameKind kind, string title, string hint, Color color)
        {
            Kind = kind;
            Title = title;
            Hint = hint;
            Color = color;
        }
    }

    private static readonly GameInfo[] Games =
    {
        new GameInfo(LearningGameKind.Jigsaw, "Letter Puzzle", "Drag the pieces to build the letter", new Color(1f, 0.6f, 0.45f, 1f)),
        new GameInfo(LearningGameKind.ShapeTracing, "Shape Tracing", "Trace the shape with your finger", new Color(0.4f, 0.78f, 1f, 1f)),
        new GameInfo(LearningGameKind.MemoryCards, "Memory Cards", "Find the matching cards", new Color(0.68f, 0.52f, 1f, 1f)),
        new GameInfo(LearningGameKind.CountAndTap, "Count & Tap", "Tap each one to count it", new Color(0.4f, 0.8f, 0.5f, 1f)),
        new GameInfo(LearningGameKind.BubblePop, "Bubble Match", "Pop the bubbles that match", new Color(0.3f, 0.78f, 0.85f, 1f)),
        new GameInfo(LearningGameKind.SoundMatch, "Sound Match", "Listen and pick the letter", new Color(1f, 0.55f, 0.72f, 1f)),
        new GameInfo(LearningGameKind.CasePairs, "Big & Small", "Match big letters to small letters", new Color(1f, 0.74f, 0.3f, 1f)),
        new GameInfo(LearningGameKind.ClassicBubblePop, "Bubble Pop", "", new Color32(80, 184, 255, 255)),
        new GameInfo(LearningGameKind.BeforeAfter, "Before & After", "Find the missing one!", new Color32(158, 116, 245, 255))
    };

    // ------------------------------------------------------------------ lifecycle

    private void Awake()
    {
        if (content == null) content = LearningGamesContent.Load();
        if (content == null)
        {
            Debug.LogError("LearningGamesApp: missing Resources/LearningGamesContent.asset. Run Tools > Learning Games > Rebuild Content.");
            content = ScriptableObject.CreateInstance<LearningGamesContent>();
        }

        LearningUI.UseTheme(content);
#if UNITY_EDITOR
        ClearPreview();
#endif
        EnsureCamera();
        EnsureEventSystem();
        BuildCanvas();
        voiceSource = gameObject.AddComponent<AudioSource>();
        voiceSource.playOnAwake = false;
        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
    }

    private void Start()
    {
        if (PendingGame.HasValue)
        {
            LearningGameKind kind = PendingGame.Value;
            PendingGame = null;
            OpenGame(kind);
        }
        else
        {
            ShowHub();
        }
    }

    private void OnEnable()
    {
        if (GlobalSoundManager.Instance != null) GlobalSoundManager.Instance.SetMusicDucked(true, 0.45f);
    }

    private void OnDisable()
    {
        if (GlobalSoundManager.Instance != null) GlobalSoundManager.Instance.SetMusicDucked(false);
    }

    private void Update()
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) GoBack();
#elif ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) GoBack();
#endif
    }

    private void EnsureCamera()
    {
        if (Camera.main != null) return;
        GameObject camObject = new GameObject("Main Camera", typeof(Camera));
        camObject.tag = "MainCamera";
        Camera cam = camObject.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = skyBottom;
        cam.orthographic = true;
    }

    private void EnsureEventSystem()
    {
        if (FindAnyObjectByType<EventSystem>() != null) return;
        GameObject es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

#if UNITY_EDITOR
    // These shortcuts use the same editable preview as the layout window.
    [UnityEditor.MenuItem("Tools/Meadow UI/Learning games/Preview hub")]
    private static void ShowHubPreview() => SelectPreview(false);

    [UnityEditor.MenuItem("Tools/Meadow UI/Learning games/Preview sets")]
    private static void ShowSetsPreview() => SelectPreview(true);

    [UnityEditor.MenuItem("Tools/Meadow UI/Learning games/Preview Big and Small")]
    private static void PreviewPairs() => SelectPreview(true, LearningGameKind.CasePairs);

    [UnityEditor.MenuItem("Tools/Meadow UI/Learning games/Preview Before and After")]
    private static void PreviewSequence() => SelectPreview(true, LearningGameKind.BeforeAfter);

    [UnityEditor.MenuItem("Tools/Meadow UI/Learning games/Preview number sets")]
    private static void PreviewNumbers() => SelectPreview(true, LearningGameKind.CountAndTap);

    [UnityEditor.MenuItem("Tools/Meadow UI/Learning games/Preview Bubble Pop levels")]
    private static void PreviewLevels() => SelectPreview(true, LearningGameKind.ClassicBubblePop);

    private static void SelectPreview(bool sets, LearningGameKind kind = LearningGameKind.Jigsaw)
    {
        var app = FindAnyObjectByType<LearningGamesApp>();
        if (app == null || Application.isPlaying)
        {
            Debug.Log("Open the Learning Games scene outside Play Mode to preview the menus.");
            return;
        }
        app.Preview(sets, kind);
        UnityEditor.Selection.activeObject = app.content;
    }

    [ContextMenu("Meadow/Preview games hub")]
    private void PreviewGames() => Preview(false);

    [ContextMenu("Meadow/Preview set picker")]
    private void PreviewSets() => Preview(true);

    private void Preview(bool sets, LearningGameKind kind = LearningGameKind.Jigsaw)
    {
        var page = !sets ? LayoutPage.Hub : kind == LearningGameKind.ClassicBubblePop
            ? LayoutPage.BubbleLevels : kind == LearningGameKind.CasePairs || kind == LearningGameKind.BeforeAfter
            ? LayoutPage.Game : LayoutPage.Sets;
        PreviewLayout(page, kind, LearningSetId.Uppercase, kind == LearningGameKind.BeforeAfter ? 2 : 0);
    }

    [ContextMenu("Meadow/Clear preview")]
    public void ClearPreview()
    {
        previewDefaults = null;
        activeGame = null;
        Transform preview = transform.Find("Learning layout preview");
        if (preview != null && (preview.gameObject.hideFlags & HideFlags.DontSave) != 0)
            DestroyImmediate(preview.gameObject);
    }
#endif

    private void BuildCanvas()
    {
        GameObject canvasObject = new GameObject("Learning Games Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.layer = 5;
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 5;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.matchWidthOrHeight = 0.5f;
        canvasRoot = (RectTransform)canvasObject.transform;

        BuildBackground();

        screenRoot = LearningUI.Stretch(LearningUI.NewRect("Screen", canvasRoot));
        BuildTopBar();
        overlayRoot = LearningUI.Stretch(LearningUI.NewRect("Overlay", canvasRoot));
    }

    private void BuildBackground()
    {
        RectTransform bg = LearningUI.Stretch(LearningUI.NewRect("Background", canvasRoot));
        if (content.backgroundSprite != null)
        {
            Image meadow = LearningUI.AddImage(bg, "Himalayan meadow", content.backgroundSprite, Color.white);
            LearningUI.Stretch(meadow.rectTransform);
            return;
        }
        RawImage gradient = bg.gameObject.AddComponent<RawImage>();
        Texture2D tex = LearningUI.NewTexture(2, 64, "Sky");
        for (int y = 0; y < 64; y++)
        {
            Color c = Color.Lerp(skyBottom, skyTop, y / 63f);
            tex.SetPixel(0, y, c);
            tex.SetPixel(1, y, c);
        }

        tex.Apply();
        gradient.texture = tex;
        gradient.raycastTarget = false;

        // Soft clouds and bokeh dots.
        for (int i = 0; i < 7; i++)
        {
            Image cloud = LearningUI.AddImage(bg, "Cloud", LearningUI.SoftCircleSprite, new Color(1f, 1f, 1f, 0.55f));
            float w = UnityEngine.Random.Range(260f, 520f);
            LearningUI.Place(cloud.rectTransform, new Vector2(UnityEngine.Random.Range(-900f, 900f), UnityEngine.Random.Range(-450f, 450f)), new Vector2(w, w * 0.55f));
            LearningFloat f = cloud.gameObject.AddComponent<LearningFloat>();
            f.amplitude = UnityEngine.Random.Range(6f, 16f);
            f.speed = UnityEngine.Random.Range(0.3f, 0.7f);
        }

        for (int i = 0; i < 10; i++)
        {
            Image star = LearningUI.AddImage(bg, "Twinkle", content.starSprite != null ? content.starSprite : LearningUI.StarSprite, new Color(1f, 1f, 1f, 0.35f));
            star.preserveAspect = true;
            float s = UnityEngine.Random.Range(26f, 54f);
            LearningUI.Place(star.rectTransform, new Vector2(UnityEngine.Random.Range(-920f, 920f), UnityEngine.Random.Range(-500f, 500f)), new Vector2(s, s));
            LearningFloat f = star.gameObject.AddComponent<LearningFloat>();
            f.amplitude = 6f;
            f.spin = UnityEngine.Random.Range(-20f, 20f);
        }
    }

    private void BuildTopBar()
    {
        topBar = LearningUI.NewRect("Top Bar", canvasRoot);
        topBar.anchorMin = new Vector2(0f, 1f);
        topBar.anchorMax = new Vector2(1f, 1f);
        topBar.pivot = new Vector2(0.5f, 1f);
        topBar.sizeDelta = new Vector2(0f, 190f);
        topBar.anchoredPosition = Vector2.zero;

        // Back button
        Button back;
        if (content.backButtonSprite != null)
        {
            Image img = LearningUI.AddImage(topBar, "Back Button", content.backButtonSprite, Color.white, true);
            img.preserveAspect = true;
            if (content.arrow != null)
            {
                Image arrow = LearningUI.AddGlyph(img.transform, "Chevron", content.arrow);
                LearningUI.Stretch(arrow.rectTransform, 32f);
            }
            back = img.gameObject.AddComponent<Button>();
            back.transition = Selectable.Transition.None;
            back.onClick.AddListener(GoBack);
            img.gameObject.AddComponent<LearningPressBounce>();
        }
        else
        {
            back = LearningUI.AddButton(topBar, "Back Button", "<", new Color(1f, 0.6f, 0.4f, 1f), GoBack, 70f);
        }

        RectTransform backRect = (RectTransform)back.transform;
        backRect.anchorMin = backRect.anchorMax = new Vector2(0f, 1f);
        backRect.pivot = new Vector2(0f, 1f);
        backRect.sizeDelta = new Vector2(140f, 140f);
        backRect.anchoredPosition = new Vector2(40f, -30f);
        back.onClick.AddListener(() => PlaySfx(content.tapClip));

        Image ribbon = LearningUI.AddImage(topBar, "Title ribbon", content.ribbon, Color.white);
        ribbon.type = Image.Type.Simple;
        LearningUI.Anchor(ribbon.rectTransform, new Vector2(.285f, .21f), new Vector2(.715f, .98f));
        titleText = LearningUI.AddText(ribbon.transform, "Title", "Fun Games", 64f, Color.white);
        LearningUI.Anchor(titleText.rectTransform, new Vector2(.13f, .2f), new Vector2(.88f, .81f));
        titleText.textWrappingMode = TextWrappingModes.NoWrap;

        Image note = LearningUI.AddPanel(topBar, "Instructions", new Color32(255, 251, 231, 255));
        LearningUI.Anchor(note.rectTransform, new Vector2(.28f, -.08f), new Vector2(.72f, .24f));
        instructionText = LearningUI.AddText(note.transform, "Instruction", "", 46f, LearningUI.Ink);
        LearningUI.Anchor(instructionText.rectTransform, new Vector2(.04f, .04f), new Vector2(.96f, .96f));
        instructionText.textWrappingMode = TextWrappingModes.NoWrap;
        // Stars counter
        Image starsPill = LearningUI.AddPanel(topBar, "Stars Pill", new Color32(255, 251, 231, 255));
        starsPill.rectTransform.anchorMin = starsPill.rectTransform.anchorMax = new Vector2(1f, 1f);
        starsPill.rectTransform.pivot = new Vector2(1f, 1f);
        starsPill.rectTransform.sizeDelta = new Vector2(250f, 110f);
        starsPill.rectTransform.anchoredPosition = new Vector2(-40f, -34f);
        Image starIcon = LearningUI.AddGlyph(starsPill.rectTransform, "Star", content.starSprite != null ? content.starSprite : LearningUI.StarSprite,
            content.starSprite != null ? Color.white : new Color(1f, 0.8f, 0.2f, 1f));
        LearningUI.Place(starIcon.rectTransform, new Vector2(-70f, 0f), new Vector2(80f, 80f));
        starsText = LearningUI.AddText(starsPill.rectTransform, "Stars", "0", 56f, LearningUI.Ink);
        LearningUI.Place(starsText.rectTransform, new Vector2(40f, 0f), new Vector2(140f, 90f));
    }

    // ------------------------------------------------------------------ hub

    private float hubPosition = 1f;
    private ScrollRect hubScroll;

    public void ShowHub()
    {
        ClearScreen();
        inGame = false;
        SetTitle("More Games");
        instructionText.transform.parent.gameObject.SetActive(false);
        RefreshStars();

        const int columns = 3;
        int rows = Mathf.CeilToInt(Games.Length / (float)columns);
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
        hubScroll = list.gameObject.AddComponent<ScrollRect>();
        hubScroll.viewport = viewport;
        hubScroll.content = grid;
        hubScroll.horizontal = false;
        hubScroll.movementType = ScrollRect.MovementType.Clamped;
        hubScroll.scrollSensitivity = 65f;
        hubScroll.verticalScrollbar = bar;
        hubScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        for (int i = 0; i < Games.Length; i++)
        {
            Vector2 min = new Vector2((i % columns) / (float)columns, 1f - (i / columns + 1f) / rows);
            Vector2 max = min + new Vector2(1f / columns, 1f / rows);
            BuildGameTile(grid, Games[i], min, max, i);
        }
        Canvas.ForceUpdateCanvases();
        hubScroll.verticalNormalizedPosition = hubPosition;
    }

    private void BuildGameTile(RectTransform parent, GameInfo info, Vector2 min, Vector2 max, int index)
    {
        RectTransform cell = LearningUI.NewRect(info.Title, parent);
        LearningUI.Anchor(cell, min, max);

        Button button = LearningUI.AddButton(cell, "Tile", null, info.Color, () =>
        {
            PlaySfx(content.tapClip);
            OpenGame(info.Kind);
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

        TextMeshProUGUI label = LearningUI.AddText(paper.transform, "Name", info.Title, 54f, LearningUI.Ink);
        LearningUI.Anchor(label.rectTransform, new Vector2(.035f, .025f), new Vector2(.965f, .286f));
        label.textWrappingMode = TextWrappingModes.NoWrap;

        int stars = GetStars(info.Kind);
        if (stars > 0 || !Application.isPlaying)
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
        StartCoroutine(DelayedPop(tile, 0.05f * index));
    }

    private IEnumerator DelayedPop(Transform t, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        yield return LearningUI.ScaleTo(t, Vector3.one, 0.35f, true);
    }

    // ------------------------------------------------------------------ set picker

    public static bool GameUsesSets(LearningGameKind kind)
    {
        return kind != LearningGameKind.ShapeTracing && kind != LearningGameKind.CasePairs;
    }

    public List<LearningSet> SetsFor(LearningGameKind kind)
    {
        List<LearningSet> result = new List<LearningSet>();
        foreach (LearningSet set in content.sets)
        {
            if (set == null || set.Count == 0) continue;
            if (kind == LearningGameKind.BeforeAfter && set.Count < 5) continue;
            switch (kind)
            {
                case LearningGameKind.CountAndTap:
                    if (set.id == LearningSetId.EnglishDigits || set.id == LearningSetId.NepaliDigits) result.Add(set);
                    break;
                case LearningGameKind.SoundMatch:
                    if (set.HasSounds) result.Add(set);
                    break;
                default:
                    result.Add(set);
                    break;
            }
        }

        return result;
    }

    public void OpenGame(LearningGameKind kind)
    {
        if (!GameUsesSets(kind))
        {
            StartGame(kind, null);
            return;
        }

        List<LearningSet> sets = SetsFor(kind);
        if (sets.Count == 0)
        {
            Debug.LogWarning("LearningGamesApp: no letter sets available for " + kind);
            StartGame(kind, null);
            return;
        }

        ShowSetPicker(kind, sets);
    }

    private void ShowSetPicker(LearningGameKind kind, List<LearningSet> sets)
    {
        ClearScreen();
        inGame = true;
        activeKind = kind;
        GameInfo info = InfoFor(kind);
        SetTitle(info.Title);
        RefreshStars();
        SetInstruction(kind == LearningGameKind.CountAndTap ? "Choose your numbers" : "Choose a set");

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
            if (Application.isPlaying && kind == LearningGameKind.Jigsaw)
                JigsawLetterGame.PrepareAudio(set.Get(LearningMiniGame.CurrentItemIndex(kind, set)).sound);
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
                PlaySfx(content.tapClip);
                PlayerPrefs.SetInt(LastSetKeyPrefix + (int)kind, (int)set.id);
                StartGame(kind, set);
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
            StartCoroutine(DelayedPop(tile, 0.05f * i));
        }
    }

    private static string SetCaption(LearningSet set)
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

    private void ShowBubbleLevels(LearningSet set)
    {
        ClearScreen();
        choosingBubbleLevel = true;
        activeKind = LearningGameKind.ClassicBubblePop;
        inGame = true;
        SetTitle("Bubble Pop");
        SetInstruction(SetCaption(set));
        RefreshStars();
        var area = LearningUI.NewRect("Bubble levels", screenRoot);
        LearningUI.Anchor(area, new Vector2(.06f, .07f), new Vector2(.94f, .77f));
        int columns = set.Count > 14 ? 9 : set.Count > 10 ? 7 : 5;
        int rows = Mathf.CeilToInt((float)set.Count / columns);
        for (int i = 0; i < set.Count; i++)
        {
            int level = i;
            var item = set.Get(i);
            bool done = BubblePopLevelMenu.IsLevelCompleted(item.bubbleLevelIndex);
            bool open = done || i == 0 || BubblePopLevelMenu.IsLevelCompleted(set.Get(i - 1).bubbleLevelIndex);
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
                PlaySfx(content.tapClip);
                BubblePopGameManager.OpenSet(set, level);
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

    // ------------------------------------------------------------------ games

    public void StartGame(LearningGameKind kind, LearningSet set)
    {
        if (kind == LearningGameKind.ClassicBubblePop)
        {
            if (set == null || set.id == LearningSetId.KaKha) BubblePopLevelMenu.OpenFromGames(mainSceneName);
            else ShowBubbleLevels(set);
            return;
        }
        ClearScreen();
        inGame = true;
        activeKind = kind;
        GameInfo info = InfoFor(kind);
        SetTitle(set != null ? info.Title + ": " + set.title : info.Title);
        SetInstruction(info.Hint);
        RefreshStars();

        RectTransform gameRoot = LearningUI.NewRect(info.Title, screenRoot);
        LearningUI.Stretch(gameRoot);
        gameRoot.offsetMax = new Vector2(0f, -200f);

        switch (kind)
        {
            case LearningGameKind.Jigsaw: activeGame = gameRoot.gameObject.AddComponent<JigsawLetterGame>(); break;
            case LearningGameKind.ShapeTracing: activeGame = gameRoot.gameObject.AddComponent<ShapeTracingGame>(); break;
            case LearningGameKind.MemoryCards: activeGame = gameRoot.gameObject.AddComponent<MemoryCardsGame>(); break;
            case LearningGameKind.CountAndTap: activeGame = gameRoot.gameObject.AddComponent<CountAndTapGame>(); break;
            case LearningGameKind.BubblePop: activeGame = gameRoot.gameObject.AddComponent<BubblePopAllGame>(); break;
            case LearningGameKind.SoundMatch: activeGame = gameRoot.gameObject.AddComponent<LetterSoundMatchGame>(); break;
            case LearningGameKind.CasePairs: activeGame = gameRoot.gameObject.AddComponent<CasePairsGame>(); break;
            case LearningGameKind.BeforeAfter: activeGame = gameRoot.gameObject.AddComponent<BeforeAfterGame>(); break;
        }

        if (activeGame != null) activeGame.Begin(this, gameRoot, set, kind);
    }

    public void GoBack()
    {
        StopVoice();
        if (choosingBubbleLevel)
        {
            OpenGame(LearningGameKind.ClassicBubblePop);
            return;
        }
        if (inGame)
        {
            ShowHub();
            return;
        }

        SmoothSceneLoader.LoadScene(mainSceneName);
    }

    private void ClearScreen()
    {
        ForgetScreenLayout();
        if (hubScroll != null)
        {
            hubPosition = Mathf.Clamp01(hubScroll.verticalNormalizedPosition);
            hubScroll = null;
        }
        choosingBubbleLevel = false;
        StopAllCoroutines();
        celebrating = false;
        if (activeGame != null)
        {
            activeGame.StopAllCoroutines();
            activeGame = null;
        }

        LearningUI.DestroyChildren(screenRoot);
        if (overlayRoot != null) LearningUI.DestroyChildren(overlayRoot);
    }

    private GameInfo InfoFor(LearningGameKind kind)
    {
        foreach (GameInfo g in Games)
        {
            if (g.Kind == kind) return g;
        }

        return Games[0];
    }

    public void SetTitle(string text)
    {
        if (titleText != null) titleText.text = LayoutCaption(titleText, text);
    }

    public void SetInstruction(string text)
    {
        if (instructionText == null) return;
        instructionText.transform.parent.gameObject.SetActive(true);
        instructionText.text = LayoutCaption(instructionText, text);
    }

    // ------------------------------------------------------------------ stars

    public int GetStars(LearningGameKind kind) => kind == LearningGameKind.ClassicBubblePop
        ? BubblePopLevelMenu.GetCompletedLevelCount(BubblePopLevelMenu.TotalLevels)
        : PlayerPrefs.GetInt(StarsKeyPrefix + (int)kind, 0);

    public void AddStars(int amount)
    {
        if (amount <= 0) return;
        PlayerPrefs.SetInt(StarsKeyPrefix + (int)activeKind, GetStars(activeKind) + amount);
        PlayerPrefs.Save();
        RefreshStars();
        if (starsText != null) StartCoroutine(LearningUI.Punch(starsText.transform.parent, 0.2f, 0.35f));
    }

    private void RefreshStars()
    {
        if (starsText == null) return;
        int total = 0;
        if (inGame)
        {
            total = GetStars(activeKind);
        }
        else
        {
            foreach (GameInfo g in Games) total += GetStars(g.Kind);
        }

        starsText.text = total.ToString();
    }

    // ------------------------------------------------------------------ celebration

    /// <summary>Shows a "Great job!" burst with confetti and the earned stars, then calls <paramref name="then"/>.</summary>
    public void Celebrate(string message, int stars, Action then, float holdSeconds = 1.8f)
    {
        StartCoroutine(CelebrateRoutine(message, stars, then, holdSeconds));
    }

    private IEnumerator CelebrateRoutine(string message, int stars, Action then, float holdSeconds)
    {
        celebrating = true;
        if (Application.isPlaying)
        {
            PlaySfx(content.winClip);
            AddStars(stars);
        }

        RectTransform layer = LearningUI.Stretch(LearningUI.NewRect("Celebration", overlayRoot));
        CanvasGroup group = layer.gameObject.AddComponent<CanvasGroup>();
        Image dim = LearningUI.AddImage(layer, "Dim", null, new Color32(16, 39, 80, 157), true);
        LearningUI.Stretch(dim.rectTransform);
        bool skipped = false;
        Button skip = dim.gameObject.AddComponent<Button>();
        skip.transition = Selectable.Transition.None;
        skip.onClick.AddListener(() => skipped = true);

        Image burst = LearningUI.AddImage(layer, "Burst", LearningUI.SoftCircleSprite, new Color(1f, 0.95f, 0.6f, 0.9f));
        LearningUI.Place(burst.rectTransform, new Vector2(0f, 40f), new Vector2(900f, 900f));
        burst.gameObject.AddComponent<LearningFloat>().spin = 25f;

        Image banner = LearningUI.AddBoard(layer, "Banner");
        LearningUI.Place(banner.rectTransform, new Vector2(0f, 60f), new Vector2(860f, 320f));
        TextMeshProUGUI text = LearningUI.AddText(banner.rectTransform, "Text", message, 96f, LearningUI.Ink);
        LearningUI.Anchor(text.rectTransform, new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.95f));

        List<Transform> starIcons = new List<Transform>();
        int shownStars = Mathf.Clamp(stars, 1, 3);
        for (int i = 0; i < shownStars; i++)
        {
            Image s = LearningUI.AddGlyph(banner.rectTransform, "Star", content.starSprite != null ? content.starSprite : LearningUI.StarSprite,
                content.starSprite != null ? Color.white : new Color(1f, 0.8f, 0.2f, 1f));
            LearningUI.Place(s.rectTransform, new Vector2((i - (shownStars - 1) * 0.5f) * 130f, -70f), new Vector2(110f, 110f));
            if (Application.isPlaying) s.rectTransform.localScale = Vector3.zero;
            starIcons.Add(s.transform);
        }

        if (!Application.isPlaying) yield break;
        banner.rectTransform.localScale = Vector3.zero;
        StartCoroutine(Confetti(layer, 70));
        yield return LearningUI.ScaleTo(banner.transform, Vector3.one, 0.35f, true);
        foreach (Transform s in starIcons)
        {
            StartCoroutine(LearningUI.ScaleTo(s, Vector3.one, 0.3f, true));
            PlaySfx(content.popClip, 0.6f);
            yield return new WaitForSecondsRealtime(0.15f);
        }

        float t = 0f;
        while (t < holdSeconds && !skipped)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return LearningUI.Fade(group, 0f, 0.25f);
        Destroy(layer.gameObject);
        celebrating = false;
        then?.Invoke();
    }

    public IEnumerator Confetti(RectTransform parent, int count)
    {
        List<RectTransform> bits = new List<RectTransform>();
        List<Vector2> vel = new List<Vector2>();
        List<float> spin = new List<float>();
        for (int i = 0; i < count; i++)
        {
            Image img = LearningUI.AddImage(parent, "Confetti", i % 3 == 0 ? LearningUI.StarSprite : LearningUI.RoundedSprite, LearningUI.PaletteColor(i));
            img.type = Image.Type.Simple;
            float s = UnityEngine.Random.Range(18f, 36f);
            LearningUI.Place(img.rectTransform, new Vector2(UnityEngine.Random.Range(-200f, 200f), UnityEngine.Random.Range(-60f, 120f)), new Vector2(s, s * (i % 3 == 0 ? 1f : 0.6f)));
            bits.Add(img.rectTransform);
            vel.Add(new Vector2(UnityEngine.Random.Range(-900f, 900f), UnityEngine.Random.Range(500f, 1300f)));
            spin.Add(UnityEngine.Random.Range(-360f, 360f));
        }

        float t = 0f;
        while (t < 2.6f && parent != null)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            for (int i = 0; i < bits.Count; i++)
            {
                if (bits[i] == null) continue;
                Vector2 v = vel[i];
                v.y -= 1600f * dt;
                v.x *= 1f - 0.8f * dt;
                vel[i] = v;
                bits[i].anchoredPosition += v * dt;
                bits[i].Rotate(0f, 0f, spin[i] * dt);
            }

            yield return null;
        }

        foreach (RectTransform b in bits)
        {
            if (b != null) Destroy(b.gameObject);
        }
    }

    /// <summary>Little sparkle ring at a local position in <paramref name="parent"/>, used for correct answers.</summary>
    public void Sparkle(RectTransform parent, Vector2 position, Color color)
    {
        StartCoroutine(SparkleRoutine(parent, position, color));
    }

    private IEnumerator SparkleRoutine(RectTransform parent, Vector2 position, Color color)
    {
        List<RectTransform> bits = new List<RectTransform>();
        const int n = 10;
        for (int i = 0; i < n; i++)
        {
            Image img = LearningUI.AddGlyph(parent, "Sparkle", LearningUI.StarSprite, LearningUI.Lighten(color, 0.3f));
            LearningUI.Place(img.rectTransform, position, new Vector2(34f, 34f));
            bits.Add(img.rectTransform);
        }

        float t = 0f;
        const float duration = 0.55f;
        while (t < duration && parent != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            for (int i = 0; i < n; i++)
            {
                if (bits[i] == null) continue;
                float a = i * Mathf.PI * 2f / n;
                bits[i].anchoredPosition = position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (40f + 150f * (1f - (1f - k) * (1f - k)));
                bits[i].localScale = Vector3.one * (1f - k);
            }

            yield return null;
        }

        foreach (RectTransform b in bits)
        {
            if (b != null) Destroy(b.gameObject);
        }
    }

    // ------------------------------------------------------------------ audio

    private bool SoundAllowed => GlobalSoundManager.Instance == null || GlobalSoundManager.Instance.SoundEnabled;
    private float SoundVolume => GlobalSoundManager.Instance != null ? GlobalSoundManager.Instance.SoundVolume : 1f;

    public void PlaySfx(AudioClip clip, float volume = 1f)
    {
        if (clip == null || !SoundAllowed) return;
        if (GlobalSoundManager.Instance != null)
        {
            GlobalSoundManager.Instance.PlaySfx(clip, volume);
            return;
        }

        sfxSource.PlayOneShot(clip, volume);
    }

    /// <summary>Plays a letter/number voice clip, cutting off the previous one. Returns its length in seconds.</summary>
    public float PlayVoice(AudioClip clip)
    {
        if (clip == null || voiceSource == null) return 0f;
        voiceSource.Stop();
        if (!SoundAllowed) return clip.length;
        voiceSource.volume = SoundVolume;
        voiceSource.clip = clip;
        voiceSource.Play();
        return clip.length;
    }

    public void StopVoice()
    {
        if (voiceSource != null) voiceSource.Stop();
    }

    public bool IsVoicePlaying => voiceSource != null && voiceSource.isPlaying;
}

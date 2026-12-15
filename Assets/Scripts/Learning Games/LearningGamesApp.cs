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
    CasePairs = 6
}

/// <summary>
/// Root of the "Learning Games" scene. Builds the canvas, the games hub, the letter-set picker and
/// hosts one <see cref="LearningMiniGame"/> at a time. The scene only needs one GameObject with this component.
/// </summary>
public class LearningGamesApp : MonoBehaviour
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
        new GameInfo(LearningGameKind.BubblePop, "Bubble Pop", "Pop the bubbles that match", new Color(0.3f, 0.78f, 0.85f, 1f)),
        new GameInfo(LearningGameKind.SoundMatch, "Sound Match", "Listen and pick the letter", new Color(1f, 0.55f, 0.72f, 1f)),
        new GameInfo(LearningGameKind.CasePairs, "Big & Small", "Match big letters to small letters", new Color(1f, 0.74f, 0.3f, 1f))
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

        LearningUI.Font = content.font;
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

        if (content.backgroundSprite != null)
        {
            Image art = LearningUI.AddImage(bg, "Art", content.backgroundSprite, new Color(1f, 1f, 1f, 0.55f));
            LearningUI.Stretch(art.rectTransform);
            art.preserveAspect = false;
        }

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

        // Title pill
        Image pill = LearningUI.AddPanel(topBar, "Title Pill", new Color(1f, 1f, 1f, 0.92f));
        pill.rectTransform.anchorMin = pill.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        pill.rectTransform.pivot = new Vector2(0.5f, 1f);
        pill.rectTransform.sizeDelta = new Vector2(820f, 120f);
        pill.rectTransform.anchoredPosition = new Vector2(0f, -28f);
        titleText = LearningUI.AddText(pill.rectTransform, "Title", "Fun Games", 66f, LearningUI.Ink);
        LearningUI.Stretch(titleText.rectTransform, 12f);
        titleText.rectTransform.offsetMax = new Vector2(-12f, -6f);

        instructionText = LearningUI.AddText(topBar, "Instruction", "", 40f, Color.white);
        instructionText.rectTransform.anchorMin = instructionText.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        instructionText.rectTransform.pivot = new Vector2(0.5f, 1f);
        instructionText.rectTransform.sizeDelta = new Vector2(1200f, 60f);
        instructionText.rectTransform.anchoredPosition = new Vector2(0f, -150f);
        LearningUI.AddOutline(instructionText);

        // Stars counter
        Image starsPill = LearningUI.AddPanel(topBar, "Stars Pill", new Color(1f, 1f, 1f, 0.92f));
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

    public void ShowHub()
    {
        ClearScreen();
        inGame = false;
        SetTitle("Fun Games");
        SetInstruction("Pick a game to play!");
        RefreshStars();

        RectTransform grid = LearningUI.NewRect("Games Grid", screenRoot);
        LearningUI.Anchor(grid, new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.78f));

        // 4 on the top row, 3 on the bottom row.
        for (int i = 0; i < Games.Length; i++)
        {
            int row = i < 4 ? 0 : 1;
            int col = row == 0 ? i : i - 4;
            int perRow = row == 0 ? 4 : 3;
            float cellW = 1f / 4f;
            float startX = (1f - perRow * cellW) * 0.5f;
            Vector2 min = new Vector2(startX + col * cellW, row == 0 ? 0.5f : 0f);
            Vector2 max = new Vector2(min.x + cellW, row == 0 ? 1f : 0.5f);
            BuildGameTile(grid, Games[i], min, max, i);
        }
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
        LearningUI.Stretch(tile, 18f);

        RectTransform face = (RectTransform)button.targetGraphic.transform;
        RectTransform iconArea = LearningUI.NewRect("Icon", face);
        LearningUI.Anchor(iconArea, new Vector2(0.12f, 0.3f), new Vector2(0.88f, 0.94f));
        BuildGameIcon(iconArea, info.Kind, info.Color);

        TextMeshProUGUI label = LearningUI.AddText(face, "Name", info.Title, 46f, Color.white);
        LearningUI.Anchor(label.rectTransform, new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.3f));
        LearningUI.AddOutline(label);

        int stars = PlayerPrefs.GetInt(StarsKeyPrefix + (int)info.Kind, 0);
        if (stars > 0)
        {
            Image badge = LearningUI.AddPanel(face, "Stars Badge", new Color(1f, 1f, 1f, 0.95f));
            badge.rectTransform.anchorMin = badge.rectTransform.anchorMax = new Vector2(1f, 1f);
            badge.rectTransform.pivot = new Vector2(1f, 1f);
            badge.rectTransform.sizeDelta = new Vector2(130f, 56f);
            badge.rectTransform.anchoredPosition = new Vector2(-10f, -10f);
            Image s = LearningUI.AddGlyph(badge.rectTransform, "Star", content.starSprite != null ? content.starSprite : LearningUI.StarSprite,
                content.starSprite != null ? Color.white : new Color(1f, 0.8f, 0.2f, 1f));
            LearningUI.Place(s.rectTransform, new Vector2(-36f, 0f), new Vector2(42f, 42f));
            TextMeshProUGUI t = LearningUI.AddText(badge.rectTransform, "Count", stars.ToString(), 34f, LearningUI.Ink);
            LearningUI.Place(t.rectTransform, new Vector2(20f, 0f), new Vector2(70f, 50f));
        }

        tile.localScale = Vector3.zero;
        StartCoroutine(DelayedPop(tile, 0.05f * index));
    }

    private IEnumerator DelayedPop(Transform t, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        yield return LearningUI.ScaleTo(t, Vector3.one, 0.35f, true);
    }

    private void BuildGameIcon(RectTransform area, LearningGameKind kind, Color color)
    {
        Color light = new Color(1f, 1f, 1f, 0.95f);
        switch (kind)
        {
            case LearningGameKind.Jigsaw:
            {
                LearningSet set = content.GetSet(LearningSetId.Uppercase);
                Image card = LearningUI.AddPanel(area, "Card", light);
                LearningUI.Place(card.rectTransform, Vector2.zero, new Vector2(190f, 190f));
                if (set != null && set.Count > 0)
                {
                    Image g = LearningUI.AddGlyph(card.rectTransform, "A", set.Get(0).glyph);
                    LearningUI.Stretch(g.rectTransform, 22f);
                }

                Image piece = LearningUI.AddImage(area, "Piece", JigsawShapes.Get(1, 1, -1, 0, 128), LearningUI.Lighten(color, 0.4f));
                LearningUI.Place(piece.rectTransform, new Vector2(90f, -70f), new Vector2(110f, 110f));
                piece.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -15f);
                break;
            }
            case LearningGameKind.ShapeTracing:
            {
                Image star = LearningUI.AddGlyph(area, "Star", LearningUI.StarSprite, light);
                LearningUI.Place(star.rectTransform, new Vector2(-30f, 10f), new Vector2(180f, 180f));
                Image heart = LearningUI.AddGlyph(area, "Heart", LearningUI.HeartSprite, new Color(1f, 0.45f, 0.55f, 1f));
                LearningUI.Place(heart.rectTransform, new Vector2(80f, -60f), new Vector2(100f, 100f));
                if (content.handSprite != null)
                {
                    Image hand = LearningUI.AddGlyph(area, "Hand", content.handSprite);
                    LearningUI.Place(hand.rectTransform, new Vector2(70f, 40f), new Vector2(110f, 110f));
                }

                break;
            }
            case LearningGameKind.MemoryCards:
            {
                for (int i = 0; i < 2; i++)
                {
                    Image card = LearningUI.AddPanel(area, "Card", i == 0 ? light : LearningUI.Darken(color, 0.2f));
                    LearningUI.Place(card.rectTransform, new Vector2(i == 0 ? -55f : 55f, i == 0 ? 5f : -5f), new Vector2(130f, 175f));
                    card.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 10f : -10f);
                    if (i == 1)
                    {
                        Image q = LearningUI.AddGlyph(card.rectTransform, "Star", LearningUI.StarSprite, new Color(1f, 1f, 1f, 0.8f));
                        LearningUI.Stretch(q.rectTransform, 30f);
                    }
                    else
                    {
                        LearningSet set = content.GetSet(LearningSetId.KaKha);
                        if (set != null && set.Count > 0)
                        {
                            Image g = LearningUI.AddGlyph(card.rectTransform, "Ka", set.Get(0).glyph);
                            LearningUI.Stretch(g.rectTransform, 14f);
                        }
                    }
                }

                break;
            }
            case LearningGameKind.CountAndTap:
            {
                Sprite[] shapes = { LearningUI.FruitSprite, LearningUI.StarSprite, LearningUI.BalloonSprite };
                for (int i = 0; i < 3; i++)
                {
                    Image s = LearningUI.AddGlyph(area, "Thing", shapes[i], LearningUI.PaletteColor(i));
                    LearningUI.Place(s.rectTransform, new Vector2(-90f + i * 90f, 40f), new Vector2(84f, 84f));
                }

                LearningSet en = content.GetSet(LearningSetId.EnglishDigits);
                LearningSet ne = content.GetSet(LearningSetId.NepaliDigits);
                if (en != null && en.FindByNumber(3) != null)
                {
                    Image g = LearningUI.AddGlyph(area, "3", en.FindByNumber(3).glyph);
                    LearningUI.Place(g.rectTransform, new Vector2(-50f, -65f), new Vector2(100f, 100f));
                }

                if (ne != null && ne.FindByNumber(3) != null)
                {
                    Image g = LearningUI.AddGlyph(area, "३", ne.FindByNumber(3).glyph);
                    LearningUI.Place(g.rectTransform, new Vector2(55f, -65f), new Vector2(100f, 100f));
                }

                break;
            }
            case LearningGameKind.BubblePop:
            {
                LearningSet set = content.GetSet(LearningSetId.Lowercase);
                for (int i = 0; i < 3; i++)
                {
                    Image b = LearningUI.AddImage(area, "Bubble", LearningUI.BubbleSprite, LearningUI.Lighten(LearningUI.PaletteColor(i + 2), 0.2f));
                    float s = i == 0 ? 150f : 95f;
                    LearningUI.Place(b.rectTransform, i == 0 ? new Vector2(-20f, -5f) : new Vector2(i == 1 ? 95f : -110f, i == 1 ? 60f : 70f), new Vector2(s, s));
                    if (set != null && set.Count > i)
                    {
                        Image g = LearningUI.AddGlyph(b.rectTransform, "Letter", set.Get(i).glyph);
                        LearningUI.Stretch(g.rectTransform, s * 0.2f);
                    }
                }

                break;
            }
            case LearningGameKind.SoundMatch:
            {
                Image speaker = LearningUI.AddImage(area, "Speaker", LearningUI.CircleSprite, light);
                LearningUI.Place(speaker.rectTransform, new Vector2(-40f, 10f), new Vector2(170f, 170f));
                SpeakerIcon.Build(speaker.rectTransform, color);
                LearningSet set = content.GetSet(LearningSetId.Uppercase);
                if (set != null && set.Count > 1)
                {
                    Image g = LearningUI.AddGlyph(area, "B", set.Get(1).glyph);
                    LearningUI.Place(g.rectTransform, new Vector2(90f, -60f), new Vector2(110f, 110f));
                }

                break;
            }
            case LearningGameKind.CasePairs:
            {
                LearningSet up = content.GetSet(LearningSetId.Uppercase);
                LearningSet low = content.GetSet(LearningSetId.Lowercase);
                Image a = LearningUI.AddPanel(area, "Upper", light);
                LearningUI.Place(a.rectTransform, new Vector2(-75f, 30f), new Vector2(130f, 130f));
                Image b = LearningUI.AddPanel(area, "Lower", light);
                LearningUI.Place(b.rectTransform, new Vector2(75f, -30f), new Vector2(130f, 130f));
                if (up != null && up.Count > 0)
                {
                    Image g = LearningUI.AddGlyph(a.rectTransform, "A", up.Get(0).glyph);
                    LearningUI.Stretch(g.rectTransform, 14f);
                }

                if (low != null && low.Count > 0)
                {
                    Image g = LearningUI.AddGlyph(b.rectTransform, "a", low.Get(0).glyph);
                    LearningUI.Stretch(g.rectTransform, 14f);
                }

                break;
            }
        }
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
        SetInstruction(kind == LearningGameKind.CountAndTap ? "Which numbers do you want to count with?" : "What do you want to play with?");

        RectTransform area = LearningUI.NewRect("Set Picker", screenRoot);
        LearningUI.Anchor(area, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.76f));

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
                PlaySfx(content.tapClip);
                PlayerPrefs.SetInt(LastSetKeyPrefix + (int)kind, (int)set.id);
                StartGame(kind, set);
            });
            RectTransform tile = (RectTransform)b.transform;
            LearningUI.Stretch(tile, 22f);
            RectTransform face = (RectTransform)b.targetGraphic.transform;

            // Preview: up to three glyphs from the set.
            RectTransform preview = LearningUI.NewRect("Preview", face);
            LearningUI.Anchor(preview, new Vector2(0.06f, 0.32f), new Vector2(0.94f, 0.95f));
            int shown = Mathf.Min(3, set.Count);
            for (int k = 0; k < shown; k++)
            {
                Image chip = LearningUI.AddPanel(preview, "Chip", new Color(1f, 1f, 1f, 0.92f));
                float w = 1f / shown;
                LearningUI.Anchor(chip.rectTransform, new Vector2(k * w, 0f), new Vector2((k + 1) * w, 1f));
                chip.rectTransform.offsetMin = new Vector2(8f, 8f);
                chip.rectTransform.offsetMax = new Vector2(-8f, -8f);
                Image g = LearningUI.AddGlyph(chip.rectTransform, "Glyph", set.Get(k).glyph);
                LearningUI.Stretch(g.rectTransform, 10f);
            }

            TextMeshProUGUI label = LearningUI.AddText(face, "Title", set.title, 54f, Color.white);
            LearningUI.Anchor(label.rectTransform, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.3f));
            LearningUI.AddOutline(label);

            tile.localScale = Vector3.zero;
            StartCoroutine(DelayedPop(tile, 0.05f * i));
        }
    }

    // ------------------------------------------------------------------ games

    public void StartGame(LearningGameKind kind, LearningSet set)
    {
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
        }

        if (activeGame != null) activeGame.Begin(this, gameRoot, set, kind);
    }

    public void GoBack()
    {
        StopVoice();
        if (inGame)
        {
            ShowHub();
            return;
        }

        SmoothSceneLoader.LoadScene(mainSceneName);
    }

    private void ClearScreen()
    {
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
        if (titleText != null) titleText.text = text;
    }

    public void SetInstruction(string text)
    {
        if (instructionText != null) instructionText.text = text;
    }

    // ------------------------------------------------------------------ stars

    public int GetStars(LearningGameKind kind) => PlayerPrefs.GetInt(StarsKeyPrefix + (int)kind, 0);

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
        PlaySfx(content.winClip);
        AddStars(stars);

        RectTransform layer = LearningUI.Stretch(LearningUI.NewRect("Celebration", overlayRoot));
        CanvasGroup group = layer.gameObject.AddComponent<CanvasGroup>();
        Image dim = LearningUI.AddImage(layer, "Dim", null, new Color(0.2f, 0.1f, 0.35f, 0.25f), true);
        LearningUI.Stretch(dim.rectTransform);
        bool skipped = false;
        Button skip = dim.gameObject.AddComponent<Button>();
        skip.transition = Selectable.Transition.None;
        skip.onClick.AddListener(() => skipped = true);

        Image burst = LearningUI.AddImage(layer, "Burst", LearningUI.SoftCircleSprite, new Color(1f, 0.95f, 0.6f, 0.9f));
        LearningUI.Place(burst.rectTransform, new Vector2(0f, 40f), new Vector2(900f, 900f));
        burst.gameObject.AddComponent<LearningFloat>().spin = 25f;

        Image banner = LearningUI.AddPanel(layer, "Banner", Color.white);
        LearningUI.Place(banner.rectTransform, new Vector2(0f, 60f), new Vector2(860f, 300f));
        TextMeshProUGUI text = LearningUI.AddText(banner.rectTransform, "Text", message, 96f, LearningUI.Ink);
        LearningUI.Anchor(text.rectTransform, new Vector2(0.05f, 0.42f), new Vector2(0.95f, 0.95f));

        List<Transform> starIcons = new List<Transform>();
        int shownStars = Mathf.Clamp(stars, 1, 3);
        for (int i = 0; i < shownStars; i++)
        {
            Image s = LearningUI.AddGlyph(banner.rectTransform, "Star", content.starSprite != null ? content.starSprite : LearningUI.StarSprite,
                content.starSprite != null ? Color.white : new Color(1f, 0.8f, 0.2f, 1f));
            LearningUI.Place(s.rectTransform, new Vector2((i - (shownStars - 1) * 0.5f) * 130f, -70f), new Vector2(110f, 110f));
            s.rectTransform.localScale = Vector3.zero;
            starIcons.Add(s.transform);
        }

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

using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Root of the "Learning Games" scene. Builds the canvas, the games hub, the letter-set picker and
/// hosts one <see cref="LearningMiniGame"/> at a time. The scene only needs one GameObject with this component.
/// </summary>
public partial class LearningGamesApp : MonoBehaviour, ILearningGameHost
{
    public const string SceneName = "Learning Games";
    public const string StarsKeyPrefix = LearningProgress.StarsKeyPrefix;
    public const string LastSetKeyPrefix = LearningProgress.LastSetKeyPrefix;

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
    private ILearningAudio audioService;
    private LearningMiniGame activeGame;
    private LearningGameKind activeKind;
    private bool inGame;
    private bool choosingBubbleLevel;
    private bool celebrating;

    public LearningGamesContent Content => content;
    public LearningProgress Progress { get; } = new LearningProgress(PlayerPrefsStore.Local, BubblePopProgress.Local);
    public RectTransform CanvasRoot => canvasRoot;
    public RectTransform OverlayRoot => overlayRoot;
    public Vector2 ReferenceResolution => referenceResolution;
    public bool IsCelebrating => celebrating;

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
        audioService = new LearningAudio(gameObject);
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

    [UnityEditor.MenuItem("Tools/Meadow UI/Learning games/Preview Drawing Board")]
    private static void PreviewDrawing() => SelectPreview(true, LearningGameKind.DrawingBoard);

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
            ? LayoutPage.BubbleLevels : kind == LearningGameKind.CasePairs || kind == LearningGameKind.BeforeAfter ||
                kind == LearningGameKind.DrawingBoard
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
        menus = new LearningMenuView(screenRoot, content, routine => StartCoroutine(routine));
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
    private LearningMenuView menus;

    public void ShowHub()
    {
        ClearScreen();
        inGame = false;
        SetTitle("More Games");
        instructionText.transform.parent.gameObject.SetActive(false);
        RefreshStars();

        hubScroll = menus.BuildHub(hubPosition, GetStars, kind =>
        {
            PlaySfx(content.tapClip);
            OpenGame(kind);
        });
    }

    // ------------------------------------------------------------------ set picker

    public static bool GameUsesSets(LearningGameKind kind) => LearningGameCatalog.Get(kind).UsesSets;

    public List<LearningSet> SetsFor(LearningGameKind kind)
    {
        var game = LearningGameCatalog.Get(kind);
        return game.UsesSets ? content.sets.FindAll(game.Supports) : new List<LearningSet>();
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
            ShowHub();
            return;
        }

        ShowSetPicker(kind, sets);
    }

    private void ShowSetPicker(LearningGameKind kind, List<LearningSet> sets)
    {
        ClearScreen();
        inGame = true;
        activeKind = kind;
        LearningGameDefinition info = LearningGameCatalog.Get(kind);
        SetTitle(info.Title);
        RefreshStars();
        SetInstruction(kind == LearningGameKind.CountAndTap ? "Choose your numbers" : "Choose a set");

        if (Application.isPlaying && info.PreloadFirstClip)
            foreach (var option in sets)
                LearningAudio.Prepare(option.Get(Progress.CurrentItem(kind, option)).sound);

        menus.BuildSets(sets, set =>
        {
            PlaySfx(content.tapClip);
            Progress.RememberSet(kind, set.id);
            StartGame(kind, set);
        });
    }

    private void ShowBubbleLevels(LearningSet set)
    {
        ClearScreen();
        choosingBubbleLevel = true;
        activeKind = LearningGameKind.ClassicBubblePop;
        inGame = true;
        SetTitle("Bubble Pop");
        SetInstruction(LearningMenuView.SetCaption(set));
        RefreshStars();
        menus.BuildBubbleLevels(set, BubblePopProgress.Local.IsLevelCompleted, level =>
        {
            PlaySfx(content.tapClip);
            BubblePopGameManager.OpenSet(set, level);
        });
    }

    // ------------------------------------------------------------------ games

    internal void OpenClassicBubblePop(LearningSet set)
    {
        if (set == null || set.id == LearningSetId.KaKha) BubblePopLevelMenu.OpenFromGames(mainSceneName);
        else ShowBubbleLevels(set);
    }

    public void StartGame(LearningGameKind kind, LearningSet set)
    {
        var definition = LearningGameCatalog.Get(kind);
        if (definition.OpenScene != null)
        {
            definition.OpenScene(this, set);
            return;
        }
        if (!definition.Supports(set))
        {
            OpenGame(kind);
            return;
        }
        ClearScreen();
        inGame = true;
        activeKind = kind;
        SetTitle(set != null ? definition.Title + ": " + set.title : definition.Title);
        SetInstruction(definition.Hint);
        RefreshStars();

        RectTransform gameRoot = LearningUI.NewRect(definition.Title, screenRoot);
        LearningUI.Stretch(gameRoot);
        gameRoot.offsetMax = new Vector2(0f, -200f);

        activeGame = definition.Create(gameRoot.gameObject);
        activeGame.Begin(this, gameRoot, set, kind);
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

    public int GetStars(LearningGameKind kind) => Progress.Stars(kind);

    public void AddStars(int amount)
    {
        if (amount <= 0) return;
        Progress.Award(activeKind, amount);
        RefreshStars();
        if (starsText != null) StartCoroutine(LearningUI.Punch(starsText.transform.parent, 0.2f, 0.35f));
    }

    private void RefreshStars()
    {
        if (starsText == null) return;
        starsText.transform.parent.gameObject.SetActive(!inGame || LearningGameCatalog.Get(activeKind).AwardsStars);
        int total = 0;
        if (inGame)
        {
            total = GetStars(activeKind);
        }
        else
        {
            foreach (LearningGameDefinition g in LearningGameCatalog.All) total += GetStars(g.Kind);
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

    public void PlaySfx(AudioClip clip, float volume = 1f) => audioService?.PlaySfx(clip, volume);
    public float PlayVoice(AudioClip clip) => audioService?.PlayVoice(clip) ?? 0f;
    public void StopVoice() => audioService?.StopVoice();
    public bool IsVoicePlaying => audioService?.IsVoicePlaying == true;
}

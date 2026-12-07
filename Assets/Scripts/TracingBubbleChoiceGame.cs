using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Shows a three-choice rising bubble quiz for the active tracing letter.
/// One bubble is correct; two are distractors. Wrong bubbles play feedback but do not pop.
/// </summary>
public class TracingBubbleChoiceGame : MonoBehaviour
{
    [Header("Tracing References")]
    [SerializeField] private PenDrawer penDrawer;
    [SerializeField] private LetterSwitcher letterSwitcher;
    [SerializeField] private TracingSoundManager soundManager;
    [SerializeField] private TracingSetCompletionView setCompletionView;

    [Tooltip("Show the quiz when the entire current letter is completed.")]
    [SerializeField] private bool showOnLetterCompleted = true;

    [Tooltip("Delay before showing the bubble quiz after tracing completes. Keep this in sync with the completion FX duration.")]
    [SerializeField] private float showAfterLetterCompletedDelay = 2.4f;

    [Header("Bubble UI")]
    [Tooltip("Canvas that contains the bubble choices. Auto-detected if empty.")]
    [SerializeField] private Canvas targetCanvas;

    [Tooltip("RectTransform where choice bubbles are placed. Uses the canvas rect if empty.")]
    [SerializeField] private RectTransform choiceArea;

    [Tooltip("Optional prefab with BubblePopBubble, Image, Button, and child content Image. If empty, one is built at runtime.")]
    [SerializeField] private BubblePopBubble bubblePrefab;

    [SerializeField] private Sprite bubbleSprite;
    [SerializeField] private Sprite poppedBubbleSprite;
    [SerializeField] private RuntimeAnimatorController popAnimatorController;

    [Range(0.1f, 0.95f)]
    [SerializeField] private float contentFillPercent = 0.84f;

    [Tooltip("How many bubble choices rise at once. One is correct; the rest are incorrect.")]
    [Range(3, 8)]
    [SerializeField] private int bubblesToRise = 3;

    [Tooltip("Random bubble size range in canvas units.")]
    [SerializeField] private Vector2 bubbleSizeRange = new Vector2(200f, 250f);

    [Tooltip("Extra distance below the canvas bottom where bubbles enter.")]
    [SerializeField] private float spawnBottomOffset = 40f;

    [Tooltip("Random extra distance below the canvas bottom. This staggers entry timing so bubbles do not all rise together.")]
    [SerializeField] private Vector2 spawnStaggerOffsetRange = new Vector2(0f, 180f);

    [Tooltip("Keeps random bubble X positions away from the left/right canvas edges.")]
    [SerializeField] private float horizontalSpawnPadding = 120f;

    [Tooltip("Minimum horizontal spacing between the 3 bubbles when they spawn together.")]
    [SerializeField] private float minimumSpawnSpacing = 180f;

    [Tooltip("How many random X positions to try before accepting the best fallback.")]
    [SerializeField] private int spawnPositionAttempts = 16;

    [Header("Bubble Motion")]
    [Tooltip("Random upward speed for quiz bubbles. Different speeds make each bubble reach the top at a different time.")]
    [SerializeField] private Vector2 riseSpeedRange = new Vector2(95f, 155f);

    [Tooltip("Side-to-side drift strength for quiz bubbles.")]
    [SerializeField] private float wiggleAmplitude = 24f;

    [Tooltip("Side-to-side drift speed for quiz bubbles.")]
    [SerializeField] private float wiggleFrequency = 1.8f;

    [Tooltip("Extra distance past the top before a bubble respawns.")]
    [SerializeField] private float despawnPadding = 80f;

    [Header("Designer Image Pool")]
    [Tooltip("Assign one bubble image pool per tracing set. The correct image comes from the active LetterSequence.")]
    [SerializeField] private List<TracingBubbleImagePool> bubbleImagePools = new List<TracingBubbleImagePool>();

    [Header("Score & Progress")]
    [SerializeField] private int scorePerCorrectBubble = 10;
    [SerializeField] private bool advanceToNextLetterAfterCorrect = true;

    [Header("Correct Answer Showcase")]
    [Tooltip("If true, displays the correct image big in the center of the screen before advancing to the next letter.")]
    [SerializeField] private bool showBigCorrectImageInCenter = true;

    [Tooltip("Size of the big correct image in the center of the screen.")]
    [SerializeField] private Vector2 bigImageDisplaySize = new Vector2(480f, 480f);

    [Tooltip("How many seconds the big correct image stays centered on screen before changing letters.")]
    [SerializeField] private float bigImageDisplayDuration = 2.0f;

    [Tooltip("Optional pre-created Image UI component for the center image. Built at runtime if empty.")]
    [SerializeField] private Image customBigImageDisplay;

    [Tooltip("Optional background dim overlay image.")]
    [SerializeField] private GameObject customBigImageOverlay;

    [Header("Events")]
    [SerializeField] private UnityEvent onCorrectBubbleSelected;
    [SerializeField] private UnityEvent onWrongBubbleSelected;

    private readonly List<BubblePopBubble> activeChoices = new List<BubblePopBubble>();
    private readonly Dictionary<BubblePopBubble, BubbleChoiceData> bubbleDataLookup = new Dictionary<BubblePopBubble, BubbleChoiceData>();
    private Sprite generatedBubbleSprite;
    private Sprite activeCorrectSprite;
    private bool quizActive;
    private bool quizSolved;
    private Coroutine pendingShowRoutine;

    private GameObject runtimeOverlayObject;
    private Image runtimeBigImageComponent;

    private struct BubbleChoiceData
    {
        public bool IsCorrect;
        public Sprite Sprite;
        public Vector2 SpawnPosition;
        public Vector2 Size;
    }

    private void Awake()
    {
        ResolveReferences();
        LoadPopAnimatorIfEmpty();
    }

    private void OnEnable()
    {
        if (penDrawer == null)
        {
#if UNITY_2023_1_OR_NEWER
            penDrawer = FindFirstObjectByType<PenDrawer>();
#else
            penDrawer = FindObjectOfType<PenDrawer>();
#endif
        }

        if (soundManager == null)
        {
#if UNITY_2023_1_OR_NEWER
            soundManager = FindFirstObjectByType<TracingSoundManager>();
#else
            soundManager = FindObjectOfType<TracingSoundManager>();
#endif
        }

        if (letterSwitcher == null)
        {
#if UNITY_2023_1_OR_NEWER
            letterSwitcher = FindFirstObjectByType<LetterSwitcher>();
#else
            letterSwitcher = FindObjectOfType<LetterSwitcher>();
#endif
        }

        if (penDrawer != null)
        {
            penDrawer.TracingRestarted += ResetQuiz;
            if (showOnLetterCompleted)
                penDrawer.OnMaskCompleted.AddListener(ShowForCurrentTracingTarget);
        }
    }

    private void OnDisable()
    {
        if (penDrawer != null)
        {
            penDrawer.TracingRestarted -= ResetQuiz;
            penDrawer.OnMaskCompleted.RemoveListener(ShowForCurrentTracingTarget);
        }

        ResetQuiz();
    }

    private void ResetQuiz()
    {
        StopAllCoroutines();
        pendingShowRoutine = null;
        if (runtimeOverlayObject != null) runtimeOverlayObject.SetActive(false);
        if (customBigImageOverlay != null) customBigImageOverlay.SetActive(false);
        if (setCompletionView != null && setCompletionView.IsVisible)
        {
            setCompletionView.Hide();
            if (letterSwitcher != null) letterSwitcher.NavigationBlocked = false;
        }
        ClearChoices();
    }

    [ContextMenu("Show Bubble Choices")]
    public void ShowForCurrentTracingTarget()
    {
        CancelPendingShow();

        if (showAfterLetterCompletedDelay > 0f && Application.isPlaying)
        {
            pendingShowRoutine = StartCoroutine(ShowForCurrentTracingTargetAfterDelay());
            return;
        }

        ShowForCurrentTracingTargetNow();
    }

    private IEnumerator ShowForCurrentTracingTargetAfterDelay()
    {
        yield return new WaitForSeconds(Mathf.Max(0f, showAfterLetterCompletedDelay));
        pendingShowRoutine = null;
        ShowForCurrentTracingTargetNow();
    }

    private void ShowForCurrentTracingTargetNow()
    {
        Sprite correctSprite = GetCorrectBubbleSprite();
        if (correctSprite == null)
        {
            Debug.LogWarning("[TracingBubbleChoiceGame] No letter-level Bubble Correct Image assigned on the active LetterSequence.");
            return;
        }

        ShowChoices(correctSprite);
    }

    private void CancelPendingShow()
    {
        if (pendingShowRoutine == null)
        {
            return;
        }

        StopCoroutine(pendingShowRoutine);
        pendingShowRoutine = null;
    }

    public void ShowChoices(Sprite correctSprite)
    {
        ResolveReferences();
        if (choiceArea == null || correctSprite == null)
        {
            return;
        }

        ClearChoices();

        int targetBubbleCount = Mathf.Clamp(bubblesToRise, 3, 8);
        int wrongBubbleCount = targetBubbleCount - 1;
        List<Sprite> wrongSprites = BuildWrongSpriteList(correctSprite, wrongBubbleCount);
        if (wrongSprites.Count < wrongBubbleCount)
        {
            Debug.LogWarning($"[TracingBubbleChoiceGame] No distractor images configured for the active set ({penDrawer?.ActiveTracingSet}).", this);
        }

        activeCorrectSprite = correctSprite;
        quizActive = true;
        quizSolved = false;

        List<BubbleChoiceData> choices = new List<BubbleChoiceData>
        {
            new BubbleChoiceData { IsCorrect = true, Sprite = correctSprite }
        };

        for (int i = 0; i < wrongSprites.Count && choices.Count < targetBubbleCount; i++)
        {
            choices.Add(new BubbleChoiceData { IsCorrect = false, Sprite = wrongSprites[i] });
        }

        Shuffle(choices);

        for (int i = 0; i < choices.Count; i++)
        {
            BubbleChoiceData data = choices[i];
            data.Size = GetRandomBubbleSize();
            data.SpawnPosition = GetRandomSpawnPosition(GetActiveSpawnPositions(), data.Size);
            SpawnChoiceBubble(data);
        }
    }

    public void ClearChoices()
    {
        quizActive = false;
        bubbleDataLookup.Clear();

        for (int i = activeChoices.Count - 1; i >= 0; i--)
        {
            if (activeChoices[i] != null)
            {
                Destroy(activeChoices[i].gameObject);
            }
        }

        activeChoices.Clear();
    }

    private Sprite GetCorrectBubbleSprite()
    {
        if (penDrawer == null)
        {
            return null;
        }

        LetterSequence letter = penDrawer.CurrentLetterSequence;
        return letter != null ? letter.BubbleCorrectImage : null;
    }

    private List<Sprite> BuildWrongSpriteList(Sprite correctSprite, int count)
    {
        List<Sprite> availableWrongSprites = new List<Sprite>();

        TracingSet set = penDrawer != null ? penDrawer.ActiveTracingSet : TracingSet.KaKha;
        TracingBubbleImagePool pool = bubbleImagePools.Find(candidate => candidate != null && candidate.Set == set);
        if (pool != null)
        {
            foreach (Sprite sprite in pool.Images)
            {
                if (sprite != null && sprite != correctSprite && !availableWrongSprites.Contains(sprite))
                {
                    availableWrongSprites.Add(sprite);
                }
            }
        }

        List<Sprite> wrongSprites = new List<Sprite>();
        if (availableWrongSprites.Count == 0)
        {
            return wrongSprites;
        }

        Shuffle(availableWrongSprites);
        while (wrongSprites.Count < count)
        {
            for (int i = 0; i < availableWrongSprites.Count && wrongSprites.Count < count; i++)
            {
                wrongSprites.Add(availableWrongSprites[i]);
            }

            Shuffle(availableWrongSprites);
        }

        return wrongSprites;
    }

    private Vector2 GetRandomSpawnPosition(List<Vector2> existingPositions, Vector2 bubbleSize)
    {
        Rect rect = choiceArea != null ? choiceArea.rect : Rect.zero;
        float halfWidth = bubbleSize.x * 0.5f;
        float minX = rect.xMin + horizontalSpawnPadding + halfWidth;
        float maxX = rect.xMax - horizontalSpawnPadding - halfWidth;
        float y = GetCanvasBottomSpawnY(rect, bubbleSize);

        if (minX >= maxX)
        {
            return new Vector2(rect.center.x, y);
        }

        Vector2 bestPosition = new Vector2(Random.Range(minX, maxX), y);
        float bestDistance = GetClosestHorizontalDistance(bestPosition.x, existingPositions);

        for (int i = 0; i < spawnPositionAttempts; i++)
        {
            Vector2 candidate = new Vector2(Random.Range(minX, maxX), y);
            float distance = GetClosestHorizontalDistance(candidate.x, existingPositions);

            if (distance >= minimumSpawnSpacing)
            {
                return candidate;
            }

            if (distance > bestDistance)
            {
                bestDistance = distance;
                bestPosition = candidate;
            }
        }

        return bestPosition;
    }

    private float GetCanvasBottomSpawnY(Rect rect, Vector2 bubbleSize)
    {
        float halfHeight = bubbleSize.y * 0.5f;
        float stagger = Random.Range(
            Mathf.Min(spawnStaggerOffsetRange.x, spawnStaggerOffsetRange.y),
            Mathf.Max(spawnStaggerOffsetRange.x, spawnStaggerOffsetRange.y));

        return rect.yMin - halfHeight - spawnBottomOffset - stagger;
    }

    private List<Vector2> GetActiveSpawnPositions()
    {
        List<Vector2> positions = new List<Vector2>();
        for (int i = 0; i < activeChoices.Count; i++)
        {
            if (activeChoices[i] == null)
            {
                continue;
            }

            RectTransform rectTransform = activeChoices[i].GetComponent<RectTransform>();
            if (rectTransform != null)
            {
                positions.Add(rectTransform.anchoredPosition);
            }
        }

        return positions;
    }

    private float GetClosestHorizontalDistance(float candidateX, List<Vector2> positions)
    {
        if (positions == null || positions.Count == 0)
        {
            return float.MaxValue;
        }

        float closestDistance = float.MaxValue;
        for (int i = 0; i < positions.Count; i++)
        {
            closestDistance = Mathf.Min(closestDistance, Mathf.Abs(candidateX - positions[i].x));
        }

        return closestDistance;
    }

    private Vector2 GetRandomBubbleSize()
    {
        float size = Random.Range(
            Mathf.Min(bubbleSizeRange.x, bubbleSizeRange.y),
            Mathf.Max(bubbleSizeRange.x, bubbleSizeRange.y));

        return new Vector2(size, size);
    }

    private float GetRandomRiseSpeed()
    {
        return Random.Range(
            Mathf.Min(riseSpeedRange.x, riseSpeedRange.y),
            Mathf.Max(riseSpeedRange.x, riseSpeedRange.y));
    }

    private void SpawnChoiceBubble(BubbleChoiceData data)
    {
        if (data.Sprite == null)
        {
            return;
        }

        BubblePopBubble bubble = bubblePrefab != null
            ? Instantiate(bubblePrefab, choiceArea)
            : CreateRuntimeBubble(choiceArea);

        RectTransform bubbleRect = bubble.GetComponent<RectTransform>();
        bubbleRect.anchorMin = new Vector2(0.5f, 0.5f);
        bubbleRect.anchorMax = new Vector2(0.5f, 0.5f);
        bubbleRect.pivot = new Vector2(0.5f, 0.5f);
        bubbleRect.sizeDelta = data.Size;
        bubbleRect.anchoredPosition = data.SpawnPosition;
        bubbleRect.SetAsLastSibling();
        bubble.gameObject.SetActive(true);

        bubble.Configure(
            choiceArea,
            GetBubbleSprite(),
            data.Sprite,
            poppedBubbleSprite,
            popAnimatorController,
            GetRandomRiseSpeed(),
            wiggleAmplitude,
            wiggleFrequency,
            despawnPadding,
            HandleCorrectBubblePopped,
            HandleBubbleReleased,
            CanBubblePop,
            HandleWrongBubbleTapped);

        bubble.SetContentFill(contentFillPercent);
        activeChoices.Add(bubble);
        bubbleDataLookup[bubble] = data;
    }

    private bool CanBubblePop(BubblePopBubble bubble)
    {
        return bubbleDataLookup.TryGetValue(bubble, out BubbleChoiceData data) && data.IsCorrect;
    }

    private void HandleCorrectBubblePopped(BubblePopBubble bubble)
    {
        quizSolved = true;
        quizActive = false;

        soundManager?.PlayCorrectBubble();
        soundManager?.PlayLetterFinishingSound(penDrawer != null ? penDrawer.CurrentLetterAsset : null);
        int currentItem = penDrawer != null ? penDrawer.CurrentLetterNumber : 1;
        int totalItems = letterSwitcher != null ? letterSwitcher.GetTotalCount() : 0;
        bool wasCompleted = KaKhaTracingProgress.IsLetterCompleted(currentItem);
        KaKhaTracingProgress.CompleteLetter(currentItem, scorePerCorrectBubble,
            totalItems > 0 ? totalItems : currentItem + 1);
        onCorrectBubbleSelected?.Invoke();

        Sprite correctSprite = activeCorrectSprite;
        RemoveOtherChoices(bubble);

        int nextIncomplete = totalItems > 0 ? KaKhaTracingProgress.FirstIncompleteInSet(currentItem, totalItems) : 0;
        bool isLast = currentItem == KaKhaTracingProgress.SetEnd(currentItem, totalItems);
        bool showSetResult = totalItems > 0 && setCompletionView != null &&
            (isLast || (!wasCompleted && nextIncomplete == 0));
        if (advanceToNextLetterAfterCorrect || showSetResult)
        {
            StartCoroutine(ShowCorrectAnswerRoutine(correctSprite, currentItem, showSetResult, nextIncomplete));
        }
    }

    private void HandleWrongBubbleTapped(BubblePopBubble bubble)
    {
        soundManager?.PlayWrongBubble();
        onWrongBubbleSelected?.Invoke();
    }

    private IEnumerator ShowCorrectAnswerRoutine(Sprite correctSprite, int currentItem, bool showSetResult, int nextIncomplete)
    {
        if (showBigCorrectImageInCenter && correctSprite != null)
        {
            EnsureBigImageOverlayCreated();

            Image displayImage = customBigImageDisplay != null ? customBigImageDisplay : runtimeBigImageComponent;
            GameObject overlayObj = customBigImageOverlay != null ? customBigImageOverlay : runtimeOverlayObject;

            if (displayImage != null && overlayObj != null)
            {
                displayImage.sprite = correctSprite;
                displayImage.preserveAspect = true;

                RectTransform imgRect = displayImage.GetComponent<RectTransform>();
                if (imgRect != null)
                {
                    imgRect.sizeDelta = bigImageDisplaySize;
                    imgRect.localScale = Vector3.zero;
                }

                overlayObj.transform.SetAsLastSibling();
                overlayObj.SetActive(true);

                // Play celebration FX burst if FXManager exists
                if (TracingFXManager.Instance != null)
                {
                    TracingFXManager.Instance.PlayPopFX(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                    TracingFXManager.Instance.PlayCompletionCelebration(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f));
                }

                // Instant elastic punch animation 0 -> 1.25 -> 1.0 (snappy 0.22s)
                float animElapsed = 0f;
                float animDuration = 0.22f;
                while (animElapsed < animDuration)
                {
                    animElapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(animElapsed / animDuration);
                    float scale = ElasticEaseOut(t);
                    if (imgRect != null)
                    {
                        imgRect.localScale = new Vector3(scale, scale, 1f);
                    }
                    yield return null;
                }

                if (imgRect != null)
                {
                    imgRect.localScale = Vector3.one;
                }

                // Hold big image visible in center
                yield return new WaitForSecondsRealtime(Mathf.Max(0.5f, bigImageDisplayDuration));

                // Smooth shrink scale down 1.0 -> 0.0
                animElapsed = 0f;
                float shrinkDuration = 0.3f;
                while (animElapsed < shrinkDuration)
                {
                    animElapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(animElapsed / shrinkDuration);
                    float scale = Mathf.Lerp(1.0f, 0.0f, t * t);
                    if (imgRect != null)
                    {
                        imgRect.localScale = new Vector3(scale, scale, 1f);
                    }
                    yield return null;
                }

                overlayObj.SetActive(false);
            }
        }

        if (showSetResult && targetCanvas != null)
        {
            letterSwitcher.NavigationBlocked = true;
            var set = (TracingSet)KaKhaTracingProgress.SetStart(currentItem);
            setCompletionView.Show(targetCanvas, set, nextIncomplete == 0, () => FinishSetResult(nextIncomplete));
        }
        else if (advanceToNextLetterAfterCorrect)
        {
            PerformAdvanceToNextLetter();
        }
    }

    private void FinishSetResult(int nextIncomplete)
    {
        setCompletionView.Hide();
        letterSwitcher.NavigationBlocked = false;
        if (nextIncomplete > 0)
            letterSwitcher.SetLetterByNumber(nextIncomplete);
        else
            SmoothSceneLoader.LoadScene("MainScreen");
    }

    private float ElasticEaseOut(float t)
    {
        if (t <= 0f) return 0f;
        if (t >= 1f) return 1f;
        return Mathf.Sin(t * Mathf.PI * 0.5f) * (1f + 0.25f * Mathf.Sin(t * Mathf.PI * 2.5f));
    }

    private void EnsureBigImageOverlayCreated()
    {
        if (customBigImageOverlay != null && customBigImageDisplay != null)
        {
            return;
        }

        if (runtimeOverlayObject != null && runtimeBigImageComponent != null)
        {
            return;
        }

        Canvas parentCanvasObj = targetCanvas != null ? targetCanvas : GetComponentInParent<Canvas>();
        Transform parentTransform = parentCanvasObj != null ? parentCanvasObj.transform : transform;

        runtimeOverlayObject = new GameObject("BigCorrectImageOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        runtimeOverlayObject.transform.SetParent(parentTransform, false);

        RectTransform overlayRect = runtimeOverlayObject.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.pivot = new Vector2(0.5f, 0.5f);
        overlayRect.sizeDelta = Vector2.zero;
        overlayRect.anchoredPosition = Vector2.zero;

        Image overlayImage = runtimeOverlayObject.GetComponent<Image>();
        overlayImage.color = new Color(0f, 0f, 0f, 0.55f);
        overlayImage.raycastTarget = true;

        GameObject imageContainer = new GameObject("BigCorrectImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageContainer.transform.SetParent(runtimeOverlayObject.transform, false);

        RectTransform imgRect = imageContainer.GetComponent<RectTransform>();
        imgRect.anchorMin = new Vector2(0.5f, 0.5f);
        imgRect.anchorMax = new Vector2(0.5f, 0.5f);
        imgRect.pivot = new Vector2(0.5f, 0.5f);
        imgRect.sizeDelta = bigImageDisplaySize;
        imgRect.anchoredPosition = Vector2.zero;

        runtimeBigImageComponent = imageContainer.GetComponent<Image>();
        runtimeBigImageComponent.preserveAspect = true;
        runtimeBigImageComponent.raycastTarget = false;

        runtimeOverlayObject.SetActive(false);
    }

    private void PerformAdvanceToNextLetter()
    {
        if (letterSwitcher == null)
        {
            return;
        }

        int totalLetters = letterSwitcher.GetTotalCount();
        if (totalLetters <= 0)
        {
            return;
        }

        int currentLetterNumber = penDrawer != null ? penDrawer.CurrentLetterNumber : 1;
        int nextLetterNumber = Mathf.Min(currentLetterNumber + 1, KaKhaTracingProgress.SetEnd(currentLetterNumber, totalLetters));
        if (nextLetterNumber == currentLetterNumber)
        {
            return;
        }

        letterSwitcher.SetLetterByNumber(nextLetterNumber);
    }

    private void HandleBubbleReleased(BubblePopBubble bubble)
    {
        if (bubble == null)
        {
            return;
        }

        bool hadData = bubbleDataLookup.TryGetValue(bubble, out BubbleChoiceData data);
        activeChoices.Remove(bubble);
        bubbleDataLookup.Remove(bubble);

        Destroy(bubble.gameObject);

        if (!hadData || !quizActive || quizSolved)
        {
            return;
        }

        data.SpawnPosition = GetRandomSpawnPosition(GetActiveSpawnPositions(), data.Size);
        SpawnChoiceBubble(data);
    }

    private void RemoveOtherChoices(BubblePopBubble selectedBubble)
    {
        for (int i = activeChoices.Count - 1; i >= 0; i--)
        {
            BubblePopBubble bubble = activeChoices[i];
            if (bubble == null || bubble == selectedBubble)
            {
                continue;
            }

            bubbleDataLookup.Remove(bubble);
            activeChoices.RemoveAt(i);
            Destroy(bubble.gameObject);
        }
    }

    private BubblePopBubble CreateRuntimeBubble(RectTransform parent)
    {
        GameObject bubbleObject = new GameObject("Bubble Choice", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Button), typeof(BubblePopBubble));
        bubbleObject.transform.SetParent(parent, false);

        Image shellImage = bubbleObject.GetComponent<Image>();
        shellImage.sprite = GetBubbleSprite();
        shellImage.preserveAspect = true;
        shellImage.color = Color.white;

        Button button = bubbleObject.GetComponent<Button>();
        button.transition = Selectable.Transition.None;

        GameObject contentObject = new GameObject("Bubble Image", typeof(RectTransform), typeof(Image));
        contentObject.transform.SetParent(bubbleObject.transform, false);

        RectTransform contentRect = contentObject.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0.15f, 0.15f);
        contentRect.anchorMax = new Vector2(0.85f, 0.85f);
        contentRect.pivot = new Vector2(0.5f, 0.5f);
        contentRect.sizeDelta = Vector2.zero;

        Image contentImage = contentObject.GetComponent<Image>();
        contentImage.preserveAspect = true;
        contentImage.raycastTarget = false;

        BubblePopBubble bubble = bubbleObject.GetComponent<BubblePopBubble>();
        bubble.BindReferences(shellImage, contentImage, button);
        bubble.SetContentFill(contentFillPercent);

        return bubble;
    }

    private Sprite GetBubbleSprite()
    {
        if (bubbleSprite != null)
        {
            return bubbleSprite;
        }

        if (generatedBubbleSprite == null)
        {
            generatedBubbleSprite = CreateGeneratedBubbleSprite();
        }

        return generatedBubbleSprite;
    }

    private Sprite CreateGeneratedBubbleSprite()
    {
        const int textureSize = 128;
        Texture2D texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
        texture.name = "Generated Choice Bubble Sprite";

        Vector2 center = new Vector2((textureSize - 1) * 0.5f, (textureSize - 1) * 0.5f);
        float radius = textureSize * 0.46f;
        float innerRadius = radius * 0.76f;

        for (int y = 0; y < textureSize; y++)
        {
            for (int x = 0; x < textureSize; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), center);
                float outline = Mathf.Clamp01(1f - Mathf.Abs(distance - (radius - 2f)) / 4f);
                float fill = Mathf.InverseLerp(radius, innerRadius, distance);
                float highlight = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), center + new Vector2(-22f, 24f)) / 18f);

                Color color = new Color(0.72f, 0.95f, 1f, 0.32f * fill);
                color = Color.Lerp(color, new Color(1f, 1f, 1f, 0.72f), highlight * 0.8f);
                color.a = Mathf.Max(color.a, outline * 0.75f);

                if (distance > radius)
                {
                    color = Color.clear;
                }

                texture.SetPixel(x, y, color);
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, textureSize, textureSize), new Vector2(0.5f, 0.5f), textureSize);
    }

    private void ResolveReferences()
    {
        if (targetCanvas == null)
        {
            targetCanvas = GetComponentInParent<Canvas>();
        }

        if (choiceArea == null && targetCanvas != null)
        {
            choiceArea = targetCanvas.GetComponent<RectTransform>();
        }
    }

    private void LoadPopAnimatorIfEmpty()
    {
#if UNITY_EDITOR
        if (popAnimatorController != null) return;

        popAnimatorController = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
            "Assets/Sprites/Animations/BubbleAnimCtrl.controller");
#endif
    }

    private static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int swapIndex = Random.Range(0, i + 1);
            T temp = list[i];
            list[i] = list[swapIndex];
            list[swapIndex] = temp;
        }
    }

    private void OnValidate()
    {
        bubblesToRise = Mathf.Clamp(bubblesToRise, 3, 8);
        bubbleSizeRange.x = Mathf.Max(10f, bubbleSizeRange.x);
        bubbleSizeRange.y = Mathf.Max(10f, bubbleSizeRange.y);
        if (bubbleSizeRange.y < bubbleSizeRange.x)
        {
            bubbleSizeRange.y = bubbleSizeRange.x;
        }
        horizontalSpawnPadding = Mathf.Max(0f, horizontalSpawnPadding);
        spawnBottomOffset = Mathf.Max(0f, spawnBottomOffset);
        spawnStaggerOffsetRange.x = Mathf.Max(0f, spawnStaggerOffsetRange.x);
        spawnStaggerOffsetRange.y = Mathf.Max(0f, spawnStaggerOffsetRange.y);
        if (spawnStaggerOffsetRange.y < spawnStaggerOffsetRange.x)
        {
            spawnStaggerOffsetRange.y = spawnStaggerOffsetRange.x;
        }
        minimumSpawnSpacing = Mathf.Max(0f, minimumSpawnSpacing);
        spawnPositionAttempts = Mathf.Max(1, spawnPositionAttempts);
        riseSpeedRange.x = Mathf.Max(1f, riseSpeedRange.x);
        riseSpeedRange.y = Mathf.Max(1f, riseSpeedRange.y);
        if (riseSpeedRange.y < riseSpeedRange.x)
        {
            riseSpeedRange.y = riseSpeedRange.x;
        }
        wiggleAmplitude = Mathf.Max(0f, wiggleAmplitude);
        wiggleFrequency = Mathf.Max(0f, wiggleFrequency);
        despawnPadding = Mathf.Max(0f, despawnPadding);
        contentFillPercent = Mathf.Clamp(contentFillPercent, 0.1f, 0.95f);
        showAfterLetterCompletedDelay = Mathf.Max(0f, showAfterLetterCompletedDelay);
    }
}

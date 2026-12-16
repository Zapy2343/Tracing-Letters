using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class PenDrawer : MonoBehaviour
{
    public enum DrawingMode
    {
        NormalDraw,
        RevealMask
    }

    [Header("Mode & Container Settings")]
    [Tooltip("Select whether to draw solid strokes or use strokes as a mask to reveal an underlying graphic.")]
    [SerializeField] private DrawingMode drawingMode = DrawingMode.RevealMask;

    [Tooltip("Parent transform to contain pen strokes. In RevealMask mode, strokes here write to stencil buffer.")]
    [SerializeField] private Transform maskParent;

    [Tooltip("The graphic/image to reveal (e.g., the colorful letter artwork). Auto-detected from maskParent if unassigned.")]
    [SerializeField] private Graphic revealTargetGraphic;

    [Tooltip("Stencil channel used by this drawer. Keep this different from other revealable groups if multiple masks are visible near each other.")]
    [Range(1, 255)]
    [SerializeField] private int stencilReference = 17;

    [Header("Pen Tip Reference & Offset")]
    [Tooltip("Transform representing the pencil tip. If unassigned, uses this GameObject with the tipOffset.")]
    [SerializeField] private Transform penTip;

    [Tooltip("Offset in UI pixels from the pencil object center/pivot to the pencil tip.")]
    [SerializeField] private Vector2 tipOffset = new Vector2(0f, 0f);

    [Header("Pen Customization")]
    [Tooltip("Pen stroke color (used in NormalDraw mode).")]
    [SerializeField] private Color penColor = Color.blue;

    [Tooltip("Radius / thickness of the pen stroke line in UI units.")]
    [Range(1f, 160f)]
    [SerializeField] private float penRadius = 15f;

    [Header("Drawing Settings")]
    [Tooltip("Minimum distance cursor must move to add a new point to the stroke.")]
    [SerializeField] private float minDistanceBetweenPoints = 3f;

    [Header("Letter Boundary Settings")]
    [Tooltip("If true, strokes can only start and continue over non-transparent pixels of the active reveal letter.")]
    [SerializeField] private bool restrictDrawingToLetterShape = true;

    [Tooltip("Extra tolerance in UI units when checking whether the pen tip is inside the active letter.")]
    [SerializeField] private float letterBoundaryTolerance = 6f;

    [Tooltip("If true, a valid pen touch is shifted toward the center of the active stroke before drawing.")]
    [SerializeField] private bool centerPenOnActiveStroke = true;

    [Tooltip("Search radius used to find the active stroke center near the pen touch.")]
    [Range(0.25f, 1.5f)]
    [SerializeField] private float centerSearchRadiusMultiplier = 0.8f;

    [Header("Sequence Tracing Settings")]
    [Tooltip("Designer-authored sequence data. Each letter can have ordered stroke masks.")]
    [SerializeField] private TracingSequenceAsset tracingSequence;

    [Tooltip("If true and the active letter has stroke steps, only the current step mask can be traced.")]
    [SerializeField] private bool useSequenceTracing = true;

    // Serialized under a new name so scenes that saved the old free-direction
    // setting (enforceSequentialHintPath: 0) pick up direction tracing by default.
    [Tooltip("If true, each stroke must be traced from its start to its end, in the direction the hint hand shows. Moving backwards draws nothing.")]
    [SerializeField] private bool traceInShownDirectionOnly = true;

    [Tooltip("Accept a fingertip this far from the active guide when it slips off the ink (local UI units).")]
    [Min(0f)] [SerializeField] private float fingerAllowance = 32f;

    [Tooltip("How close the pen must be to the stroke start (or to where the child stopped) before a stroke can start.")]
    [SerializeField] private float directionStartTolerance = 55f;

    [Tooltip("How far the pen can drift from the hint path while drawing.")]
    [SerializeField] private float directionPathTolerance = 70f;

    [Tooltip("How far the pen may move back against the shown direction before drawing stops.")]
    [Min(0f)] [SerializeField] private float backtrackTolerance = 20f;

    [Header("Sequence Status (Read Only)")]
    [SerializeField] private int currentLetterNumber = 1;
    [SerializeField] private int currentSequenceStepIndex = 0;

    [Tooltip("Parent Canvas containing the drawing UI. Auto-detected if empty.")]
    [SerializeField] private Canvas parentCanvas;

    [Tooltip("Parent transform to contain all drawn line objects in NormalDraw mode (optional).")]
    [SerializeField] private Transform linesParent;

    [Header("Auto-Completion Settings")]
    [Tooltip("If true, automatically reveals 100% of the graphic when fill percentage reaches the completion threshold.")]
    [SerializeField] private bool autoCompleteOnHighCoverage = true;

    [Tooltip("If true, auto-completion only triggers when the user lifts the pen/mouse (Mouse Up), preventing mid-stroke popping.")]
    [SerializeField] private bool completeOnlyOnMouseRelease = true;

    [Tooltip("Required mask coverage when a stroke has no continuous guide. Guided strokes require all checkpoints.")]
    [Range(0.5f, 1.0f)]
    [SerializeField] private float completionThreshold = 0.88f;

    [Tooltip("Multiplier for stroke hit radius during mask coverage checks.")]
    [Range(0.1f, 2.0f)]
    [SerializeField] private float hitRadiusRatio = 0.85f;

    [Tooltip("Resolution of sampling grid for calculating coverage progress.")]
    [SerializeField] private int sampleGridResolution = 48;

    [Tooltip("Event triggered when the letter mask reaches the auto-completion threshold.")]
    public UnityEvent OnMaskCompleted;

    [Tooltip("Event triggered when one sequence stroke step is completed and the drawer advances to the next step.")]
    public UnityEvent OnStrokeStepCompleted;

    [Tooltip("Event triggered when the user starts a valid tracing stroke.")]
    public UnityEvent OnTraceStarted;

    [Tooltip("Event triggered when the user stops a tracing stroke.")]
    public UnityEvent OnTraceStopped;

    [Header("Coverage Progress (Read Only)")]
    [Range(0f, 1f)]
    [SerializeField] private float currentCoverageProgress = 0f;
    [SerializeField] private bool isCompleted = false;

    [Header("Clear Settings")]
    [Tooltip("If true, double-clicking the right mouse button clears all drawn strokes.")]
    [SerializeField] private bool clearOnDoubleRightClick = true;

    [Tooltip("Maximum time gap in seconds between right clicks to count as a double-click.")]
    [SerializeField] private float doubleClickThreshold = 0.3f;

#if UNITY_EDITOR
    [Header("Editor Hint Path Recording")]
    [Tooltip("Play Mode authoring only. If enabled before tracing, the next completed stroke is saved as this stroke step's hand hint path.")]
    [SerializeField] private bool saveHandHintPathFromNextStroke = false;

    [Tooltip("Maximum number of saved waypoint points for the recorded hand hint path.")]
    [Range(2, 24)]
    [SerializeField] private int recordedHintPathMaxPoints = 10;

    [Tooltip("Small movements below this local UI distance are ignored before the path is resampled.")]
    [SerializeField] private float recordedHintPathMinPointDistance = 8f;
#endif

    private UILine currentUILine;
    private RectTransform canvasRectTransform;
    private Camera mainCamera;
    private Vector2 lastLocalPoint;
    private float lastRightClickTime = -1f;
    private Material maskWriterMaterial;
    private Material revealMaterial;
    private bool drawingLockedUntilRelease = false;
    [SerializeField] private bool drawingLockedAfterCompletion = false;
    [SerializeField] private bool drawingLockedForHint = false;
    private readonly List<Material> runtimeStrokeMaterials = new List<Material>();
    private readonly List<Image> sequenceStrokeLayers = new List<Image>();
    private readonly List<Material> sequenceRevealMaterials = new List<Material>();
    private Graphic hiddenFinalRevealTarget;
    private bool hiddenFinalRevealTargetWasEnabled;

    // Sample points data for coverage calculation
    private List<Vector2> targetSamplePoints = new List<Vector2>();
    private List<Vector2> remainingUncoveredPoints = new List<Vector2>();
    private int totalSamplePointsCount = 0;
    private LetterSequence activeLetterSequence;
    private readonly List<Vector2> activeSequentialPathLocal = new List<Vector2>();
    private readonly List<(Vector2 point, Vector2 tangent)> remainingGuideCheckpoints =
        new List<(Vector2 point, Vector2 tangent)>();
    private int nextSequentialPointIndex;
    private Vector2 lastAcceptedTouch;
    private Rect activeSpriteRect;
    private Rect activeTextureRect;
    private Color32[] activePixels;
    private int activeTextureWidth;

#if UNITY_EDITOR
    private readonly List<Vector2> lastCompletedHintPathLocal = new List<Vector2>();
    private readonly List<Vector2> activeHintPathLocalBuffer = new List<Vector2>();
    private int lastCompletedHintLetterNumber = -1;
    private int lastCompletedHintStepIndex = -1;
#endif

    public bool IsActivelyDrawing => (currentUILine != null || guidedTracing) && !drawingLockedUntilRelease && !drawingLockedAfterCompletion;
    public bool HasTracingProgress => IsActivelyDrawing || currentSequenceStepIndex > 0 || currentCoverageProgress > 0f;
    public bool IsDrawingLockedAfterCompletion => drawingLockedAfterCompletion;
    public bool IsDrawingLockedForHint => drawingLockedForHint;
    public int CurrentLetterNumber => currentLetterNumber;
    public TracingSet ActiveTracingSet => (TracingSet)KaKhaTracingProgress.SetStart(currentLetterNumber);
    public event System.Action TracingRestarted;
    public int CurrentSequenceStepIndex => currentSequenceStepIndex;
    public LetterSequence CurrentLetterSequence => GetActiveLetterSequence();
    public TracingStrokeStep CurrentSequenceStep => GetActiveSequenceStep();
    public TracingSequenceAsset TracingSequence => tracingSequence;
    public TracingLetterAsset CurrentLetterAsset => tracingSequence != null ? tracingSequence.GetLetterAsset(currentLetterNumber) : null;
    public Graphic RevealTargetGraphic => revealTargetGraphic;
    public Canvas ParentCanvas => parentCanvas;

    public bool TryGetActiveHintPathLocal(out Vector2 start, out Vector2 end)
    {
        start = Vector2.zero;
        end = Vector2.zero;

        List<Vector2> path = new List<Vector2>();
        if (!TryGetActiveHintPathLocal(path))
        {
            return false;
        }

        start = path[0];
        end = path[path.Count - 1];
        return true;
    }

    public bool TryGetActiveHintPathLocal(List<Vector2> path, int maxPathPoints = 18)
    {
        if (path == null)
        {
            return false;
        }

        path.Clear();

        if (activeSequentialPathLocal.Count >= 2)
        {
            path.AddRange(activeSequentialPathLocal);
            return true;
        }

        if (targetSamplePoints == null || targetSamplePoints.Count == 0)
        {
            return false;
        }

        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float minY = float.PositiveInfinity;
        float maxY = float.NegativeInfinity;

        for (int i = 0; i < targetSamplePoints.Count; i++)
        {
            Vector2 point = targetSamplePoints[i];
            minX = Mathf.Min(minX, point.x);
            maxX = Mathf.Max(maxX, point.x);
            minY = Mathf.Min(minY, point.y);
            maxY = Mathf.Max(maxY, point.y);
        }

        if (float.IsInfinity(minX) || float.IsInfinity(maxX) || float.IsInfinity(minY) || float.IsInfinity(maxY))
        {
            return false;
        }

        float width = maxX - minX;
        float height = maxY - minY;
        if (width <= 0.01f && height <= 0.01f)
        {
            return false;
        }

        bool vertical = height >= width;
        int segmentCount = Mathf.Clamp(maxPathPoints, 2, 48);

        for (int segment = 0; segment < segmentCount; segment++)
        {
            float t0 = (float)segment / segmentCount;
            float t1 = (float)(segment + 1) / segmentCount;
            float binMin = vertical ? Mathf.Lerp(maxY, minY, t1) : Mathf.Lerp(minX, maxX, t0);
            float binMax = vertical ? Mathf.Lerp(maxY, minY, t0) : Mathf.Lerp(minX, maxX, t1);
            Vector2 average = Vector2.zero;
            int count = 0;

            for (int i = 0; i < targetSamplePoints.Count; i++)
            {
                Vector2 point = targetSamplePoints[i];
                float value = vertical ? point.y : point.x;
                if (value < binMin || value > binMax)
                {
                    continue;
                }

                average += point;
                count++;
            }

            if (count > 0)
            {
                path.Add(average / count);
            }
        }

        if (path.Count >= 2)
        {
            return true;
        }

        if (height >= width)
        {
            float centerX = (minX + maxX) * 0.5f;
            path.Add(new Vector2(centerX, maxY));
            path.Add(new Vector2(centerX, minY));
        }
        else
        {
            float centerY = (minY + maxY) * 0.5f;
            path.Add(new Vector2(minX, centerY));
            path.Add(new Vector2(maxX, centerY));
        }

        return true;
    }

    /// <summary>
    /// The part of the active stroke still to trace, in the required direction.
    /// After a child lifts mid-stroke, the hint resumes from where they stopped.
    /// </summary>
    public bool TryGetRemainingHintPathLocal(List<Vector2> path)
    {
        if (!TryGetActiveHintPathLocal(path))
        {
            return false;
        }

        if (!IsDirectionGuided || path.Count != activeSequentialPathLocal.Count)
        {
            return true;
        }

        int resumeIndex = Mathf.Clamp(nextSequentialPointIndex - 1, 0, path.Count - 2);
        if (guidedRevealMaterial != null && guidedVisualProgress >= 0f)
        {
            float progress = guidedVisualProgress * (path.Count - 1);
            resumeIndex = Mathf.Min(Mathf.FloorToInt(progress), path.Count - 2);
            path[resumeIndex] = Vector2.Lerp(path[resumeIndex], path[resumeIndex + 1], progress - resumeIndex);
        }
        path.RemoveRange(0, resumeIndex);
        return path.Count >= 2;
    }

    private bool tapStep;
    private bool IsDirectionGuided => traceInShownDirectionOnly && activeSequentialPathLocal.Count >= 2;

    private void Start()
    {
        mainCamera = Camera.main;

        if (parentCanvas == null)
        {
            parentCanvas = GetComponentInParent<Canvas>();
        }

        if (parentCanvas != null)
        {
            canvasRectTransform = parentCanvas.GetComponent<RectTransform>();
        }

        SetupStencilMaterials();
        SetupSequenceStrokeLayers();
        RebuildSamplePoints();
    }

    /// <summary>
    /// Sets a new graphic as the reveal target and rebuilds stencil materials & sample points.
    /// </summary>
    public void SetRevealTargetGraphic(Graphic graphic)
    {
        ReleaseSequenceStrokeLayers();
        revealTargetGraphic = graphic;
        SetupStencilMaterials();
        SetupSequenceStrokeLayers();
        ClearAllLines();
    }

    public void SetRevealTargetGraphic(Graphic graphic, int letterNumber)
    {
        ReleaseSequenceStrokeLayers();
        currentLetterNumber = Mathf.Max(1, letterNumber);
        currentSequenceStepIndex = 0;
        activeLetterSequence = GetActiveLetterSequence();

        revealTargetGraphic = graphic;
        SetupStencilMaterials();
        SetupSequenceStrokeLayers();
        ClearAllLines();
    }

    public void SetCurrentLetterNumber(int letterNumber)
    {
        ReleaseSequenceStrokeLayers();
        currentLetterNumber = Mathf.Max(1, letterNumber);
        currentSequenceStepIndex = 0;
        activeLetterSequence = GetActiveLetterSequence();
        SetupSequenceStrokeLayers();
        ClearAllLines();
    }

    public void SetHintGateLocked(bool locked)
    {
        drawingLockedForHint = locked;

        if (drawingLockedForHint && currentUILine != null)
        {
            FinishStroke();
        }
        if (drawingLockedForHint && guidedTracing)
        {
            PauseGuidedTrace();
        }
    }

    [Header("Custom Stencil Shaders & Materials (Prevents Stripping in PC Build)")]
    [Tooltip("UI/StencilMaskWriter shader reference. Prevents shader stripping in PC builds.")]
    [SerializeField] private Shader maskWriterShader;

    [Tooltip("UI/StencilReveal shader reference. Prevents shader stripping in PC builds.")]
    [SerializeField] private Shader revealShader;

    [Tooltip("Pre-created Material using UI/StencilMaskWriter (Optional).")]
    [SerializeField] private Material customMaskWriterMaterial;

    [Tooltip("Pre-created Material using UI/StencilReveal (Optional).")]
    [SerializeField] private Material customRevealMaterial;

    public void SetupStencilMaterials()
    {
        if (drawingMode == DrawingMode.RevealMask)
        {
            if (customMaskWriterMaterial != null)
            {
                maskWriterMaterial = new Material(customMaskWriterMaterial);
            }
            else
            {
                Shader targetMaskShader = maskWriterShader != null ? maskWriterShader : Shader.Find("UI/StencilMaskWriter");
                if (targetMaskShader != null)
                {
                    maskWriterMaterial = new Material(targetMaskShader);
                }
                else
                {
                    Debug.LogWarning("[PenDrawer] UI/StencilMaskWriter shader not found! Please assign it in the PenDrawer Inspector component.");
                }
            }

            if (customRevealMaterial != null)
            {
                revealMaterial = new Material(customRevealMaterial);
            }
            else
            {
                Shader targetRevealShader = revealShader != null ? revealShader : Shader.Find("UI/StencilReveal");
                if (targetRevealShader != null)
                {
                    revealMaterial = new Material(targetRevealShader);
                }
                else
                {
                    Debug.LogWarning("[PenDrawer] UI/StencilReveal shader not found! Please assign it in the PenDrawer Inspector component.");
                }
            }

            ApplyStencilReference(maskWriterMaterial);
            ApplyStencilReference(revealMaterial);

            if (revealTargetGraphic == null && maskParent != null)
            {
                revealTargetGraphic = maskParent.GetComponentInChildren<Graphic>();
            }

            if (revealTargetGraphic != null && revealMaterial != null)
            {
                revealTargetGraphic.material = revealMaterial;
            }

            if (maskParent != null)
            {
                // Disable Unity's built-in Mask component if present, as it interferes with custom stencil shaders
                UnityEngine.UI.Mask unityMask = maskParent.GetComponent<UnityEngine.UI.Mask>();
                if (unityMask != null && unityMask.enabled)
                {
                    unityMask.enabled = false;
                    Debug.Log("[PenDrawer] Disabled built-in Mask component on " + maskParent.name + " so stencil shaders work correctly.");
                }
            }
        }
    }

    /// <summary>
    /// Re-samples the active letter graphic to generate coverage points for auto-completion detection.
    /// </summary>
    public void RebuildSamplePoints()
    {
        ClearGuidedReveal();
        isCompleted = false;
        currentCoverageProgress = 0f;
        targetSamplePoints.Clear();
        remainingUncoveredPoints.Clear();
        remainingGuideCheckpoints.Clear();
        totalSamplePointsCount = 0;

        // Reset stencil comparison to Equal (3)
        if (revealMaterial != null)
        {
            revealMaterial.SetFloat("_StencilComp", 3f);
        }

        activePixels = null;
        activeSequentialPathLocal.Clear();
        tapStep = false;
        nextSequentialPointIndex = 0;
        guidedFillLine = null;
        guidedTracing = false;
        if (drawingMode != DrawingMode.RevealMask) return;

        if (revealTargetGraphic == null && maskParent != null)
        {
            revealTargetGraphic = maskParent.GetComponentInChildren<Graphic>();
        }

        // Fallback auto-detection if revealTargetGraphic is unassigned
        if (revealTargetGraphic == null)
        {
#if UNITY_2023_1_OR_NEWER
            var images = FindObjectsByType<Image>(FindObjectsSortMode.None);
#else
            var images = FindObjectsOfType<Image>();
#endif
            foreach (var img in images)
            {
                if (img.gameObject.name.ToLower().Contains("design"))
                {
                    revealTargetGraphic = img;
                    break;
                }
            }
            if (revealTargetGraphic == null && images.Length > 0)
            {
                revealTargetGraphic = images[0];
            }
        }

        if (revealTargetGraphic == null) return;

        // Make sure material is attached to reveal target
        if (revealMaterial != null && revealTargetGraphic.material != revealMaterial)
        {
            revealTargetGraphic.material = revealMaterial;
        }

        Image image = revealTargetGraphic as Image;
        Sprite sprite = GetActiveCoverageSprite(image);
        if (sprite == null)
        {
            Debug.LogWarning($"[PenDrawer] '{revealTargetGraphic.name}' has no Sprite assigned! Coverage progress cannot be computed.");
            return;
        }

        targetSamplePoints = GenerateSamplePoints(sprite, revealTargetGraphic.rectTransform, sampleGridResolution);
        remainingUncoveredPoints = new List<Vector2>(targetSamplePoints);
        totalSamplePointsCount = targetSamplePoints.Count;

        var step = GetActiveSequenceStep();
        if (traceInShownDirectionOnly && step != null && step.TapToComplete && targetSamplePoints.Count > 0)
        {
            // Keep the hint stationary on the actual dot, even when the sprite scales.
            Vector2 center = Vector2.zero;
            foreach (var sample in targetSamplePoints) center += sample;
            center /= targetSamplePoints.Count;
            activeSequentialPathLocal.Add(center);
            activeSequentialPathLocal.Add(center);
            tapStep = true;
            return;
        }
        CacheOrderedGuide(step);
        if (IsDirectionGuided && !PrepareGuidedReveal(sprite))
            guidedFillThickness = EstimateGuideFillThickness();
        if (!traceInShownDirectionOnly && activeSequentialPathLocal.Count >= 2)
            UseGuideCoverageTargets();
        Debug.Log($"[PenDrawer] Rebuilt {totalSamplePointsCount} coverage sample points for '{GetActiveTracingName()}'.");
    }

    private Sprite GetActiveCoverageSprite(Image revealImage)
    {
        TracingStrokeStep activeStep = GetActiveSequenceStep();
        if (activeStep != null && activeStep.AllowedAreaMask != null)
        {
            return activeStep.AllowedAreaMask;
        }

        return revealImage != null ? revealImage.sprite : null;
    }

    private LetterSequence GetActiveLetterSequence()
    {
        if (!useSequenceTracing || tracingSequence == null)
        {
            return null;
        }

        LetterSequence sequence = tracingSequence.GetLetter(currentLetterNumber);
        return sequence != null && sequence.HasSteps ? sequence : null;
    }

    private TracingStrokeStep GetActiveSequenceStep()
    {
        activeLetterSequence = GetActiveLetterSequence();
        if (activeLetterSequence == null)
        {
            return null;
        }

        return activeLetterSequence.GetStep(currentSequenceStepIndex);
    }

    private bool HasNextSequenceStep()
    {
        return activeLetterSequence != null && currentSequenceStepIndex + 1 < activeLetterSequence.StrokeSteps.Count;
    }

    private float GetActiveCompletionThreshold()
    {
        TracingStrokeStep activeStep = GetActiveSequenceStep();
        if (activeStep != null && activeStep.CompletionThresholdOverride > 0f)
        {
            return activeStep.CompletionThresholdOverride;
        }

        return completionThreshold;
    }

    private string GetActiveTracingName()
    {
        TracingStrokeStep activeStep = GetActiveSequenceStep();
        if (activeStep != null)
        {
            return $"Letter {currentLetterNumber}, Step {currentSequenceStepIndex + 1}: {activeStep.StepName}";
        }

        return revealTargetGraphic != null ? revealTargetGraphic.name : "active letter";
    }

    /// <summary>
    /// Generates grid sample points from the non-transparent parts of a sprite texture.
    /// </summary>
    private List<Vector2> GenerateSamplePoints(Sprite sprite, RectTransform rectTransform, int gridRes)
    {
        List<Vector2> points = new List<Vector2>();
        if (sprite == null || rectTransform == null || sprite.texture == null) return points;

        Texture2D mainTex = sprite.texture;
        Texture2D readableTex = null;
        bool createdTemp = false;

        try
        {
            if (mainTex.isReadable)
            {
                readableTex = mainTex;
            }
        }
        catch
        {
            readableTex = null;
        }

        if (readableTex == null)
        {
            RenderTexture prev = RenderTexture.active;
            RenderTexture rt = RenderTexture.GetTemporary(mainTex.width, mainTex.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(mainTex, rt);

            RenderTexture.active = rt;

            readableTex = new Texture2D(mainTex.width, mainTex.height, TextureFormat.RGBA32, false);
            readableTex.ReadPixels(new Rect(0, 0, mainTex.width, mainTex.height), 0, 0);
            readableTex.Apply();

            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            createdTemp = true;
        }

        Rect spriteRect = sprite.rect;
        int startX = (int)spriteRect.x;
        int startY = (int)spriteRect.y;
        int width = (int)spriteRect.width;
        int height = (int)spriteRect.height;

        int stepX = Mathf.Max(1, width / gridRes);
        int stepY = Mathf.Max(1, height / gridRes);

        activeSpriteRect = rectTransform.rect;
        Image image = revealTargetGraphic as Image;
        if (GetActiveSequenceStep()?.AllowedAreaMask != null || (image != null && image.preserveAspect))
        {
            float scale = Mathf.Min(activeSpriteRect.width / width, activeSpriteRect.height / height);
            Vector2 size = new Vector2(width, height) * scale;
            activeSpriteRect = new Rect(activeSpriteRect.min + Vector2.Scale(activeSpriteRect.size - size, rectTransform.pivot), size);
        }
        activeTextureRect = spriteRect;
        activePixels = readableTex.GetPixels32();
        activeTextureWidth = readableTex.width;
        Color32[] pixels = activePixels;
        int texWidth = activeTextureWidth;

        for (int y = 0; y < height; y += stepY)
        {
            for (int x = 0; x < width; x += stepX)
            {
                int px = startX + x;
                int py = startY + y;
                int index = py * texWidth + px;

                if (index >= 0 && index < pixels.Length)
                {
                    if (pixels[index].a > 20) // Only count non-transparent letter pixels
                    {
                        Vector2 localPos = activeSpriteRect.min + new Vector2(
                            (x + 0.5f) * activeSpriteRect.width / width,
                            (y + 0.5f) * activeSpriteRect.height / height);
                        points.Add(localPos);
                    }
                }
            }
        }

        if (createdTemp && readableTex != null)
        {
            Destroy(readableTex);
        }

        return points;
    }

    private void Update()
    {
#if UNITY_EDITOR
        HandleHintPathRecordingShortcut();
#endif

        if (drawingLockedAfterCompletion)
        {
            if (currentUILine != null)
            {
                FinishStroke();
            }
            if (guidedTracing)
            {
                PauseGuidedTrace();
            }
            return;
        }

        // Handle double right-click to clear canvas
        if (clearOnDoubleRightClick && IsRightMouseJustPressed())
        {
            if (Time.time - lastRightClickTime <= doubleClickThreshold)
            {
                ClearAllLines();
                lastRightClickTime = -1f;
                return;
            }
            lastRightClickTime = Time.time;
        }

        if (parentCanvas == null || canvasRectTransform == null) return;

        Vector2 tipScreenPos = GetPenTipScreenPosition();

        ProcessTraceInput(tipScreenPos, IsMouseJustPressed(), IsMouseHeldDown(), IsMouseJustReleased());
    }

    private void ProcessTraceInput(Vector2 tipScreenPos, bool pressed, bool held, bool released)
    {
        TracingFXManager effects = TracingFXManager.Instance;
        if (effects != null && effects.IsTransitioning) return;

        if (IsDirectionGuided && drawingMode == DrawingMode.RevealMask && revealTargetGraphic != null)
        {
            ProcessGuidedInput(tipScreenPos, pressed, held, released);
            return;
        }

        // A focus change or canceled touch can drop the release edge.
        if (!pressed && !held && !released)
        {
            if (currentUILine != null) FinishStroke();
            drawingLockedUntilRelease = false;
            return;
        }
        if (pressed) drawingLockedUntilRelease = false;
        if (drawingLockedUntilRelease && held && !drawingLockedAfterCompletion &&
            drawingMode == DrawingMode.RevealMask &&
            TryGetRevealLocalPoint(tipScreenPos, out Vector2 point) &&
            (point - lastAcceptedTouch).sqrMagnitude >= StrokeContinuationDistance * StrokeContinuationDistance)
        {
            // A moving finger can continue into the next stroke. A held
            // finger at the same spot must not get credit for the next stroke.
            // In direction tracing the next stroke still has to begin at its own start point.
            drawingLockedUntilRelease = false;
        }
        if (!drawingLockedUntilRelease && currentUILine != null && (held || released))
        {
            if (CanTraceTo(tipScreenPos, false))
                UpdateCurrentStroke(GetCenteredDrawingScreenPosition(tipScreenPos));
            else
            {
                FinishStroke(allowCompletion: released);
            }
        }
        else if ((pressed || held) && !drawingLockedUntilRelease && currentUILine == null)
        {
            if (CanTraceTo(tipScreenPos, true))
                StartNewStroke(GetCenteredDrawingScreenPosition(tipScreenPos));
        }

        if (released)
        {
            FinishStroke();
            drawingLockedUntilRelease = false;
        }
    }

    private void ApplyStencilReference(Material material)
    {
        ApplyStencilReference(material, Mathf.Clamp(stencilReference, 1, 255));
    }

    private static void ApplyStencilReference(Material material, int reference)
    {
        if (material != null && material.HasProperty("_StencilRef"))
        {
            material.SetFloat("_StencilRef", reference);
        }
    }

    private int GetSequenceStencilReference(int stepIndex)
    {
        int baseReference = Mathf.Clamp(stencilReference, 1, 255);
        return ((baseReference - 1 + Mathf.Max(0, stepIndex)) % 255) + 1;
    }

    private int GetActiveStencilReference()
    {
        return GetActiveSequenceStep() != null
            ? GetSequenceStencilReference(currentSequenceStepIndex)
            : Mathf.Clamp(stencilReference, 1, 255);
    }

    private void SetupSequenceStrokeLayers()
    {
        if (sequenceStrokeLayers.Count > 0 || hiddenFinalRevealTarget != null)
        {
            ReleaseSequenceStrokeLayers();
        }

        activeLetterSequence = GetActiveLetterSequence();
        if (drawingMode != DrawingMode.RevealMask || activeLetterSequence == null ||
            revealTargetGraphic == null || revealMaterial == null || revealTargetGraphic.transform.parent == null)
        {
            return;
        }

        hiddenFinalRevealTarget = revealTargetGraphic;
        hiddenFinalRevealTargetWasEnabled = revealTargetGraphic.enabled;
        revealTargetGraphic.enabled = false;

        Transform layerParent = revealTargetGraphic.transform;

        for (int i = 0; i < activeLetterSequence.StrokeSteps.Count; i++)
        {
            TracingStrokeStep step = activeLetterSequence.GetStep(i);
            if (step == null || step.AllowedAreaMask == null)
            {
                sequenceStrokeLayers.Add(null);
                sequenceRevealMaterials.Add(null);
                continue;
            }

            GameObject layerObject = new GameObject(
                $"SequenceStrokeLayer_{i + 1}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image)
            );
            layerObject.transform.SetParent(layerParent, false);

            RectTransform layerRect = layerObject.GetComponent<RectTransform>();
            layerRect.anchorMin = Vector2.zero;
            layerRect.anchorMax = Vector2.one;
            layerRect.pivot = new Vector2(0.5f, 0.5f);
            layerRect.anchoredPosition = Vector2.zero;
            layerRect.sizeDelta = Vector2.zero;
            layerRect.localRotation = Quaternion.identity;
            layerRect.localScale = Vector3.one;

            Material layerMaterial = new Material(revealMaterial);
            ApplyStencilReference(layerMaterial, GetSequenceStencilReference(i));
            if (layerMaterial.HasProperty("_StencilComp"))
            {
                layerMaterial.SetFloat("_StencilComp", 3f);
            }

            Image layerImage = layerObject.GetComponent<Image>();
            layerImage.sprite = step.AllowedAreaMask;
            layerImage.type = Image.Type.Simple;
            layerImage.preserveAspect = true;
            layerImage.useSpriteMesh = false;
            layerImage.color = Color.white;
            layerImage.raycastTarget = false;
            layerImage.maskable = false;
            layerImage.material = layerMaterial;

            layerObject.transform.SetSiblingIndex(i);
            sequenceStrokeLayers.Add(layerImage);
            sequenceRevealMaterials.Add(layerMaterial);
        }
    }

    private void ReleaseSequenceStrokeLayers()
    {
        ClearGuidedReveal();
        for (int i = 0; i < sequenceStrokeLayers.Count; i++)
        {
            if (sequenceStrokeLayers[i] != null)
            {
                Destroy(sequenceStrokeLayers[i].gameObject);
            }
        }
        sequenceStrokeLayers.Clear();

        for (int i = 0; i < sequenceRevealMaterials.Count; i++)
        {
            if (sequenceRevealMaterials[i] != null)
            {
                Destroy(sequenceRevealMaterials[i]);
            }
        }
        sequenceRevealMaterials.Clear();

        if (hiddenFinalRevealTarget != null)
        {
            hiddenFinalRevealTarget.enabled = hiddenFinalRevealTargetWasEnabled;
        }
        hiddenFinalRevealTarget = null;
    }

    private void ResetSequenceStrokeLayers()
    {
        for (int i = 0; i < sequenceRevealMaterials.Count; i++)
        {
            Material material = sequenceRevealMaterials[i];
            if (material != null && material.HasProperty("_StencilComp"))
            {
                material.SetFloat("_StencilComp", 3f);
            }
        }

        if (hiddenFinalRevealTarget != null)
        {
            hiddenFinalRevealTarget.enabled = false;
        }
    }

    private Material CreateStrokeMaskMaterial()
    {
        if (maskWriterMaterial == null)
        {
            return null;
        }

        Material strokeMaterial = new Material(maskWriterMaterial);
        ApplyStencilReference(strokeMaterial, GetActiveStencilReference());

        runtimeStrokeMaterials.Add(strokeMaterial);
        return strokeMaterial;
    }

    private int GetStencilWriterSiblingIndex(Transform targetParent)
    {
        int firstRevealIndex = int.MaxValue;
        for (int i = 0; i < sequenceStrokeLayers.Count; i++)
        {
            Image layer = sequenceStrokeLayers[i];
            if (layer != null && layer.transform.parent == targetParent)
            {
                firstRevealIndex = Mathf.Min(firstRevealIndex, layer.transform.GetSiblingIndex());
            }
        }

        if (firstRevealIndex != int.MaxValue)
        {
            return firstRevealIndex;
        }

        if (revealTargetGraphic != null && revealTargetGraphic.transform.parent == targetParent)
        {
            return revealTargetGraphic.transform.GetSiblingIndex();
        }

        return 0;
    }

    private bool CanTraceTo(Vector2 screenPosition, bool starting)
    {
        if (drawingMode != DrawingMode.RevealMask || revealTargetGraphic == null) return true;
        if (!TryGetRevealLocalPoint(screenPosition, out Vector2 point)) return false;
        return AcceptTracePoint(point, starting);
    }

    private bool AcceptTracePoint(Vector2 point, bool starting)
    {
        int next = nextSequentialPointIndex;
        bool guided = IsDirectionGuided;
        if (starting && guided)
        {
            if (next == 0)
            {
                // A stroke can only begin at the start of the shown direction.
                if (Vector2.Distance(point, activeSequentialPathLocal[0]) > directionStartTolerance)
                    return false;
            }
            else
            {
                // After a lift, continue from anywhere on the part already traced,
                // usually where the child stopped. Touching the untraced part or
                // the far end of the stroke must not count.
                int resumeIndex = -1;
                float resumeDistance = directionStartTolerance;
                int traced = Mathf.Min(next, activeSequentialPathLocal.Count);
                for (int k = 0; k < traced; k++)
                {
                    float distance = Vector2.Distance(point, activeSequentialPathLocal[k]);
                    if (distance > resumeDistance) continue;
                    resumeDistance = distance; // Later waypoints win ties.
                    resumeIndex = k;
                }
                if (resumeIndex < 0) return false;
                next = resumeIndex + 1;
            }
        }

        // Validate the whole movement before drawing a line between input frames.
        Vector2 from = starting ? point : lastAcceptedTouch;
        int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, point) / GuideSpacing));
        for (int i = 1; i <= samples; i++)
        {
            Vector2 sample = Vector2.Lerp(from, point, (float)i / samples);
            if (guided)
            {
                if (!FollowGuide(sample, activeSequentialPathLocal, directionPathTolerance, backtrackTolerance, ref next))
                    return false;
                // Off the ink is fine only right beside the route, e.g. across a gap in a dotted stroke.
                if (restrictDrawingToLetterShape && !IsOnActiveMask(sample) && !IsNearGuideProgress(sample, next))
                    return false;
            }
            else if (restrictDrawingToLetterShape && !IsOnActiveMask(sample) && !IsNearActiveGuide(sample))
            {
                return false;
            }
        }

        nextSequentialPointIndex = next;
        lastAcceptedTouch = point;
        return true;
    }

    private bool TryGetRevealLocalPoint(Vector2 screenPosition, out Vector2 localPoint)
    {
        localPoint = Vector2.zero;

        if (revealTargetGraphic == null)
        {
            return false;
        }

        RectTransform targetRect = revealTargetGraphic.rectTransform;
        Camera uiCamera = (parentCanvas != null && parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : parentCanvas?.worldCamera;
        if (uiCamera == null && parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            uiCamera = mainCamera;
        }

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(targetRect, screenPosition, uiCamera, out localPoint);
    }

    private const float GuideSpacing = 8f;
    private const float StrokeContinuationDistance = 4f;

    // ---------------------------------------------------------------------
    // Direction tracing. The finger only steers progress along the active
    // section's hint path. Ink is drawn along the path itself, as wide as the
    // section, so exactly the traced part fills: never a thin partial line and
    // never another section. Progress is kept per section, so a finger that
    // slips away can come back to where it stopped and carry on, even without
    // lifting.
    // ---------------------------------------------------------------------

    private UILine guidedFillLine;
    private Texture2D guidedRevealMap;
    private Material guidedRevealMaterial;
    private float guidedVisualProgress;
    private static readonly int GuideProgressProperty = Shader.PropertyToID("_GuideProgress");
    private static readonly int GuideMapProperty = Shader.PropertyToID("_GuideRevealMap");
    private static readonly int GuideUvProperty = Shader.PropertyToID("_GuideSpriteUV");
    private bool guidedTracing;
    private float guidedFillThickness;

    private void ProcessGuidedInput(Vector2 tipScreenPos, bool pressed, bool held, bool released)
    {
        if (tapStep)
        {
            // A previous stroke may still be held. Only a fresh press can place the dot.
            if (pressed && !drawingLockedForHint && !guidedTracing &&
                TryGetRevealLocalPoint(tipScreenPos, out Vector2 tap) &&
                (IsOnActiveMask(tap) || Vector2.Distance(tap, activeSequentialPathLocal[0]) <= directionStartTolerance))
            {
                drawingLockedUntilRelease = false;
                lastAcceptedTouch = tap;
                guidedTracing = true;
                nextSequentialPointIndex = activeSequentialPathLocal.Count;
                currentCoverageProgress = 1f;
                OnTraceStarted?.Invoke();
                TryCompleteGuidedSection(released);
            }
            else if (released && guidedTracing)
            {
                TryCompleteGuidedSection(true);
            }
            return;
        }

        bool down = pressed || held;
        if (pressed) drawingLockedUntilRelease = false;

        // After a section completes mid-drag, a moving finger may go straight on
        // to the next section, which still has to begin at its own start point.
        if (drawingLockedUntilRelease && down && !released &&
            TryGetRevealLocalPoint(tipScreenPos, out Vector2 moved) &&
            (moved - lastAcceptedTouch).sqrMagnitude >= StrokeContinuationDistance * StrokeContinuationDistance)
        {
            drawingLockedUntilRelease = false;
        }

        if (!down || released || drawingLockedUntilRelease || drawingLockedForHint)
        {
            int releasedStep = currentSequenceStepIndex;
            if (released && guidedTracing && !drawingLockedForHint && !drawingLockedUntilRelease &&
                TryGetRevealLocalPoint(tipScreenPos, out Vector2 releasedPoint))
                AdvanceGuide(lastAcceptedTouch, releasedPoint);
            if (guidedTracing) PauseGuidedTrace();
            if (released && currentSequenceStepIndex == releasedStep)
                TryCompleteGuidedSection(isFinalRelease: true);
            if (!down || released) drawingLockedUntilRelease = false;
            return;
        }

        if (!TryGetRevealLocalPoint(tipScreenPos, out Vector2 point))
        {
            if (guidedTracing) PauseGuidedTrace();
            return;
        }

        if (!guidedTracing)
        {
            if (!CanEngageGuide(point)) return;
            guidedTracing = true;
            lastAcceptedTouch = point;
            if (guidedRevealMaterial == null) EnsureGuidedFillLine();
            OnTraceStarted?.Invoke();
        }

        if (!AdvanceGuide(lastAcceptedTouch, point))
        {
            // Off the route or moving backwards: stop filling but keep progress.
            PauseGuidedTrace();
        }
    }

    private bool CanEngageGuide(Vector2 point)
    {
        int next = nextSequentialPointIndex;
        if (next >= activeSequentialPathLocal.Count) return false;
        Vector2 resumePoint = activeSequentialPathLocal[Mathf.Max(0, next - 1)];
        if (Vector2.Distance(point, resumePoint) > directionStartTolerance) return false;
        Vector2 forward = activeSequentialPathLocal[Mathf.Max(1, next)] - resumePoint;
        if (Vector2.Dot(point - resumePoint, forward.normalized) > GuideSpacing * 1.5f &&
            !(next > 0 && IsAtGuideEnd(point, activeSequentialPathLocal, directionPathTolerance) &&
              IsOnFinalApproach(activeSequentialPathLocal, next)))
            return false;
        int probe = next;
        return FollowGuide(point, activeSequentialPathLocal, directionPathTolerance, backtrackTolerance, ref probe);
    }

    private bool AdvanceGuide(Vector2 from, Vector2 to)
    {
        int before = nextSequentialPointIndex;
        bool accepted = true;
        int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / GuideSpacing));
        for (int i = 1; i <= samples; i++)
        {
            Vector2 sample = Vector2.Lerp(from, to, (float)i / samples);
            int probe = nextSequentialPointIndex;
            if (!FollowGuide(sample, activeSequentialPathLocal, directionPathTolerance, backtrackTolerance, ref probe))
            {
                accepted = false;
                break;
            }
            nextSequentialPointIndex = probe;
            lastAcceptedTouch = sample;
        }

        if (guidedRevealMaterial != null && nextSequentialPointIndex > 0)
            UpdateGuidedRevealProgress(lastAcceptedTouch);

        if (nextSequentialPointIndex != before)
        {
            if (guidedRevealMaterial == null) UpdateGuidedFill();
            currentCoverageProgress = (float)nextSequentialPointIndex / activeSequentialPathLocal.Count;
            TryCompleteGuidedSection(isFinalRelease: false);
        }
        return accepted;
    }

    private void TryCompleteGuidedSection(bool isFinalRelease)
    {
        if (!autoCompleteOnHighCoverage || isCompleted || !IsDirectionGuided) return;
        if (nextSequentialPointIndex < activeSequentialPathLocal.Count) return;
        if (completeOnlyOnMouseRelease && !isFinalRelease) return;
        AutoCompleteMask();
    }

    private void PauseGuidedTrace()
    {
        if (!guidedTracing) return;
        guidedTracing = false;
        OnTraceStopped?.Invoke();
    }

    private void EnsureGuidedFillLine()
    {
        if (guidedFillLine != null) return;

        Transform targetParent = maskParent != null ? maskParent
            : linesParent != null ? linesParent
            : parentCanvas != null ? parentCanvas.transform : null;
        if (targetParent == null) return;

        GameObject lineObj = new GameObject("PenStroke_Section", typeof(RectTransform));
        lineObj.transform.SetParent(targetParent, false);
        // Stencil writers must render before every sequence reveal layer.
        lineObj.transform.SetSiblingIndex(GetStencilWriterSiblingIndex(targetParent));

        RectTransform lineRect = lineObj.GetComponent<RectTransform>();
        lineRect.anchorMin = Vector2.zero;
        lineRect.anchorMax = Vector2.one;
        lineRect.sizeDelta = Vector2.zero;
        lineRect.anchoredPosition = Vector2.zero;

        guidedFillLine = lineObj.AddComponent<UILine>();
        guidedFillLine.raycastTarget = false;
        guidedFillLine.flatLeadingEnd = true;
        if (maskWriterMaterial != null)
            guidedFillLine.material = CreateStrokeMaskMaterial();

        float scale = 1f;
        float lineScale = lineRect.lossyScale.x;
        if (Mathf.Abs(lineScale) > Mathf.Epsilon)
            scale = revealTargetGraphic.rectTransform.lossyScale.x / lineScale;
        guidedFillLine.thickness = guidedFillThickness * Mathf.Abs(scale);
    }

    private void UpdateGuidedFill()
    {
        EnsureGuidedFillLine();
        if (guidedFillLine == null) return;

        RectTransform target = revealTargetGraphic.rectTransform;
        RectTransform lineRect = guidedFillLine.rectTransform;
        int count = Mathf.Min(nextSequentialPointIndex, activeSequentialPathLocal.Count);
        guidedFillLine.points.Clear();
        for (int i = 0; i < count; i++)
            guidedFillLine.points.Add(lineRect.InverseTransformPoint(target.TransformPoint(activeSequentialPathLocal[i])));
        guidedFillLine.SetVerticesDirty();
    }

    private bool PrepareGuidedReveal(Sprite sprite)
    {
        Material material = currentSequenceStepIndex < sequenceRevealMaterials.Count
            ? sequenceRevealMaterials[currentSequenceStepIndex] : revealMaterial;
        if (material == null || !material.HasProperty(GuideProgressProperty) ||
            activeSpriteRect.width <= 0f || activeSpriteRect.height <= 0f)
            return false;

        guidedRevealMap = GuidedStrokeRevealMap.Build(activeSpriteRect, activeSequentialPathLocal,
            activePixels, activeTextureRect, activeTextureWidth);
        guidedRevealMaterial = material;
        guidedVisualProgress = -1f;
        material.SetTexture(GuideMapProperty, guidedRevealMap);
        material.SetVector(GuideUvProperty, GetUntrimmedGuideUv(sprite));
        material.SetFloat(GuideProgressProperty, guidedVisualProgress);
        material.SetFloat("_StencilComp", 8f);
        return true;
    }

    private static Vector4 GetUntrimmedGuideUv(Sprite sprite)
    {
        Vector4 uv = UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
        Vector4 padding = UnityEngine.Sprites.DataUtility.GetPadding(sprite);
        Rect rect = sprite.rect;
        // The map spans the full sprite rect. UI vertices use UVs cropped to
        // the visible artwork, so put back the transparent margins here.
        float perPixelU = (uv.z - uv.x) / Mathf.Max(1f, rect.width - padding.x - padding.z);
        float perPixelV = (uv.w - uv.y) / Mathf.Max(1f, rect.height - padding.y - padding.w);
        return new Vector4(uv.x - padding.x * perPixelU, uv.y - padding.y * perPixelV,
            uv.z + padding.z * perPixelU, uv.w + padding.w * perPixelV);
    }

    private void UpdateGuidedRevealProgress(Vector2 point)
    {
        int last = activeSequentialPathLocal.Count - 1;
        int reached = Mathf.Min(nextSequentialPointIndex - 1, last);
        int segment = Mathf.Min(reached, last - 1);
        Vector2 start = activeSequentialPathLocal[segment];
        Vector2 direction = activeSequentialPathLocal[segment + 1] - start;
        // Use the previous segment if the finger has not quite reached this waypoint.
        if (segment > 0 && Vector2.Dot(point - start, direction) < 0f)
        {
            segment--;
            start = activeSequentialPathLocal[segment];
            direction = activeSequentialPathLocal[segment + 1] - start;
        }

        float fraction = direction.sqrMagnitude > 0f
            ? Mathf.Clamp01(Vector2.Dot(point - start, direction) / direction.sqrMagnitude) : 0f;
        float progress = (segment + fraction) / last;
        if (nextSequentialPointIndex <= last)
            progress = Mathf.Min(progress, (last - 1f) / last);
        guidedVisualProgress = Mathf.Max(guidedVisualProgress, progress);
        guidedRevealMaterial.SetFloat(GuideProgressProperty, guidedVisualProgress);
    }

    private void ClearGuidedReveal()
    {
        if (guidedRevealMaterial != null)
        {
            guidedRevealMaterial.SetFloat("_StencilComp", 3f);
            guidedRevealMaterial.SetFloat(GuideProgressProperty, 1f);
            guidedRevealMaterial.SetTexture(GuideMapProperty, null);
        }
        if (guidedRevealMap != null) Destroy(guidedRevealMap);
        guidedRevealMap = null;
        guidedRevealMaterial = null;
    }

    private void OnDestroy()
    {
        ClearGuidedReveal();
    }

    /// <summary>
    /// Width of the active section around its hint path, so the fill covers
    /// the whole section without spilling far past it.
    /// </summary>
    private float EstimateGuideFillThickness()
    {
        if (activePixels == null || activeSequentialPathLocal.Count < 2) return penRadius;

        List<float> halfWidths = new List<float>();
        int count = activeSequentialPathLocal.Count;
        for (int i = 0; i < count; i += 2)
        {
            Vector2 point = activeSequentialPathLocal[i];
            if (!ContainsInk(point)) continue;
            Vector2 tangent = activeSequentialPathLocal[Mathf.Min(count - 1, i + 2)] - activeSequentialPathLocal[Mathf.Max(0, i - 2)];
            if (tangent.sqrMagnitude <= Mathf.Epsilon) continue;
            Vector2 normal = new Vector2(-tangent.y, tangent.x).normalized;
            halfWidths.Add(Mathf.Max(MeasureInk(point, normal), MeasureInk(point, -normal)));
        }

        if (halfWidths.Count == 0) return penRadius;
        // A high percentile covers wide parts of the section while ignoring
        // spots where the section touches itself (loops, junctions).
        halfWidths.Sort();
        float half = halfWidths[Mathf.Min(halfWidths.Count - 1, Mathf.FloorToInt(halfWidths.Count * 0.8f))];
        return Mathf.Clamp(2f * (half + Mathf.Max(2f, letterBoundaryTolerance * 0.5f)), 12f, 480f);
    }

    private float MeasureInk(Vector2 origin, Vector2 direction)
    {
        const float step = 2f;
        const float maxDistance = 240f;
        float distance = 0f;
        while (distance + step <= maxDistance && ContainsInk(origin + direction * (distance + step)))
            distance += step;
        return distance;
    }

    private bool IsNearActiveGuide(Vector2 point)
    {
        float radiusSquared = fingerAllowance * fingerAllowance;
        foreach (Vector2 guidePoint in activeSequentialPathLocal)
            if ((guidePoint - point).sqrMagnitude <= radiusSquared) return true;
        return false;
    }

    private bool IsNearGuideProgress(Vector2 point, int next)
    {
        float radiusSquared = fingerAllowance * fingerAllowance;
        int from = Mathf.Max(0, next - 3);
        int to = Mathf.Min(activeSequentialPathLocal.Count - 1, next + 3);
        for (int i = from; i <= to; i++)
            if ((activeSequentialPathLocal[i] - point).sqrMagnitude <= radiusSquared) return true;
        return false;
    }

    private void UseGuideCoverageTargets()
    {
        // Even spacing gives the same credit per unit of travel on bends and straight lines.
        remainingUncoveredPoints.Clear();
        Vector2 start = activeSequentialPathLocal[0];
        Vector2 startTangent = (activeSequentialPathLocal[1] - start).normalized;
        remainingGuideCheckpoints.Add((start, startTangent));
        float untilNext = GuideSpacing;
        for (int i = 1; i < activeSequentialPathLocal.Count; i++)
        {
            Vector2 a = activeSequentialPathLocal[i - 1], b = activeSequentialPathLocal[i];
            float length = Vector2.Distance(a, b);
            if (length <= Mathf.Epsilon) continue;
            Vector2 tangent = (b - a) / length;
            while (untilNext <= length)
            {
                remainingGuideCheckpoints.Add((a + tangent * untilNext, tangent));
                untilNext += GuideSpacing;
            }
            untilNext -= length;
        }
        Vector2 end = activeSequentialPathLocal[activeSequentialPathLocal.Count - 1];
        Vector2 endTangent = (end - activeSequentialPathLocal[activeSequentialPathLocal.Count - 2]).normalized;
        remainingGuideCheckpoints.Add((end, endTangent));
        totalSamplePointsCount = remainingGuideCheckpoints.Count;
    }

    private void CacheOrderedGuide(TracingStrokeStep step)
    {
        if (step == null || !step.TryBuildHintPath(activeSequentialPathLocal)) return;
        var authored = new List<Vector2>(activeSequentialPathLocal);
        activeSequentialPathLocal.Clear();
        activeSequentialPathLocal.Add(authored[0]);
        for (int i = 1; i < authored.Count; i++)
        {
            int divisions = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(authored[i - 1], authored[i]) / GuideSpacing));
            for (int j = 1; j <= divisions; j++)
                activeSequentialPathLocal.Add(Vector2.Lerp(authored[i - 1], authored[i], (float)j / divisions));
        }

        // Older hand-recorded hints can extend past the stroke ends. Pull those
        // points onto nearby ink so the hand and the input use the same route.
        if (!restrictDrawingToLetterShape || targetSamplePoints.Count == 0) return;
        float snapDistanceSquared = directionPathTolerance * directionPathTolerance;
        for (int i = 0; i < activeSequentialPathLocal.Count; i++)
        {
            Vector2 point = activeSequentialPathLocal[i];
            if (IsOnActiveMask(point)) continue;
            float nearest = snapDistanceSquared;
            foreach (Vector2 ink in targetSamplePoints)
            {
                float distance = (ink - point).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                activeSequentialPathLocal[i] = ink;
            }
        }

        // Snapping can leave long jumps between waypoints. Refill them so progress
        // advances evenly. A route that crosses a gap in the ink (dotted or
        // separated strokes) keeps its order: the direction still applies there.
        var snapped = new List<Vector2>(activeSequentialPathLocal);
        activeSequentialPathLocal.Clear();
        activeSequentialPathLocal.Add(snapped[0]);
        for (int i = 1; i < snapped.Count; i++)
        {
            Vector2 a = snapped[i - 1], b = snapped[i];
            int divisions = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / GuideSpacing));
            for (int j = 1; j <= divisions; j++)
                activeSequentialPathLocal.Add(Vector2.Lerp(a, b, (float)j / divisions));
        }
    }

    private bool FollowGuide(Vector2 point, List<Vector2> guide, float tolerance, float backtrack, ref int next)
    {
        int last = guide.Count - 1;
        float distance = next == 0 ? float.PositiveInfinity : Vector2.Distance(point, guide[next - 1]);
        int reached = next;
        float lookahead = 0f;
        // Search a short distance along the route. Uneven spacing or a slight
        // sideways wobble can put the nearest checkpoint beyond its neighbor.
        for (int i = next; i < last; i++)
        {
            if (i > 0) lookahead += Vector2.Distance(guide[i - 1], guide[i]);
            if (lookahead > GuideSpacing * 3f) break;
            float candidate = Vector2.Distance(point, guide[i]);
            if (candidate > tolerance || candidate > distance) continue;
            distance = candidate;
            reached = i + 1;
        }
        next = reached;
        if (next > 0 && next <= last && IsAtGuideEnd(point, guide, tolerance) &&
            IsOnFinalApproach(guide, next))
            next = guide.Count;
        if (distance > tolerance) return false;

        // Moving back against the shown direction is not tracing. Measure along
        // the local route direction, smoothed over a few waypoints so jitter and
        // the edge of a wide stroke do not count as going backwards.
        if (next >= 2)
        {
            int checkpoint = Mathf.Min(next, guide.Count) - 1;
            Vector2 tangent = guide[Mathf.Min(guide.Count - 1, checkpoint + 2)] - guide[Mathf.Max(0, checkpoint - 2)];
            if (tangent.sqrMagnitude > Mathf.Epsilon &&
                Vector2.Dot(point - guide[checkpoint], tangent.normalized) < -backtrack)
                return false;
        }
        return true;
    }

    private bool IsAtGuideEnd(Vector2 point, List<Vector2> guide, float tolerance)
    {
        int last = guide.Count - 1;
        Vector2 end = guide[last];
        int previous = last - 1;
        while (previous > 0 && (end - guide[previous]).sqrMagnitude < 0.01f)
            previous--;
        Vector2 tangent = (end - guide[previous]).normalized;
        Vector2 delta = point - end;
        if (tangent == Vector2.zero)
            return delta.sqrMagnitude <= GuideSpacing * GuideSpacing;

        // The authoring point may sit on an edge of the visible ink. Use the
        // width of the actual stroke at its end while keeping the approach short.
        if (Mathf.Abs(Vector2.Dot(delta, tangent)) > GuideSpacing * 1.5f)
            return false;
        float sideways = Mathf.Abs(Vector2.Dot(delta, Vector2.Perpendicular(tangent)));
        return sideways <= Mathf.Min(tolerance, 24f) ||
               (sideways <= tolerance && IsOnActiveMask(point));
    }

    private static bool IsOnFinalApproach(List<Vector2> guide, int next)
    {
        if (next == guide.Count - 1) return true;
        float remaining = 0f;
        for (int i = next; i < guide.Count; i++)
        {
            remaining += Vector2.Distance(guide[i - 1], guide[i]);
            if (remaining > GuideSpacing * 6f) return false;
        }

        // Near a turn, an off-center touch can be closest to an earlier point.
        // Require most of the route before accepting its visible endpoint.
        float traveled = 0f;
        for (int i = 1; i < next; i++)
        {
            traveled += Vector2.Distance(guide[i - 1], guide[i]);
            if (traveled >= remaining * 5f) return true;
        }

        return false;
    }

    private Vector2 GetCenteredDrawingScreenPosition(Vector2 screenPosition)
    {
        if (!centerPenOnActiveStroke || revealTargetGraphic == null ||
            targetSamplePoints == null || targetSamplePoints.Count == 0)
        {
            return screenPosition;
        }

        RectTransform targetRect = revealTargetGraphic.rectTransform;
        Camera uiCamera = (parentCanvas != null && parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
            ? null
            : parentCanvas?.worldCamera;
        if (uiCamera == null && parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            uiCamera = mainCamera;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                targetRect, screenPosition, uiCamera, out Vector2 touchedLocalPoint))
        {
            return screenPosition;
        }

        float searchRadius = Mathf.Max(
            letterBoundaryTolerance * 2f,
            penRadius * centerSearchRadiusMultiplier
        );
        float sqrSearchRadius = searchRadius * searchRadius;
        Vector2 centeredLocalPoint = Vector2.zero;
        int nearbyPointCount = 0;

        for (int i = 0; i < targetSamplePoints.Count; i++)
        {
            Vector2 samplePoint = targetSamplePoints[i];
            if ((samplePoint - touchedLocalPoint).sqrMagnitude <= sqrSearchRadius)
            {
                centeredLocalPoint += samplePoint;
                nearbyPointCount++;
            }
        }

        if (nearbyPointCount == 0)
        {
            return screenPosition;
        }

        centeredLocalPoint /= nearbyPointCount;
        Vector3 centeredWorldPoint = targetRect.TransformPoint(centeredLocalPoint);
        return RectTransformUtility.WorldToScreenPoint(uiCamera, centeredWorldPoint);
    }

    private bool IsOnActiveMask(Vector2 point)
    {
        if (activePixels == null) return false;
        if (ContainsInk(point)) return true;
        // Give the fingertip a small margin at an antialiased edge.
        float edge = Mathf.Max(0f, letterBoundaryTolerance);
        for (int i = 0; i < EdgeOffsets.Length; i++)
            if (ContainsInk(point + EdgeOffsets[i] * edge)) return true;
        return false;
    }

    private static readonly Vector2[] EdgeOffsets =
    {
        Vector2.left, Vector2.right, Vector2.up, Vector2.down,
        new Vector2(.707f, .707f), new Vector2(.707f, -.707f),
        new Vector2(-.707f, .707f), new Vector2(-.707f, -.707f)
    };

    private bool ContainsInk(Vector2 point)
    {
        if (!activeSpriteRect.Contains(point)) return false;
        Vector2 uv = Rect.PointToNormalized(activeSpriteRect, point);
        int x = Mathf.Min(Mathf.FloorToInt(activeTextureRect.xMax) - 1,
            Mathf.FloorToInt(activeTextureRect.x + uv.x * activeTextureRect.width));
        int y = Mathf.Min(Mathf.FloorToInt(activeTextureRect.yMax) - 1,
            Mathf.FloorToInt(activeTextureRect.y + uv.y * activeTextureRect.height));
        int index = y * activeTextureWidth + x;
        return (uint)index < (uint)activePixels.Length && activePixels[index].a > 20;
    }

    private void StartNewStroke(Vector2 screenPosition)
    {
        GameObject lineObj = new GameObject("PenStroke", typeof(RectTransform));
        
        Transform targetParent = null;
        if (drawingMode == DrawingMode.RevealMask && maskParent != null)
        {
            targetParent = maskParent;
        }
        else if (linesParent != null)
        {
            targetParent = linesParent;
        }
        else if (parentCanvas != null)
        {
            targetParent = parentCanvas.transform;
        }

        if (targetParent != null)
        {
            lineObj.transform.SetParent(targetParent, false);

            if (drawingMode == DrawingMode.RevealMask)
            {
                // Stencil writers must render before every sequence reveal layer.
                lineObj.transform.SetSiblingIndex(GetStencilWriterSiblingIndex(targetParent));
            }
            else if (targetParent == parentCanvas.transform)
            {
                // Place stroke directly behind the hand image in the Canvas hierarchy
                lineObj.transform.SetSiblingIndex(transform.GetSiblingIndex());
            }
        }

        RectTransform lineRect = lineObj.GetComponent<RectTransform>();
        lineRect.anchorMin = Vector2.zero;
        lineRect.anchorMax = Vector2.one;
        lineRect.sizeDelta = Vector2.zero;
        lineRect.anchoredPosition = Vector2.zero;

        if (!TryGetStrokeLocalPoint(screenPosition, lineRect, out Vector2 localPoint))
        {
            Destroy(lineObj);
            return;
        }

        currentUILine = lineObj.AddComponent<UILine>();
        if (drawingMode == DrawingMode.RevealMask && maskWriterMaterial != null)
        {
            currentUILine.material = CreateStrokeMaskMaterial();
        }
        else
        {
            currentUILine.color = penColor;
        }
        currentUILine.thickness = penRadius;

        lastLocalPoint = localPoint;
        currentUILine.AddPoint(localPoint);
        OnTraceStarted?.Invoke();

        CheckCoverageProgress(isFinalRelease: false);
    }

    private void UpdateCurrentStroke(Vector2 screenPosition)
    {
        RectTransform strokeRect = currentUILine != null ? currentUILine.rectTransform : null;
        if (TryGetStrokeLocalPoint(screenPosition, strokeRect, out Vector2 localPoint))
        {
            if (Vector2.Distance(lastLocalPoint, localPoint) >= minDistanceBetweenPoints)
            {
                lastLocalPoint = localPoint;
                currentUILine.AddPoint(localPoint);

                CheckCoverageProgress(isFinalRelease: false);
            }
        }
    }

    private bool TryGetStrokeLocalPoint(Vector2 screenPosition, RectTransform strokeRect, out Vector2 localPoint)
    {
        localPoint = Vector2.zero;

        if (strokeRect == null)
        {
            return false;
        }

        Camera uiCamera = (parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay) ? null : parentCanvas.worldCamera;
        if (uiCamera == null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
        {
            uiCamera = mainCamera;
        }

        return RectTransformUtility.ScreenPointToLocalPointInRectangle(strokeRect, screenPosition, uiCamera, out localPoint);
    }

    private void FinishStroke(bool allowCompletion = true)
    {
        bool hadActiveStroke = currentUILine != null;
#if UNITY_EDITOR
        if (hadActiveStroke)
        {
            CacheCurrentStrokeAsHintPath();
        }
#endif
        if (allowCompletion) CheckCoverageProgress(isFinalRelease: true);
        bool notifyStopped = hadActiveStroke && currentUILine != null;
        currentUILine = null;

        if (notifyStopped)
        {
            OnTraceStopped?.Invoke();
#if UNITY_EDITOR
            if (saveHandHintPathFromNextStroke)
            {
                SaveLastCompletedHintPath();
            }
#endif
        }
    }

    /// <summary>
    /// Checks stroke line coverage against remaining uncovered sample points.
    /// </summary>
    private void CheckCoverageProgress(bool isFinalRelease)
    {
        if (!autoCompleteOnHighCoverage || isCompleted || totalSamplePointsCount == 0) return;
        if (currentUILine == null || currentUILine.points == null || currentUILine.points.Count == 0) return;

        if (traceInShownDirectionOnly && activeSequentialPathLocal.Count >= 2)
        {
            // Guided tracing measures the ordered route. A wide glyph can extend
            // well beyond the brush on both sides of a perfectly traced centerline.
            currentCoverageProgress = (float)nextSequentialPointIndex / activeSequentialPathLocal.Count;
            if (nextSequentialPointIndex == activeSequentialPathLocal.Count &&
                (!completeOnlyOnMouseRelease || isFinalRelease))
                AutoCompleteMask();
            return;
        }

        if (activeSequentialPathLocal.Count >= 2)
        {
            CheckGuideCoverage(isFinalRelease);
            return;
        }

        List<Vector2> linePoints = currentUILine.points;
        float hitRadius = penRadius * hitRadiusRatio;

        RectTransform strokeRect = currentUILine.rectTransform;
        bool hasTarget = revealTargetGraphic != null && strokeRect != null;

        for (int i = remainingUncoveredPoints.Count - 1; i >= 0; i--)
        {
            Vector2 samplePt = remainingUncoveredPoints[i];
            
            Vector2 strokeSpacePt = samplePt;
            if (hasTarget)
            {
                Vector3 worldPt = revealTargetGraphic.rectTransform.TransformPoint(samplePt);
                strokeSpacePt = strokeRect.InverseTransformPoint(worldPt);
            }

            bool covered = false;
            int last = linePoints.Count - 1;
            if (last > 0)
                covered = IsPointNearSegment(strokeSpacePt, linePoints[last - 1], linePoints[last], hitRadius);

            if (!covered && linePoints.Count == 1)
            {
                if (Vector2.Distance(strokeSpacePt, linePoints[0]) <= hitRadius)
                {
                    covered = true;
                }
            }

            if (covered)
            {
                remainingUncoveredPoints.RemoveAt(i);
            }
        }

        int coveredCount = totalSamplePointsCount - remainingUncoveredPoints.Count;
        currentCoverageProgress = (float)coveredCount / totalSamplePointsCount;

        float activeCompletionThreshold = GetActiveCompletionThreshold();

        if (isFinalRelease || currentCoverageProgress >= activeCompletionThreshold)
        {
            Debug.Log($"[PenDrawer] Progress: {currentCoverageProgress * 100:F1}% ({coveredCount}/{totalSamplePointsCount})");
        }

        if (currentCoverageProgress >= activeCompletionThreshold)
        {
            if (!completeOnlyOnMouseRelease || isFinalRelease)
            {
                AutoCompleteMask();
            }
        }
    }

    private void CheckGuideCoverage(bool isFinalRelease)
    {
        List<Vector2> points = currentUILine.points;
        RectTransform stroke = currentUILine.rectTransform;
        RectTransform target = revealTargetGraphic.rectTransform;
        int last = points.Count - 1;
        Vector2 from = target.InverseTransformPoint(stroke.TransformPoint(points[Mathf.Max(0, last - 1)]));
        Vector2 to = target.InverseTransformPoint(stroke.TransformPoint(points[last]));
        float sidewaysTolerance = Mathf.Max(GuideSpacing, fingerAllowance);

        for (int i = remainingGuideCheckpoints.Count - 1; i >= 0; i--)
        {
            var checkpoint = remainingGuideCheckpoints[i];
            Vector2 tangent = checkpoint.tangent;
            if (tangent == Vector2.zero)
            {
                if (IsPointNearSegment(checkpoint.point, from, to, GuideSpacing))
                    remainingGuideCheckpoints.RemoveAt(i);
                continue;
            }

            // Allow room beside the guide but keep the tolerance along the stroke
            // short, so the edge of a wide brush cannot finish an untraced section.
            Vector2 normal = new Vector2(-tangent.y, tangent.x);
            Vector2 a = from - checkpoint.point;
            Vector2 b = to - checkpoint.point;
            Vector2 scaledFrom = new Vector2(Vector2.Dot(a, tangent) / GuideSpacing, Vector2.Dot(a, normal) / sidewaysTolerance);
            Vector2 scaledTo = new Vector2(Vector2.Dot(b, tangent) / GuideSpacing, Vector2.Dot(b, normal) / sidewaysTolerance);
            if (IsPointNearSegment(Vector2.zero, scaledFrom, scaledTo, 1f))
                remainingGuideCheckpoints.RemoveAt(i);
        }

        currentCoverageProgress = 1f - (float)remainingGuideCheckpoints.Count / totalSamplePointsCount;
        if (remainingGuideCheckpoints.Count == 0 && (!completeOnlyOnMouseRelease || isFinalRelease))
            AutoCompleteMask();
    }

    private bool IsPointNearSegment(Vector2 p, Vector2 a, Vector2 b, float radius)
    {
        Vector2 ab = b - a;
        float sqrLen = ab.sqrMagnitude;
        if (sqrLen == 0) return Vector2.Distance(p, a) <= radius;

        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / sqrLen);
        Vector2 projection = a + t * ab;
        return Vector2.Distance(p, projection) <= radius;
    }

    /// <summary>
    /// Instantly forces 100% reveal of the mask graphic.
    /// </summary>
    private void AutoCompleteMask()
    {
        if (isCompleted) return;
        ClearGuidedReveal();

        activeLetterSequence = GetActiveLetterSequence();
        if (activeLetterSequence != null)
        {
            CompleteCurrentSequenceStrokeLayer();
            if (HasNextSequenceStep())
            {
                // Wait for a new press or eligible movement before painting the next stroke.
                drawingLockedUntilRelease = true;
                OnStrokeStepCompleted?.Invoke();
                AdvanceToNextSequenceStep();
                return;
            }
        }

        isCompleted = true;
        drawingLockedAfterCompletion = true;
        drawingLockedUntilRelease = true;
        currentCoverageProgress = 1f;

        if (revealMaterial != null)
        {
            // Set Stencil Comp to Always (8) to display 100% of the graphic
            revealMaterial.SetFloat("_StencilComp", 8f);
        }
        if (hiddenFinalRevealTarget != null)
        {
            hiddenFinalRevealTarget.enabled = true;
        }

        Debug.Log($"[PenDrawer] Completed '{GetActiveTracingName()}'.");
        OnMaskCompleted?.Invoke();
    }

    private void CompleteCurrentSequenceStrokeLayer()
    {
        if (currentSequenceStepIndex < 0 || currentSequenceStepIndex >= sequenceRevealMaterials.Count)
        {
            return;
        }

        Material activeLayerMaterial = sequenceRevealMaterials[currentSequenceStepIndex];
        if (activeLayerMaterial != null && activeLayerMaterial.HasProperty("_StencilComp"))
        {
            activeLayerMaterial.SetFloat("_StencilComp", 8f);
        }
    }

    private void AdvanceToNextSequenceStep()
    {
        currentSequenceStepIndex++;
        currentCoverageProgress = 0f;
        isCompleted = false;
        if (guidedTracing)
        {
            guidedTracing = false;
            OnTraceStopped?.Invoke();
        }
        if (currentUILine != null)
        {
            currentUILine = null;
            OnTraceStopped?.Invoke();
        }

        RebuildSamplePoints();
        Debug.Log($"[PenDrawer] Advanced to {GetActiveTracingName()}.");
    }

    private Vector2 GetPenTipScreenPosition()
    {
        Vector2 mousePos = ObjectFollowMouse.GetPointerScreenPosition();
        return mousePos + tipOffset;
    }

    public void ClearAllLines()
    {
        currentSequenceStepIndex = 0;
        activeLetterSequence = GetActiveLetterSequence();
        currentUILine = null;
        drawingLockedAfterCompletion = false;
        drawingLockedUntilRelease = false;
        ResetSequenceStrokeLayers();

        List<Transform> parentsToCheck = new List<Transform>();
        if (maskParent != null) parentsToCheck.Add(maskParent);
        if (linesParent != null) parentsToCheck.Add(linesParent);
        if (revealTargetGraphic != null && revealTargetGraphic.transform.parent != null &&
            !parentsToCheck.Contains(revealTargetGraphic.transform.parent))
        {
            parentsToCheck.Add(revealTargetGraphic.transform.parent);
        }
        if (parentCanvas != null && !parentsToCheck.Contains(parentCanvas.transform)) parentsToCheck.Add(parentCanvas.transform);

        foreach (Transform parent in parentsToCheck)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child.name.StartsWith("PenStroke"))
                {
                    Destroy(child.gameObject);
                }
            }
        }

        for (int i = 0; i < runtimeStrokeMaterials.Count; i++)
        {
            if (runtimeStrokeMaterials[i] != null)
            {
                Destroy(runtimeStrokeMaterials[i]);
            }
        }
        runtimeStrokeMaterials.Clear();

        // Reset completion status and sample points for the new/cleared letter
        RebuildSamplePoints();
        TracingRestarted?.Invoke();
    }

#if UNITY_EDITOR
    private void HandleHintPathRecordingShortcut()
    {
        if (!Application.isPlaying || tracingSequence == null || revealTargetGraphic == null)
        {
            return;
        }

        if (!IsSaveHintPathKeyPressed())
        {
            return;
        }

        if (currentUILine != null)
        {
            CacheCurrentStrokeAsHintPath();
        }

        SaveLastCompletedHintPath();
    }

    private bool IsSaveHintPathKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#else
        return false;
#endif
    }

    private void CacheCurrentStrokeAsHintPath()
    {
        lastCompletedHintPathLocal.Clear();

        if (!TryGetCurrentStrokeInRevealLocalSpace(activeHintPathLocalBuffer))
        {
            return;
        }

        ResamplePath(activeHintPathLocalBuffer, lastCompletedHintPathLocal, recordedHintPathMaxPoints);
        lastCompletedHintLetterNumber = currentLetterNumber;
        lastCompletedHintStepIndex = currentSequenceStepIndex;
    }

    private bool TryGetCurrentStrokeInRevealLocalSpace(List<Vector2> outputPath)
    {
        if (outputPath == null)
        {
            return false;
        }

        outputPath.Clear();

        if (currentUILine == null ||
            currentUILine.points == null ||
            currentUILine.points.Count < 2 ||
            currentUILine.rectTransform == null ||
            revealTargetGraphic == null)
        {
            return false;
        }

        RectTransform strokeRect = currentUILine.rectTransform;
        RectTransform revealRect = revealTargetGraphic.rectTransform;
        float minSqrDistance = Mathf.Max(0f, recordedHintPathMinPointDistance);
        minSqrDistance *= minSqrDistance;
        Vector2 lastAccepted = Vector2.zero;
        bool hasAcceptedPoint = false;

        for (int i = 0; i < currentUILine.points.Count; i++)
        {
            Vector3 worldPoint = strokeRect.TransformPoint(currentUILine.points[i]);
            Vector2 revealLocalPoint = revealRect.InverseTransformPoint(worldPoint);

            if (hasAcceptedPoint && (revealLocalPoint - lastAccepted).sqrMagnitude < minSqrDistance)
            {
                continue;
            }

            outputPath.Add(revealLocalPoint);
            lastAccepted = revealLocalPoint;
            hasAcceptedPoint = true;
        }

        if (outputPath.Count < 2 && currentUILine.points.Count >= 2)
        {
            Vector3 firstWorldPoint = strokeRect.TransformPoint(currentUILine.points[0]);
            Vector3 lastWorldPoint = strokeRect.TransformPoint(currentUILine.points[currentUILine.points.Count - 1]);
            outputPath.Clear();
            outputPath.Add(revealRect.InverseTransformPoint(firstWorldPoint));
            outputPath.Add(revealRect.InverseTransformPoint(lastWorldPoint));
        }

        return outputPath.Count >= 2;
    }

    private void ResamplePath(List<Vector2> sourcePath, List<Vector2> outputPath, int maxPoints)
    {
        outputPath.Clear();

        if (sourcePath == null || sourcePath.Count < 2)
        {
            return;
        }

        int targetCount = Mathf.Clamp(maxPoints, 2, sourcePath.Count);
        if (targetCount >= sourcePath.Count)
        {
            outputPath.AddRange(sourcePath);
            return;
        }

        float totalLength = GetPathLength(sourcePath);
        if (totalLength <= 0.01f)
        {
            outputPath.Add(sourcePath[0]);
            outputPath.Add(sourcePath[sourcePath.Count - 1]);
            return;
        }

        for (int i = 0; i < targetCount; i++)
        {
            float distance = totalLength * i / (targetCount - 1);
            outputPath.Add(GetPointAtDistance(sourcePath, distance));
        }
    }

    private float GetPathLength(List<Vector2> path)
    {
        float length = 0f;
        for (int i = 0; i < path.Count - 1; i++)
        {
            length += Vector2.Distance(path[i], path[i + 1]);
        }

        return length;
    }

    private Vector2 GetPointAtDistance(List<Vector2> path, float targetDistance)
    {
        float travelled = 0f;
        for (int i = 0; i < path.Count - 1; i++)
        {
            Vector2 from = path[i];
            Vector2 to = path[i + 1];
            float segmentLength = Vector2.Distance(from, to);
            if (segmentLength <= 0.01f)
            {
                continue;
            }

            if (travelled + segmentLength >= targetDistance)
            {
                float t = (targetDistance - travelled) / segmentLength;
                return Vector2.LerpUnclamped(from, to, t);
            }

            travelled += segmentLength;
        }

        return path[path.Count - 1];
    }

    private void SaveLastCompletedHintPath()
    {
        if (tracingSequence == null || lastCompletedHintPathLocal.Count < 2)
        {
            Debug.LogWarning("[PenDrawer] Draw a stroke first before saving a hand hint path.");
            return;
        }

        LetterSequence sequence = tracingSequence.GetLetter(lastCompletedHintLetterNumber);
        TracingStrokeStep step = sequence != null ? sequence.GetStep(lastCompletedHintStepIndex) : null;
        if (step == null)
        {
            Debug.LogWarning($"[PenDrawer] Could not find letter {lastCompletedHintLetterNumber}, stroke {lastCompletedHintStepIndex + 1} to save hand hint path.");
            return;
        }

        UnityEngine.Object assetToSave = tracingSequence.GetLetterAsset(lastCompletedHintLetterNumber);
        if (assetToSave == null)
        {
            assetToSave = tracingSequence;
        }

        UnityEditor.Undo.RecordObject(assetToSave, "Save Recorded Hand Hint Path");
        step.ReplaceHintPath(lastCompletedHintPathLocal);
        UnityEditor.EditorUtility.SetDirty(assetToSave);
        UnityEditor.AssetDatabase.SaveAssets();
        saveHandHintPathFromNextStroke = false;
        Debug.Log($"[PenDrawer] Saved {lastCompletedHintPathLocal.Count} hand hint path points for letter {lastCompletedHintLetterNumber}, stroke {lastCompletedHintStepIndex + 1}.");
    }
#endif

    private void OnDrawGizmosSelected()
    {
        if (revealTargetGraphic == null || targetSamplePoints == null || targetSamplePoints.Count == 0) return;

        if (!traceInShownDirectionOnly && activeSequentialPathLocal.Count >= 2)
        {
            Gizmos.color = Color.red;
            foreach (var checkpoint in remainingGuideCheckpoints)
                Gizmos.DrawSphere(revealTargetGraphic.rectTransform.TransformPoint(checkpoint.point), 3f);
            return;
        }

        foreach (Vector2 pt in targetSamplePoints)
        {
            if (remainingUncoveredPoints.Contains(pt))
            {
                Gizmos.color = Color.red;
            }
            else
            {
                Gizmos.color = Color.green;
            }

            Vector3 worldPos = revealTargetGraphic.rectTransform.TransformPoint(pt);
            Gizmos.DrawSphere(worldPos, 3f);
        }
    }


    private bool IsMouseJustPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current?.primaryTouch.press.wasPressedThisFrame == true) return true;
        if (Pen.current != null && (Pen.current.tip.wasPressedThisFrame || Pen.current.press.wasPressedThisFrame))
        {
            return true;
        }
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            return true;
        }
        if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(0);
#else
        return false;
#endif
    }

    private static bool IsMouseHeldDown()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current?.primaryTouch.press.isPressed == true) return true;
        if (Pen.current != null && (Pen.current.tip.isPressed || Pen.current.press.isPressed))
        {
            return true;
        }
        if (Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            return true;
        }
        if (Pointer.current != null && Pointer.current.press.isPressed)
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButton(0);
#else
        return false;
#endif
    }

    private bool IsMouseJustReleased()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current?.primaryTouch.press.wasReleasedThisFrame == true) return true;
        if (Pen.current != null && (Pen.current.tip.wasReleasedThisFrame || Pen.current.press.wasReleasedThisFrame))
        {
            return true;
        }
        if (Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame)
        {
            return true;
        }
        if (Pointer.current != null && Pointer.current.press.wasReleasedThisFrame)
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonUp(0);
#else
        return false;
#endif
    }

    private bool IsRightMouseJustPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Pen.current != null && (Pen.current.firstBarrelButton.wasPressedThisFrame || Pen.current.secondBarrelButton.wasPressedThisFrame))
        {
            return true;
        }
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(1);
#else
        return false;
#endif
    }
}

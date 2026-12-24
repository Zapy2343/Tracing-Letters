using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class TracingStrokeHintController : MonoBehaviour
{
    [SerializeField] private PenDrawer penDrawer;
    [SerializeField] private RectTransform handTemplate;
    [SerializeField] private float initialDelay = 0.6f;
    [SerializeField] private float stepDelay = 0.35f;
    [SerializeField] private float hintDuration = 1.25f;
    [Tooltip("Fastest the hand may move, in letter units per second. Long strokes take longer than Hint Duration, so the hand stays easy to follow.")]
    [Min(1f)] [SerializeField] private float maxHintSpeed = 480f;
    [Tooltip("Fingertip position on the hand sprite, measured from the bottom-left.")]
    [SerializeField] private Vector2 fingertip = new Vector2(0.241573f, 0.985714f);
    [SerializeField] private float handScale = 1.65f;

    private RectTransform hintHand;
    private Image hintImage;
    private CanvasGroup hintCanvasGroup;
    private Coroutine hintRoutine;
    private int shownLetterNumber = -1;
    private int shownStepIndex = -1;
    private int observedLetterNumber = -1;
    private int observedStepIndex = -1;
    private readonly HashSet<string> playedStrokeHints = new HashSet<string>();
    private readonly List<Vector2> localHintPath = new List<Vector2>();

    private float idleTimer = 0f;

    private void Awake()
    {
        ResolveReferences();
        CreateHintHand();
    }

    private void OnEnable()
    {
        ResolveReferences();
        CreateHintHand();
        Subscribe();
        idleTimer = 0f;
        UpdateObservedStep();
        SetHintGate(false);
        ScheduleHint(initialDelay);
    }

    private void Update()
    {
        if (penDrawer == null)
        {
            return;
        }

        if (penDrawer.IsActivelyDrawing)
        {
            idleTimer = 0f;
            if (hintRoutine != null)
            {
                StopHint();
            }
            return;
        }

        if (penDrawer.IsDrawingLockedAfterCompletion)
        {
            idleTimer = 0f;
            if (hintRoutine != null)
            {
                StopHint();
            }
            return;
        }

        if (penDrawer.CurrentLetterNumber != observedLetterNumber || penDrawer.CurrentSequenceStepIndex != observedStepIndex)
        {
            float delay = (penDrawer.CurrentLetterNumber != observedLetterNumber) ? initialDelay : stepDelay;
            idleTimer = 0f;
            UpdateObservedStep();
            SetHintGate(false);
            ScheduleHint(delay);
            return;
        }

        if (hintRoutine == null)
        {
            idleTimer += Time.unscaledDeltaTime;
            if (idleTimer >= stepDelay)
            {
                idleTimer = 0f;
                ScheduleHint(0f);
            }
        }
    }

    private void OnDisable()
    {
        Unsubscribe();
        StopHint();
        SetHintGate(false);
    }

    private void Subscribe()
    {
        if (penDrawer == null)
        {
            return;
        }

        penDrawer.OnStrokeStepCompleted.RemoveListener(ShowNextStepHint);
        penDrawer.OnMaskCompleted.RemoveListener(StopHint);
        penDrawer.OnTraceStarted.RemoveListener(StopHint);

        penDrawer.OnStrokeStepCompleted.AddListener(ShowNextStepHint);
        penDrawer.OnMaskCompleted.AddListener(StopHint);
        penDrawer.OnTraceStarted.AddListener(StopHint);
        penDrawer.TracingRestarted += OnTracingRestarted;
    }

    private void Unsubscribe()
    {
        if (penDrawer == null)
        {
            return;
        }

        penDrawer.OnStrokeStepCompleted.RemoveListener(ShowNextStepHint);
        penDrawer.OnMaskCompleted.RemoveListener(StopHint);
        penDrawer.OnTraceStarted.RemoveListener(StopHint);
        penDrawer.TracingRestarted -= OnTracingRestarted;
    }

    private void ShowNextStepHint()
    {
        ScheduleHint(stepDelay);
    }

    private void OnTracingRestarted()
    {
        UpdateObservedStep();
        idleTimer = 0f;
        ScheduleHint(initialDelay);
    }

    private void ScheduleHint(float delay)
    {
        if (penDrawer == null)
        {
            return;
        }

        StopHint();
        hintRoutine = StartCoroutine(HintRoutine(delay));
    }

    private IEnumerator HintRoutine(float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSecondsRealtime(delay);
        }

        if (!isActiveAndEnabled || penDrawer == null || penDrawer.IsActivelyDrawing || penDrawer.IsDrawingLockedAfterCompletion)
        {
            hintRoutine = null;
            yield break;
        }

        if (hintHand == null || penDrawer.RevealTargetGraphic == null ||
            !penDrawer.TryGetRemainingHintPathLocal(localHintPath))
        {
            HideHintHand();
            SetHintGate(false);
            hintRoutine = null;
            yield break;
        }

        shownLetterNumber = penDrawer.CurrentLetterNumber;
        shownStepIndex = penDrawer.CurrentSequenceStepIndex;
        UpdateObservedStep();

        hintHand.gameObject.SetActive(true);
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, hintDuration, GetPathLength(localHintPath) / maxHintSpeed);

        while (elapsed < duration)
        {
            if (penDrawer == null ||
                penDrawer.IsActivelyDrawing ||
                penDrawer.CurrentLetterNumber != shownLetterNumber ||
                penDrawer.CurrentSequenceStepIndex != shownStepIndex)
            {
                break;
            }

            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            float fade = Mathf.Sin(t * Mathf.PI);

            Vector2 point = GetPointOnPath(localHintPath, eased);
            PositionFingertip(point, handScale * Mathf.Lerp(0.9f, 1.04f, fade));
            hintCanvasGroup.alpha = fade;
            yield return null;
        }

        HideHintHand();
        SetHintGate(false);
        hintRoutine = null;
        idleTimer = 0f;
    }

    private void SetHintGate(bool locked)
    {
        if (penDrawer != null)
        {
            penDrawer.SetHintGateLocked(locked);
        }
    }

    private void PositionFingertip(Vector2 tracePoint, float scale)
    {
        hintHand.localScale = Vector3.one * scale;
        Rect rect = hintImage != null ? hintImage.GetPixelAdjustedRect() : hintHand.rect;
        if (hintImage != null && hintImage.preserveAspect && hintImage.overrideSprite != null &&
            rect.width > 0f && rect.height > 0f)
        {
            Vector2 spriteSize = hintImage.overrideSprite.rect.size;
            Vector2 size = spriteSize * Mathf.Min(rect.width / spriteSize.x, rect.height / spriteSize.y);
            rect = new Rect(rect.min + Vector2.Scale(rect.size - size, hintHand.pivot), size);
        }

        Vector3 target = penDrawer.RevealTargetGraphic.rectTransform.TransformPoint(tracePoint);
        Vector3 tipOffset = hintHand.TransformVector(Rect.NormalizedToPoint(rect, fingertip));
        hintHand.position = target - tipOffset;
    }

    private static float GetPathLength(List<Vector2> path)
    {
        float length = 0f;
        for (int i = 0; i < path.Count - 1; i++)
        {
            length += Vector2.Distance(path[i], path[i + 1]);
        }

        return length;
    }

    private Vector2 GetPointOnPath(List<Vector2> path, float normalizedTime)
    {
        if (path == null || path.Count == 0)
        {
            return Vector2.zero;
        }

        if (path.Count == 1)
        {
            return path[0];
        }

        float totalLength = GetPathLength(path);
        if (totalLength <= 0.01f)
        {
            return path[path.Count - 1];
        }

        float targetDistance = Mathf.Clamp01(normalizedTime) * totalLength;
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
                float segmentTime = (targetDistance - travelled) / segmentLength;
                return Vector2.LerpUnclamped(from, to, segmentTime);
            }

            travelled += segmentLength;
        }

        return path[path.Count - 1];
    }

    private void CreateHintHand()
    {
        if (hintHand != null || handTemplate == null)
        {
            return;
        }

        hintHand = Instantiate(handTemplate, handTemplate.parent);
        hintHand.name = "Stroke Hint Hand";
        hintHand.SetAsLastSibling();
        // Let the moving fingertip land between pixels without changing the rest of the UI.
        Canvas handCanvas = hintHand.gameObject.AddComponent<Canvas>();
        handCanvas.overridePixelPerfect = true;
        handCanvas.pixelPerfect = false;
        hintImage = hintHand.GetComponent<Image>();

        Graphic graphic = hintHand.GetComponent<Graphic>();
        if (graphic != null)
        {
            graphic.raycastTarget = false;
        }

        hintCanvasGroup = hintHand.GetComponent<CanvasGroup>();
        if (hintCanvasGroup == null)
        {
            hintCanvasGroup = hintHand.gameObject.AddComponent<CanvasGroup>();
        }

        HideHintHand();
    }

    private void HideHintHand()
    {
        if (hintHand == null)
        {
            return;
        }

        hintHand.gameObject.SetActive(false);
        hintHand.localScale = Vector3.one;

        if (hintCanvasGroup != null)
        {
            hintCanvasGroup.alpha = 0f;
        }
    }

    private void StopHint()
    {
        if (hintRoutine != null)
        {
            StopCoroutine(hintRoutine);
            hintRoutine = null;
        }

        HideHintHand();
    }

    private void ResolveReferences()
    {
        if (penDrawer == null)
        {
#if UNITY_2023_1_OR_NEWER
            penDrawer = FindFirstObjectByType<PenDrawer>();
#else
            penDrawer = FindObjectOfType<PenDrawer>();
#endif
        }
    }

    private void UpdateObservedStep()
    {
        if (penDrawer == null)
        {
            return;
        }

        observedLetterNumber = penDrawer.CurrentLetterNumber;
        observedStepIndex = penDrawer.CurrentSequenceStepIndex;
    }

    private bool IsCurrentStrokeHintPlayed()
    {
        return penDrawer != null && playedStrokeHints.Contains(GetCurrentStrokeHintKey());
    }

    private string GetCurrentStrokeHintKey()
    {
        if (penDrawer == null)
        {
            return string.Empty;
        }

        return $"{penDrawer.CurrentLetterNumber}:{penDrawer.CurrentSequenceStepIndex}";
    }
}

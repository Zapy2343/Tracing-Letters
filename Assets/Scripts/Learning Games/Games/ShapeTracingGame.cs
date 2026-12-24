using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Shape tracing: follow a thick track from the red start star.
/// Uses the same UILine graphic as letter tracing for the track and the child's stroke, and the same
/// GuidedTrace to follow the finger, so shapes and letters accept the same touches.
/// </summary>
public class ShapeTracingGame : LearningMiniGame
{
    private const float Spacing = ShapePaths.Spacing;

    private List<ShapePaths.ShapeDef> shapes;
    private ShapePaths.ShapeDef shape;
    private int shapeIndex;
    private readonly GuidedTrace trace = new GuidedTrace(point => true);
    private List<Vector2> path => trace.Route;
    private UILine tracedLine;
    private RectTransform canvasArea;
    private RectTransform hand;
    private Image startDot;
    private Image startStar;
    private Color shapeColor;
    private int progress => Mathf.Max(0, trace.Next - 1);
    private bool touching;
    private bool following;
    private int pointerId;
    private bool done;
    private float idleTime;
    private Coroutine hintRoutine;

    protected override void OnBegin()
    {
        shapes = ShapePaths.BuildShapes();
        NextShape();
    }

    private void Update()
    {
        if (done || touching || hand == null) return;
        idleTime += Time.unscaledDeltaTime;
        if (idleTime > 3f && hintRoutine == null)
        {
            hintRoutine = StartCoroutine(HandHint());
        }
    }

    private void NextShape()
    {
        StopAllCoroutines();
        hintRoutine = null;
        ClearRoot();
        shapeIndex = Application.isPlaying ? App.Progress.ShapeIndex : App.PreviewVariant;
        if (shapeIndex < 0 || shapeIndex >= shapes.Count) shapeIndex = 0;
        shape = shapes[shapeIndex];
        shapeColor = LearningUI.PaletteColor(shapeIndex);
        App.SetInstruction("Start at the red star!");

        Vector2 area = AreaSize;
        float size = Mathf.Min(area.y * 0.8f, area.x * 0.6f, 680f);
        trace.Tolerance = TraceTolerance.ForSize(size);

        // Paper
        Image paper = LearningUI.AddBoard(Root, "Paper");
        LearningUI.Place(paper.rectTransform, new Vector2(0f, -10f), new Vector2(size + 160f, size + 110f));

        canvasArea = LearningUI.NewRect("Shape", Root);
        LearningUI.Place(canvasArea, new Vector2(0f, -10f), new Vector2(size, size));

        // Build a dense path in local units.
        List<Vector2> pts = new List<Vector2>();
        foreach (Vector2 p in shape.Points) pts.Add(p * size * 0.5f);
        if (shape.Closed) pts.Add(pts[0]);
        trace.SetRoute(ShapePaths.Resample(pts, Spacing));

        // Track shadow, track, dotted guide.
        UILine trackShadow = AddLine("Track Shadow", 128f, new Color(0.25f, 0.12f, 0.45f, 0.12f));
        trackShadow.points = new List<Vector2>(path);
        UILine track = AddLine("Track", 112f, LearningUI.Lighten(shapeColor, 0.75f));
        track.points = new List<Vector2>(path);
        track.SetVerticesDirty();
        trackShadow.SetVerticesDirty();

        for (int i = 0; i < path.Count; i += 5)
        {
            Image dot = LearningUI.AddGlyph(canvasArea, "Guide Dot", LearningUI.CircleSprite, LearningUI.Lighten(shapeColor, 0.2f));
            LearningUI.Place(dot.rectTransform, path[i], new Vector2(14f, 14f));
        }

        // Direction arrow a little after the start.
        int arrowIndex = Mathf.Min(path.Count - 1, 11);
        Vector2 dir = (path[Mathf.Min(path.Count - 1, arrowIndex + 1)] - path[arrowIndex - 1 >= 0 ? arrowIndex - 1 : 0]).normalized;
        Image arrow = LearningUI.AddGlyph(canvasArea, "Arrow", LearningUI.TriangleSprite, LearningUI.Darken(shapeColor, 0.25f));
        LearningUI.Place(arrow.rectTransform, path[arrowIndex], new Vector2(46f, 46f));
        arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);

        tracedLine = AddLine("Traced", 70f, shapeColor);

        startDot = LearningUI.AddGlyph(canvasArea, "Start", LearningUI.CircleSprite, Color.white);
        LearningUI.Place(startDot.rectTransform, path[0], new Vector2(84f, 84f));
        startStar = LearningUI.AddGlyph(startDot.rectTransform, "Star", LearningUI.StarSprite, LearningUI.Bad);
        LearningUI.Stretch(startStar.rectTransform, 6f);
        startDot.gameObject.AddComponent<PulseScale>();

        float margin = (area.x - size - 160f) * .5f;
        Image tag = LearningUI.AddBoard(Root, "Shape name");
        LearningUI.Place(tag.rectTransform, new Vector2(-area.x * .5f + margin * .5f, 0f),
            new Vector2(Mathf.Clamp(margin - 32f, 100f, 394f), 154f));
        var label = LearningUI.AddText(tag.transform, "Name", shape.Name, 68f, LearningUI.Ink);
        LearningUI.Stretch(label.rectTransform, 12f);

        if (Content.handSprite != null)
        {
            Image handImage = LearningUI.AddGlyph(canvasArea, "Hand", Content.handSprite);
            hand = handImage.rectTransform;
            // The pencil tip is at the top left of Hand.png.
            hand.pivot = new Vector2(.005f, .995f);
            Rect spriteRect = Content.handSprite.rect;
            hand.sizeDelta = spriteRect.size * (150f / spriteRect.height);
            hand.anchoredPosition = path[0];
            hand.gameObject.SetActive(!Application.isPlaying);
        }

        // Touch surface on top of everything.
        Image surface = LearningUI.AddImage(Root, "Touch Surface", null, new Color(0f, 0f, 0f, 0f), true);
        LearningUI.Stretch(surface.rectTransform);
        surface.gameObject.AddComponent<TraceSurface>().Owner = this;

        int saved = Application.isPlaying ? Mathf.Clamp(Mathf.RoundToInt(App.Progress.StrokeFraction * (path.Count - 1)), 0, path.Count - 2) : 0;
        trace.Restart(saved > 0 ? saved + 1 : 0);
        startDot.rectTransform.anchoredPosition = path[progress];
        arrow.gameObject.SetActive(progress < arrowIndex);
        done = false;
        touching = false;
        idleTime = 2.2f;
        UpdateTraced();
    }

    private UILine AddLine(string name, float thickness, Color color)
    {
        RectTransform rt = LearningUI.NewRect(name, canvasArea);
        LearningUI.Stretch(rt);
        UILine line = rt.gameObject.AddComponent<UILine>();
        line.thickness = thickness;
        line.color = color;
        line.raycastTarget = false;
        return line;
    }

    public void OnTouch(PointerEventData eventData, bool down)
    {
        if (done || App.IsCelebrating || (touching && pointerId != eventData.pointerId)) return;
        Vector2 p = ScreenToLocal(canvasArea, eventData);
        if (down)
        {
            if (!trace.TryBegin(p))
            {
                StartCoroutine(LearningUI.Punch(startDot.transform, .3f, .35f));
                return;
            }

            pointerId = eventData.pointerId;
            touching = true;
            following = true;
            HideHand();
            startStar.color = LearningUI.Good;
            App.SetInstruction("Follow the dots!");
            ShowProgress();
            return;
        }

        if (!touching) return;
        // A finger that slips away can come back to where it stopped without lifting.
        int before = trace.Next;
        if (following || trace.TryBegin(p)) following = trace.MoveTo(p);
        if (trace.Next > before) ShowProgress();
    }

    private void ShowProgress()
    {
        startDot.rectTransform.anchoredPosition = path[progress];
        UpdateTraced();
        if (trace.IsComplete) StartCoroutine(Complete());
    }

    public void OnRelease(PointerEventData data)
    {
        if (!touching || data.pointerId != pointerId) return;
        OnTouch(data, false);
        touching = false;
        idleTime = 0f;
        if (done) return;
        startDot.rectTransform.anchoredPosition = path[progress];
        startStar.color = LearningUI.Bad;
        App.SetInstruction("Start at the red star!");
        SaveStroke();
    }

    private void OnDisable() => SaveStroke();

    private void SaveStroke()
    {
        if (Application.isPlaying && !done && path.Count > 1 && progress > 0)
            App.Progress.SaveStroke((float)progress / (path.Count - 1));
    }

    private void UpdateTraced()
    {
        tracedLine.points.Clear();
        for (int i = 0; i <= progress && i < path.Count; i++) tracedLine.points.Add(path[i]);
        tracedLine.SetVerticesDirty();
    }

    private IEnumerator Complete()
    {
        done = true;
        startDot.gameObject.SetActive(false);
        App.Progress.FinishShape(shapeIndex, shapes.Count);
        HideHand();
        UpdateTraced();
        App.PlaySfx(Content.correctClip != null ? Content.correctClip : Content.popClip);

        if (shape.Closed)
        {
            RectTransform fillRect = LearningUI.NewRect("Fill", canvasArea);
            LearningUI.Stretch(fillRect);
            fillRect.SetSiblingIndex(tracedLine.transform.GetSiblingIndex());
            LearningPolygonGraphic fill = fillRect.gameObject.AddComponent<LearningPolygonGraphic>();
            fill.color = LearningUI.Lighten(shapeColor, 0.25f);
            fill.raycastTarget = false;
            fill.SetPoints(path);
            fillRect.localScale = Vector3.one * 0.6f;
            StartCoroutine(LearningUI.ScaleTo(fillRect, Vector3.one, 0.4f, true));
        }
        else
        {
            StartCoroutine(LearningUI.Punch(canvasArea, 0.08f, 0.4f));
        }

        for (int i = 0; i < 4; i++)
        {
            App.Sparkle(canvasArea, path[(path.Count - 1) * i / 4], LearningUI.PaletteColor(i));
            yield return new WaitForSecondsRealtime(0.1f);
        }

        yield return new WaitForSecondsRealtime(0.5f);
        Round++;
        Win(3, NextShape, shape.Name + "!");
    }

    private IEnumerator HandHint()
    {
        if (hand == null) yield break;
        hand.gameObject.SetActive(true);
        float cursor = progress;
        hand.anchoredPosition = path[progress];
        yield return new WaitForSecondsRealtime(.25f);
        while (cursor < path.Count - 1)
        {
            cursor = Mathf.Min(path.Count - 1, cursor + Time.unscaledDeltaTime * 280f / Spacing);
            int segment = Mathf.Min(path.Count - 2, Mathf.FloorToInt(cursor));
            hand.anchoredPosition = Vector2.Lerp(path[segment], path[segment + 1], cursor - segment);
            yield return null;
        }

        yield return new WaitForSecondsRealtime(.3f);
        hand.gameObject.SetActive(false);
        hintRoutine = null;
        idleTime = 0f;
    }

    private void HideHand()
    {
        if (hintRoutine != null)
        {
            StopCoroutine(hintRoutine);
            hintRoutine = null;
        }

        if (hand != null) hand.gameObject.SetActive(false);
    }

}

/// <summary>Invisible full-area target that forwards touches to the shape tracing game.</summary>
public class TraceSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public ShapeTracingGame Owner;

    public void OnPointerDown(PointerEventData eventData)
    {
        eventData.useDragThreshold = false;
        Owner?.OnTouch(eventData, true);
    }
    public void OnDrag(PointerEventData eventData) => Owner?.OnTouch(eventData, false);
    public void OnPointerUp(PointerEventData eventData) => Owner?.OnRelease(eventData);
}

/// <summary>Breathing scale used for "start here" markers.</summary>
public class PulseScale : MonoBehaviour
{
    public float amount = 0.12f;
    public float speed = 4f;

    private void Update()
    {
        transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * speed) * amount);
    }
}

/// <summary>Filled polygon (fan from the centroid). Good for convex and star-like closed shapes.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class LearningPolygonGraphic : MaskableGraphic
{
    private readonly List<Vector2> points = new List<Vector2>();

    public void SetPoints(IList<Vector2> source)
    {
        points.Clear();
        points.AddRange(source);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (points.Count < 3) return;
        Vector2 center = Vector2.zero;
        foreach (Vector2 p in points) center += p;
        center /= points.Count;

        UIVertex v = UIVertex.simpleVert;
        v.color = color;
        v.position = center;
        vh.AddVert(v);
        for (int i = 0; i < points.Count; i++)
        {
            v.position = points[i];
            vh.AddVert(v);
        }

        for (int i = 0; i < points.Count; i++)
        {
            int a = 1 + i;
            int b = 1 + (i + 1) % points.Count;
            vh.AddTriangle(0, a, b);
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Shape tracing: follow a thick track (line, circle, square, star, heart...) from the green start dot.
/// Uses the same UILine graphic as letter tracing for the track and the child's stroke, and the same idea as
/// PenDrawer's guided strokes: progress only moves forward along the path while the finger stays near it.
/// </summary>
public class ShapeTracingGame : LearningMiniGame
{
    private const string ShapeIndexKey = "learning_games_shape_index";
    private const float Spacing = 10f;

    private struct ShapeDef
    {
        public string Name;
        public bool Closed;
        public List<Vector2> Points; // normalized -1..1

        public ShapeDef(string name, bool closed, List<Vector2> points)
        {
            Name = name;
            Closed = closed;
            Points = points;
        }
    }

    private List<ShapeDef> shapes;
    private ShapeDef shape;
    private List<Vector2> path = new List<Vector2>();
    private UILine tracedLine;
    private RectTransform canvasArea;
    private RectTransform hand;
    private Image startDot;
    private Color shapeColor;
    private int progress;
    private bool touching;
    private bool done;
    private float idleTime;
    private Coroutine hintRoutine;
    private float tolerance;

    protected override void OnBegin()
    {
        shapes = BuildShapes();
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
        int index = PlayerPrefs.GetInt(ShapeIndexKey, 0);
        if (index < 0 || index >= shapes.Count) index = 0;
        PlayerPrefs.SetInt(ShapeIndexKey, (index + 1) % shapes.Count);
        shape = shapes[index];
        shapeColor = LearningUI.PaletteColor(index);
        App.SetInstruction("Trace the " + shape.Name.ToLowerInvariant() + " from the green dot!");

        Vector2 area = AreaSize;
        float size = Mathf.Min(area.y * 0.8f, area.x * 0.6f, 680f);
        tolerance = Mathf.Max(60f, size * 0.1f);

        // Paper
        Image paper = LearningUI.AddPanel(Root, "Paper", new Color(1f, 1f, 1f, 0.9f));
        LearningUI.Place(paper.rectTransform, new Vector2(0f, -10f), new Vector2(size + 160f, size + 110f));

        canvasArea = LearningUI.NewRect("Shape", Root);
        LearningUI.Place(canvasArea, new Vector2(0f, -10f), new Vector2(size, size));

        // Build a dense path in local units.
        List<Vector2> pts = new List<Vector2>();
        foreach (Vector2 p in shape.Points) pts.Add(p * size * 0.5f);
        if (shape.Closed) pts.Add(pts[0]);
        path = Resample(pts, Spacing);

        // Track shadow, track, dotted guide.
        UILine trackShadow = AddLine("Track Shadow", 128f, new Color(0.25f, 0.12f, 0.45f, 0.12f));
        trackShadow.points = new List<Vector2>(path);
        UILine track = AddLine("Track", 112f, LearningUI.Lighten(shapeColor, 0.75f));
        track.points = new List<Vector2>(path);
        track.SetVerticesDirty();
        trackShadow.SetVerticesDirty();

        for (int i = 0; i < path.Count; i += 4)
        {
            Image dot = LearningUI.AddGlyph(canvasArea, "Guide Dot", LearningUI.CircleSprite, LearningUI.Lighten(shapeColor, 0.2f));
            LearningUI.Place(dot.rectTransform, path[i], new Vector2(14f, 14f));
        }

        // Direction arrow a little after the start.
        int arrowIndex = Mathf.Min(path.Count - 1, 9);
        Vector2 dir = (path[Mathf.Min(path.Count - 1, arrowIndex + 1)] - path[arrowIndex - 1 >= 0 ? arrowIndex - 1 : 0]).normalized;
        Image arrow = LearningUI.AddGlyph(canvasArea, "Arrow", LearningUI.TriangleSprite, LearningUI.Darken(shapeColor, 0.25f));
        LearningUI.Place(arrow.rectTransform, path[arrowIndex], new Vector2(46f, 46f));
        arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);

        tracedLine = AddLine("Traced", 70f, shapeColor);

        startDot = LearningUI.AddGlyph(canvasArea, "Start", LearningUI.CircleSprite, LearningUI.Good);
        LearningUI.Place(startDot.rectTransform, path[0], new Vector2(84f, 84f));
        Image startStar = LearningUI.AddGlyph(startDot.rectTransform, "Star", LearningUI.StarSprite, Color.white);
        LearningUI.Stretch(startStar.rectTransform, 18f);
        startDot.gameObject.AddComponent<PulseScale>();

        // Name tag under the paper.
        TextMeshProUGUI label = LearningUI.AddText(Root, "Name", shape.Name, 64f, Color.white);
        LearningUI.Place(label.rectTransform, new Vector2(-size * 0.5f - 210f, 0f), new Vector2(300f, 120f));
        LearningUI.AddOutline(label);

        if (Content.handSprite != null)
        {
            Image handImage = LearningUI.AddGlyph(canvasArea, "Hand", Content.handSprite);
            hand = handImage.rectTransform;
            hand.pivot = new Vector2(0.3f, 0.9f);
            hand.sizeDelta = new Vector2(150f, 150f);
            hand.gameObject.SetActive(false);
        }

        // Touch surface on top of everything.
        Image surface = LearningUI.AddImage(Root, "Touch Surface", null, new Color(0f, 0f, 0f, 0f), true);
        LearningUI.Stretch(surface.rectTransform);
        surface.gameObject.AddComponent<TraceSurface>().Owner = this;

        progress = 0;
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
        if (done || App.IsCelebrating) return;
        Vector2 p = ScreenToLocal(canvasArea, eventData);
        if (down)
        {
            // Must start (or resume) near where the trace currently ends.
            if (Vector2.Distance(p, path[progress]) > tolerance * 1.3f)
            {
                if (startDot != null) StartCoroutine(LearningUI.Punch(startDot.transform, 0.3f, 0.35f));
                return;
            }

            touching = true;
            HideHand();
        }

        if (!touching) return;
        idleTime = 0f;

        int lookAhead = Mathf.CeilToInt(130f / Spacing);
        int best = -1;
        int last = Mathf.Min(path.Count - 1, progress + lookAhead);
        for (int i = progress; i <= last; i++)
        {
            if (Vector2.Distance(p, path[i]) <= tolerance) best = i;
        }

        if (best > progress)
        {
            progress = best;
            UpdateTraced();
            if (progress >= path.Count - 2) StartCoroutine(Complete());
        }
    }

    public void OnRelease()
    {
        touching = false;
        idleTime = 0f;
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
        HideHand();
        progress = path.Count - 1;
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
        int end = Mathf.Min(path.Count - 1, progress + Mathf.Max(20, path.Count / 4));
        for (int i = progress; i <= end && !touching && !done; i++)
        {
            hand.anchoredPosition = path[i];
            yield return new WaitForSecondsRealtime(0.025f);
        }

        yield return new WaitForSecondsRealtime(0.3f);
        HideHand();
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

    private static List<Vector2> Resample(List<Vector2> pts, float spacing)
    {
        List<Vector2> result = new List<Vector2> { pts[0] };
        float carry = 0f;
        for (int i = 1; i < pts.Count; i++)
        {
            Vector2 a = pts[i - 1];
            Vector2 b = pts[i];
            float len = Vector2.Distance(a, b);
            float d = spacing - carry;
            while (d <= len)
            {
                result.Add(Vector2.Lerp(a, b, d / len));
                d += spacing;
            }

            carry = len - (d - spacing);
        }

        if ((result[result.Count - 1] - pts[pts.Count - 1]).sqrMagnitude > 1f) result.Add(pts[pts.Count - 1]);
        return result;
    }

    private static List<ShapeDef> BuildShapes()
    {
        List<ShapeDef> list = new List<ShapeDef>();
        list.Add(new ShapeDef("Line", false, new List<Vector2> { new Vector2(-0.85f, 0f), new Vector2(0.85f, 0f) }));
        list.Add(new ShapeDef("Standing Line", false, new List<Vector2> { new Vector2(0f, 0.85f), new Vector2(0f, -0.85f) }));
        list.Add(new ShapeDef("Circle", true, Ellipse(0.8f, 0.8f, 72)));
        list.Add(new ShapeDef("Square", true, new List<Vector2> { new Vector2(-0.75f, 0.75f), new Vector2(-0.75f, -0.75f), new Vector2(0.75f, -0.75f), new Vector2(0.75f, 0.75f) }));
        list.Add(new ShapeDef("Triangle", true, new List<Vector2> { new Vector2(0f, 0.85f), new Vector2(-0.85f, -0.7f), new Vector2(0.85f, -0.7f) }));
        list.Add(new ShapeDef("Zigzag", false, new List<Vector2> { new Vector2(-0.9f, -0.35f), new Vector2(-0.45f, 0.4f), new Vector2(0f, -0.35f), new Vector2(0.45f, 0.4f), new Vector2(0.9f, -0.35f) }));
        list.Add(new ShapeDef("Rectangle", true, new List<Vector2> { new Vector2(-0.9f, 0.5f), new Vector2(-0.9f, -0.5f), new Vector2(0.9f, -0.5f), new Vector2(0.9f, 0.5f) }));
        list.Add(new ShapeDef("Wave", false, Wave()));
        list.Add(new ShapeDef("Diamond", true, new List<Vector2> { new Vector2(0f, 0.9f), new Vector2(-0.65f, 0f), new Vector2(0f, -0.9f), new Vector2(0.65f, 0f) }));
        list.Add(new ShapeDef("Oval", true, Ellipse(0.9f, 0.55f, 72)));
        list.Add(new ShapeDef("Heart", true, Heart()));
        list.Add(new ShapeDef("Star", true, new List<Vector2>(LearningUI.StarPoints(5, 0.9f, 0.4f))));
        list.Add(new ShapeDef("Spiral", false, Spiral()));
        return list;
    }

    private static List<Vector2> Ellipse(float rx, float ry, int steps)
    {
        // Starts at the top and goes counter-clockwise, the way children are taught to draw circles.
        List<Vector2> pts = new List<Vector2>();
        for (int i = 0; i < steps; i++)
        {
            float a = Mathf.PI * 0.5f + i * Mathf.PI * 2f / steps;
            pts.Add(new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry));
        }

        return pts;
    }

    private static List<Vector2> Wave()
    {
        List<Vector2> pts = new List<Vector2>();
        for (int i = 0; i <= 60; i++)
        {
            float t = i / 60f;
            pts.Add(new Vector2(Mathf.Lerp(-0.9f, 0.9f, t), Mathf.Sin(t * Mathf.PI * 3f) * 0.35f));
        }

        return pts;
    }

    private static List<Vector2> Heart()
    {
        List<Vector2> pts = new List<Vector2>();
        for (int i = 0; i < 80; i++)
        {
            float t = i * Mathf.PI * 2f / 80f;
            float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
            float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
            pts.Add(new Vector2(-x / 17.5f, (y + 2.5f) / 17.5f));
        }

        return pts;
    }

    private static List<Vector2> Spiral()
    {
        List<Vector2> pts = new List<Vector2>();
        for (int i = 0; i <= 90; i++)
        {
            float t = i / 90f;
            float a = Mathf.PI * 0.5f + t * Mathf.PI * 4.2f;
            float r = 0.1f + t * 0.75f;
            pts.Add(new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r));
        }

        return pts;
    }
}

/// <summary>Invisible full-area target that forwards touches to the shape tracing game.</summary>
public class TraceSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public ShapeTracingGame Owner;

    public void OnPointerDown(PointerEventData eventData) => Owner?.OnTouch(eventData, true);
    public void OnDrag(PointerEventData eventData) => Owner?.OnTouch(eventData, false);
    public void OnPointerUp(PointerEventData eventData) => Owner?.OnRelease();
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

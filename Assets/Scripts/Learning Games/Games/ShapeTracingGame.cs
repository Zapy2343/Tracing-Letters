using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Shape tracing: follow a thick track from the red start star.
/// Uses the same UILine graphic as letter tracing for the track and the child's stroke, and the same idea as
/// PenDrawer's guided strokes: progress only moves forward along the path while the finger stays near it.
/// </summary>
public class ShapeTracingGame : LearningMiniGame
{
    private const string ShapeIndexKey = "learning_games_shape_index";
    private const string StrokeKey = ShapeIndexKey + "_stroke";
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
    private int shapeIndex;
    private List<Vector2> path = new List<Vector2>();
    private UILine tracedLine;
    private RectTransform canvasArea;
    private RectTransform hand;
    private Image startDot;
    private Image startStar;
    private Color shapeColor;
    private int progress;
    private bool touching;
    private int pointerId;
    private Vector2 lastTouch;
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
        shapeIndex = Application.isPlaying ? PlayerPrefs.GetInt(ShapeIndexKey, 0) : App.PreviewVariant;
        if (shapeIndex < 0 || shapeIndex >= shapes.Count) shapeIndex = 0;
        shape = shapes[shapeIndex];
        shapeColor = LearningUI.PaletteColor(shapeIndex);
        App.SetInstruction("Start at the red star!");

        Vector2 area = AreaSize;
        float size = Mathf.Min(area.y * 0.8f, area.x * 0.6f, 680f);
        tolerance = Mathf.Max(60f, size * 0.1f);

        // Paper
        Image paper = LearningUI.AddBoard(Root, "Paper");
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

        progress = Application.isPlaying ? Mathf.Clamp(Mathf.RoundToInt(PlayerPrefs.GetFloat(StrokeKey, 0f) * (path.Count - 1)), 0, path.Count - 2) : 0;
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
            if (Vector2.Distance(p, path[progress]) > tolerance * 1.3f)
            {
                StartCoroutine(LearningUI.Punch(startDot.transform, .3f, .35f));
                return;
            }

            pointerId = eventData.pointerId;
            touching = true;
            lastTouch = p;
            HideHand();
            startStar.color = LearningUI.Good;
            App.SetInstruction("Follow the dots!");
            return;
        }

        if (!touching) return;
        int next = Advance(path, progress, lastTouch, p, tolerance);
        lastTouch = p;
        if (next <= progress) return;
        progress = next;
        startDot.rectTransform.anchoredPosition = path[progress];
        UpdateTraced();
        if (progress == path.Count - 1) StartCoroutine(Complete());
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
            PlayerPrefs.SetFloat(StrokeKey, (float)progress / (path.Count - 1));
    }

    // Sample fast drags between events. Distance to the track is a tolerance,
    // never a license to paint the entire radius ahead of the finger.
    private static int Advance(List<Vector2> path, int progress, Vector2 previous, Vector2 p, float tolerance)
    {
        float distance = Vector2.Distance(previous, p);
        if (distance < .001f) return progress;
        int steps = Mathf.CeilToInt(distance / Spacing);
        for (int step = 1; step <= steps; step++)
        {
            Vector2 sample = Vector2.Lerp(previous, p, step / (float)steps);
            float nearest = (path[progress] - sample).sqrMagnitude;
            if (nearest > (tolerance + Spacing) * (tolerance + Spacing)) continue;
            // A quick turn can cut across a star tip between two input frames.
            // Only consider a contiguous run of nearby samples around that bend.
            int last = Mathf.Min(path.Count - 1, progress + 12);
            int best = progress;
            for (int i = progress + 1; i <= last; i++)
            {
                float d = (path[i] - sample).sqrMagnitude;
                if (d > tolerance * tolerance) break;
                if (d >= nearest) continue;
                if (i == path.Count - 1 && d > 24f * 24f) continue;
                nearest = d;
                best = i;
            }
            progress = best;
            if (progress >= path.Count - 3 && Vector2.Distance(sample, path[path.Count - 1]) <= 18f)
                return path.Count - 1;
        }
        return progress;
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
        PlayerPrefs.DeleteKey(StrokeKey);
        PlayerPrefs.SetInt(ShapeIndexKey, (shapeIndex + 1) % shapes.Count);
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

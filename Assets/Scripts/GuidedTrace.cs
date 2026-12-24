using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>How forgiving a guided stroke is, in the local units of its artwork.</summary>
public struct TraceTolerance
{
    /// <summary>How far from the start, or from where the child stopped, a touch may begin.</summary>
    public float start;
    /// <summary>How far the finger may drift sideways from the route.</summary>
    public float path;
    /// <summary>How far the finger may slip back against the shown direction.</summary>
    public float backtrack;

    // The letter tracing values, tuned on artwork 512 units across.
    public static TraceTolerance ForSize(float size)
    {
        float scale = size / 512f;
        return new TraceTolerance { start = 55f * scale, path = 70f * scale, backtrack = 20f * scale };
    }
}

/// <summary>
/// Progress of one finger along one stroke. Letters, numbers and shapes all use this,
/// so every game accepts the same touches: begin at the start, move in the shown
/// direction, and pick up from where the last touch stopped.
/// </summary>
public sealed class GuidedTrace
{
    // A child rarely lands exactly on the point where they lifted. The allowance stays a
    // small part of the stroke, so a short one cannot be entered from its far end.
    private const float ResumeAhead = 40f;
    private const float ResumeAheadShare = 0.2f;

    private readonly StrokeGuide guide;
    private int next;
    private float length;

    public GuidedTrace(Func<Vector2, bool> isOnInk)
    {
        guide = new StrokeGuide(isOnInk);
    }

    public List<Vector2> Route { get; } = new List<Vector2>();
    public TraceTolerance Tolerance { get; set; }
    public Vector2 LastPoint { get; private set; }

    /// <summary>Number of route points already passed.</summary>
    public int Next => next;
    public bool IsComplete => Route.Count > 0 && next >= Route.Count;
    public float Progress => Route.Count > 0 ? (float)next / Route.Count : 0f;

    public void Clear()
    {
        Route.Clear();
        next = 0;
    }

    public void Restart(int passedPoints = 0)
    {
        next = Mathf.Clamp(passedPoints, 0, Route.Count);
    }

    /// <summary>Accepts a touch at the start of the stroke, or beside the point where tracing stopped.</summary>
    public bool TryBegin(Vector2 point)
    {
        if (Route.Count < 2 || IsComplete) return false;
        int resume = Mathf.Max(0, next - 1);
        float distance = Vector2.Distance(point, Route[resume]);
        if (distance > Tolerance.start) return false;

        // Find the place on the route the finger is really beside.
        int nearest = resume;
        float ahead = 0f;
        float nearestAhead = 0f;
        for (int i = resume + 1; i < Route.Count; i++)
        {
            ahead += Vector2.Distance(Route[i - 1], Route[i]);
            if (ahead > Tolerance.start) break;
            float candidate = Vector2.Distance(point, Route[i]);
            if (candidate >= distance) continue;
            distance = candidate;
            nearest = i;
            nearestAhead = ahead;
        }

        // Entering further along would let a backwards stroke count.
        bool onlyEndLeft = next > 0 && StrokeGuide.IsOnFinalApproach(Route, next);
        if (!onlyEndLeft && nearestAhead > Mathf.Min(ResumeAhead, length * ResumeAheadShare)) return false;

        next = Mathf.Max(next, nearest + 1);
        LastPoint = point;
        return true;
    }

    /// <summary>
    /// Follows the finger from the last accepted point. Returns false once it leaves the
    /// route or turns back. Progress made before that is kept.
    /// </summary>
    public bool MoveTo(Vector2 point)
    {
        Vector2 from = LastPoint;
        int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, point) / StrokeGuide.GuideSpacing));
        for (int i = 1; i <= samples && !IsComplete; i++)
        {
            Vector2 sample = Vector2.Lerp(from, point, (float)i / samples);
            int probe = next;
            if (!guide.FollowGuide(sample, Route, Tolerance.path, Tolerance.backtrack, ref probe)) return false;
            next = probe;
            LastPoint = sample;
        }
        return true;
    }

    /// <summary>Replaces the route with evenly spaced points along the given line.</summary>
    public void SetRoute(IReadOnlyList<Vector2> points)
    {
        var spaced = new List<Vector2>();
        AppendSpaced(points, spaced);
        Route.Clear();
        Route.AddRange(spaced);
        next = 0;
        length = 0f;
        for (int i = 1; i < Route.Count; i++) length += Vector2.Distance(Route[i - 1], Route[i]);
    }

    private static void AppendSpaced(IReadOnlyList<Vector2> points, List<Vector2> output)
    {
        if (points.Count == 0) return;
        output.Add(points[0]);
        for (int i = 1; i < points.Count; i++)
        {
            int divisions = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(points[i - 1], points[i]) / StrokeGuide.GuideSpacing));
            for (int j = 1; j <= divisions; j++)
                output.Add(Vector2.Lerp(points[i - 1], points[i], (float)j / divisions));
        }
    }
}

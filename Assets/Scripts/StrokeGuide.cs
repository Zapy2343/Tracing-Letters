using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Ordered checkpoints and endpoint tolerance in local letter coordinates.</summary>
public sealed class StrokeGuide
{
    public const float GuideSpacing = 8f;
    private const float CornerLookahead = GuideSpacing * 12f;
    private readonly Func<Vector2, bool> isOnInk;

    public StrokeGuide(Func<Vector2, bool> isOnInk)
    {
        this.isOnInk = isOnInk ?? throw new ArgumentNullException(nameof(isOnInk));
    }

    public bool FollowGuide(Vector2 point, List<Vector2> guide, float tolerance, float backtrack, ref int next)
    {
        int last = guide.Count - 1;
        float distance = next == 0 ? float.PositiveInfinity : Vector2.Distance(point, guide[next - 1]);
        int reached = next;
        float lookahead = 0f;
        // Search a short distance along the route. Uneven spacing or a slight
        // sideways wobble can put the nearest checkpoint beyond its neighbor.
        // Look further only when the finger is clearly closer to that later part, as
        // when a quick finger cuts a corner. Retraced ink is no closer, so it is not skipped.
        for (int i = next; i < last; i++)
        {
            if (i > 0) lookahead += Vector2.Distance(guide[i - 1], guide[i]);
            if (lookahead > CornerLookahead) break;
            float candidate = Vector2.Distance(point, guide[i]);
            bool near = lookahead <= GuideSpacing * 3f;
            if (!near && candidate > tolerance) break;
            if (candidate > tolerance || candidate > (near ? distance : distance - GuideSpacing)) continue;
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

    public bool IsAtGuideEnd(Vector2 point, List<Vector2> guide, float tolerance)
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
               (sideways <= tolerance && isOnInk(point));
    }

    public static bool IsOnFinalApproach(List<Vector2> guide, int next)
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
}

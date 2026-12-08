using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public class UILine : MaskableGraphic
{
    public List<Vector2> points = new List<Vector2>();
    public float thickness = 10f;

    [Tooltip("If true, the last point ends flat instead of with a round cap, and bends are filled without round joints, so the line never reaches past its last point.")]
    public bool flatLeadingEnd = false;

    public void AddPoint(Vector2 point)
    {
        points.Add(point);
        SetVerticesDirty();
    }

    public void ClearPoints()
    {
        points.Clear();
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        if (points == null || points.Count == 0) return;

        float halfThickness = thickness * 0.5f;

        // If only 1 point, draw a circle dot
        if (points.Count == 1)
        {
            AddCircle(vh, points[0], halfThickness);
            return;
        }

        int indexOffset = 0;

        // Draw line quads between consecutive points
        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector2 start = points[i];
            Vector2 end = points[i + 1];

            Vector2 dir = (end - start).normalized;
            if (dir == Vector2.zero) dir = Vector2.right;

            Vector2 normal = new Vector2(-dir.y, dir.x) * halfThickness;

            UIVertex v0 = CreateVertex(start + normal);
            UIVertex v1 = CreateVertex(start - normal);
            UIVertex v2 = CreateVertex(end - normal);
            UIVertex v3 = CreateVertex(end + normal);

            vh.AddVert(v0);
            vh.AddVert(v1);
            vh.AddVert(v2);
            vh.AddVert(v3);

            vh.AddTriangle(indexOffset + 0, indexOffset + 1, indexOffset + 2);
            vh.AddTriangle(indexOffset + 2, indexOffset + 3, indexOffset + 0);

            indexOffset += 4;
        }

        if (flatLeadingEnd)
        {
            // Round start, flat leading end, and wedge joints that fill only the
            // outside of each bend instead of circles that bulge ahead.
            AddCircle(vh, points[0], halfThickness);
            for (int i = 1; i < points.Count - 1; i++)
            {
                AddJointWedge(vh, points[i - 1], points[i], points[i + 1], halfThickness);
            }
            return;
        }

        // Draw rounded caps & joints at each point
        for (int i = 0; i < points.Count; i++)
        {
            indexOffset = AddCircle(vh, points[i], halfThickness, indexOffset);
        }
    }

    private void AddJointWedge(VertexHelper vh, Vector2 previous, Vector2 joint, Vector2 next, float radius)
    {
        Vector2 inDir = joint - previous;
        Vector2 outDir = next - joint;
        if (inDir.sqrMagnitude <= Mathf.Epsilon || outDir.sqrMagnitude <= Mathf.Epsilon) return;

        Vector2 inNormal = new Vector2(-inDir.y, inDir.x).normalized;
        float angle = Vector2.SignedAngle(inDir, outDir);
        if (Mathf.Abs(angle) < 0.5f) return;

        int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(angle) / 20f));
        for (int side = -1; side <= 1; side += 2)
        {
            int centerIndex = vh.currentVertCount;
            vh.AddVert(CreateVertex(joint));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 normal = Quaternion.Euler(0f, 0f, angle * i / steps) * (inNormal * side);
                vh.AddVert(CreateVertex(joint + normal * radius));
            }
            for (int i = 0; i < steps; i++)
            {
                vh.AddTriangle(centerIndex, centerIndex + 1 + i, centerIndex + 2 + i);
            }
        }
    }

    private int AddCircle(VertexHelper vh, Vector2 center, float radius, int startIndex = 0)
    {
        int segments = 10;
        int centerIndex = vh.currentVertCount;

        vh.AddVert(CreateVertex(center));

        for (int i = 0; i < segments; i++)
        {
            float angle = (i / (float)segments) * Mathf.PI * 2f;
            Vector2 pos = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

            vh.AddVert(CreateVertex(pos));
        }

        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;
            vh.AddTriangle(centerIndex, centerIndex + 1 + i, centerIndex + 1 + next);
        }

        return vh.currentVertCount;
    }

    private UIVertex CreateVertex(Vector2 position)
    {
        UIVertex vertex = UIVertex.simpleVert;
        vertex.color = color;
        vertex.position = position;

        return vertex;
    }
}

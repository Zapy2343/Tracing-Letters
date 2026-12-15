using UnityEngine;
using UnityEngine.UI;

/// <summary>Fit a picture's visible sprite quad, ignoring uneven transparent margins.</summary>
[RequireComponent(typeof(Image))]
[DisallowMultipleComponent]
public sealed class BubblePictureFit : BaseMeshEffect
{
    public override void ModifyMesh(VertexHelper mesh)
    {
        if (!IsActive() || mesh.currentVertCount != 4) return;

        // A simple uGUI Image emits its trimmed corners in bottom-left, top-left,
        // top-right, bottom-right order. Keep the UVs and the original aspect ratio.
        UIVertex vertex = default;
        mesh.PopulateUIVertex(ref vertex, 0);
        Vector2 min = vertex.position;
        mesh.PopulateUIVertex(ref vertex, 2);
        Vector2 max = vertex.position;
        Vector2 size = max - min;
        if (size.x <= 0 || size.y <= 0) return;

        Rect frame = graphic.GetPixelAdjustedRect();
        float scale = Mathf.Min(frame.width / size.x, frame.height / size.y);
        Vector2 center = (min + max) * 0.5f;
        for (int i = 0; i < 4; i++)
        {
            mesh.PopulateUIVertex(ref vertex, i);
            vertex.position = frame.center + ((Vector2)vertex.position - center) * scale;
            mesh.SetUIVertex(vertex, i);
        }
    }
}

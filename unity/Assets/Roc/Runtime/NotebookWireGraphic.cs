using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NotebookWireGraphic : MaskableGraphic
    {
        struct Segment
        {
            public Vector2 start;
            public Vector2 end;
            public Color32 tint;
        }

        readonly List<Segment> lines = new List<Segment>();

        public void ClearLines() => lines.Clear();

        public void AddLine(Vector2 start, Vector2 end, Color tint)
        {
            lines.Add(new Segment { start = start, end = end, tint = tint });
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            foreach (var line in lines)
            {
                var delta = line.end - line.start;
                if (delta.sqrMagnitude < .001f) continue;
                var normal = new Vector2(-delta.y, delta.x).normalized * 2f;
                var offset = vertices.currentVertCount;
                vertices.AddVert(line.start - normal, line.tint, Vector2.zero);
                vertices.AddVert(line.start + normal, line.tint, Vector2.zero);
                vertices.AddVert(line.end + normal, line.tint, Vector2.zero);
                vertices.AddVert(line.end - normal, line.tint, Vector2.zero);
                vertices.AddTriangle(offset, offset + 1, offset + 2);
                vertices.AddTriangle(offset, offset + 2, offset + 3);
            }
        }
    }
}



using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    /// <summary>One separately editable triangular fold of the invitation envelope.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EnvelopeFacet : MaskableGraphic
    {
        public Vector2 cornerA;
        public Vector2 cornerB;
        public Vector2 cornerC;

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            var rect = GetPixelAdjustedRect();
            Add(helper, rect, cornerA);
            Add(helper, rect, cornerB);
            Add(helper, rect, cornerC);
            helper.AddTriangle(0, 1, 2);
        }

        private void Add(VertexHelper helper, Rect rect, Vector2 corner)
        {
            var vertex = UIVertex.simpleVert;
            vertex.color = color;
            vertex.position = new Vector2(rect.xMin + rect.width * corner.x, rect.yMin + rect.height * corner.y);
            helper.AddVert(vertex);
        }
    }
}



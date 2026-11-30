using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    /// <summary>Editable soft beam used to mark a character with an available subject.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class InterviewBeam : MaskableGraphic
    {
        [Range(.05f, 1f)] public float topWidth = .14f;
        [Range(.05f, 1f)] public float baseWidth = .82f;

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            var rect = GetPixelAdjustedRect();
            var fade = new[] { 0f, .54f, 1f, .54f, 0f };
            for (int row = 0; row < 3; row++)
            {
                var t = row * .5f;
                var span = rect.width * Mathf.Lerp(baseWidth, topWidth, t);
                for (int col = 0; col < fade.Length; col++)
                {
                    var vertex = UIVertex.simpleVert;
                    var shade = color;
                    shade.a *= fade[col] * (row == 0 ? .14f : row == 1 ? 1f : .29f);
                    vertex.color = shade;
                    vertex.position = new Vector2(rect.center.x + (col * .25f - .5f) * span, Mathf.Lerp(rect.yMin, rect.yMax, t));
                    helper.AddVert(vertex);
                    if (row == 0 || col == 0) continue;
                    var index = row * fade.Length + col;
                    helper.AddTriangle(index - 6, index - 1, index);
                    helper.AddTriangle(index - 6, index, index - 5);
                }
            }
        }
    }
}



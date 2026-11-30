using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    /// <summary>One Unity UI geometry batch for the 680 report letters, with authored paths in EndingDefinition.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class EndingParticleField : MaskableGraphic
    {
        [SerializeField] private Font glyphFont;
        [SerializeField] private int rasterSize = 42;
        [SerializeField] private bool disableIfNoReport = true;

        private EndingDefinition definition;
        private char[] glyphs;
        private float clock;
        private bool fontDirty;

        public override Texture mainTexture => glyphFont != null && glyphFont.material != null
            ? glyphFont.material.mainTexture : base.mainTexture;

        public void SetFont(Font font) => glyphFont = font;

        public void Configure(EndingDefinition data, string[] report)
        {
            definition = data;
            var answers = (report ?? Array.Empty<string>()).Select(ChooseGlyphs).Where(set => set.Count > 0).ToArray();
            if (answers.Length == 0)
            {
                glyphs = Array.Empty<char>();
                if (disableIfNoReport) SetVerticesDirty();
                return;
            }
            glyphs = new char[definition.particles.Length];
            for (int i = 0; i < glyphs.Length; i++)
            {
                var set = answers[i % answers.Length];
                glyphs[i] = set[i / answers.Length % set.Count];
            }
            glyphFont?.RequestCharactersInTexture(new string(glyphs.Distinct().ToArray()), rasterSize, FontStyle.Normal);
            SetAllDirty();
        }

        private static List<char> ChooseGlyphs(string answer)
        {
            var letters = new List<char>();
            if (string.IsNullOrEmpty(answer)) return letters;
            var sequence = StringInfo.GetTextElementEnumerator(answer);
            while (sequence.MoveNext())
            {
                var text = sequence.GetTextElement();
                if (string.IsNullOrWhiteSpace(text)) continue;
                letters.Add(char.IsSurrogate(text[0]) ? '•' : text[0]);
            }
            return letters;
        }

        public void Repaint(float sourceTime)
        {
            clock = sourceTime < 9.15f ? 1.72f + sourceTime * (9.15f - 1.72f) / 9.15f : sourceTime;
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Font.textureRebuilt += FontRebuilt;
        }

        protected override void OnDisable()
        {
            Font.textureRebuilt -= FontRebuilt;
            fontDirty = false;
            base.OnDisable();
        }

        private void FontRebuilt(Font rebuilt)
        {
            if (rebuilt == glyphFont && isActiveAndEnabled) fontDirty = true;
        }

        private void LateUpdate()
        {
            if (!fontDirty) return;
            fontDirty = false;
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper helper)
        {
            helper.Clear();
            if (definition == null || glyphs == null || glyphFont == null) return;
            var box = GetPixelAdjustedRect();
            for (int i = 0; i < glyphs.Length; i++)
            {
                var p = definition.particles[i];
                if (clock < p.birth || !glyphFont.GetCharacterInfo(glyphs[i], out var metric, rasterSize, FontStyle.Normal)) continue;
                var landed = Mathf.Clamp01((clock - p.gather) / (p.landing - p.gather));
                var smooth = landed + landed * landed - landed * landed * landed;
                var size = Mathf.Lerp(p.size, 7, smooth) / rasterSize;
                var position = clock < p.gather ? Free(p, clock) : Land(p, smooth);
                var x = box.xMin + box.width * position.x / definition.width;
                var y = box.yMax - box.height * position.y / definition.height;
                var turn = (p.tilt + p.turn * Mathf.Sin((clock - p.birth) * .8f + p.phase_x)) * (1 - smooth);
                var angle = Mathf.Round(turn / 2) * 2 * Mathf.Deg2Rad;
                var scaled = size * box.height / definition.height;
                var width = (metric.maxX - metric.minX) * scaled * .5f;
                var height = (metric.maxY - metric.minY) * scaled * .5f;
                var fade = 1 - .98f * EndingDefinition.Ease((clock - 9.35f) / .95f);
                var alpha = p.opacity * fade * EndingDefinition.Ease((clock - p.birth) / .75f);
                var shaded = color;
                shaded.a *= alpha;
                var start = helper.currentVertCount;
                Add(helper, new Vector2(x, y), new Vector2(-width, -height), angle, metric.uvBottomLeft, shaded);
                Add(helper, new Vector2(x, y), new Vector2(-width, height), angle, metric.uvTopLeft, shaded);
                Add(helper, new Vector2(x, y), new Vector2(width, height), angle, metric.uvTopRight, shaded);
                Add(helper, new Vector2(x, y), new Vector2(width, -height), angle, metric.uvBottomRight, shaded);
                helper.AddTriangle(start, start + 1, start + 2);
                helper.AddTriangle(start, start + 2, start + 3);
            }
        }

        private static void Add(VertexHelper helper, Vector2 center, Vector2 offset, float angle, Vector2 uv, Color color)
        {
            float sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            var rotated = new Vector2(offset.x * cos - offset.y * sin, offset.x * sin + offset.y * cos);
            var vertex = UIVertex.simpleVert;
            vertex.color = color;
            vertex.uv0 = uv;
            vertex.position = center + rotated;
            helper.AddVert(vertex);
        }

        private static Vector2 V(float[] pair) => new Vector2(pair[0], pair[1]);

        private static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float u)
        {
            float v = 1 - u;
            return v * v * v * a + 3 * v * v * u * b + 3 * v * u * u * c + u * u * u * d;
        }

        private static Vector2 Free(EndingDefinition.Mote particle, float time)
        {
            var u = Mathf.Clamp01((time - particle.birth) / (particle.gather - particle.birth));
            var origin = Bezier(V(particle.source), V(particle.c1), V(particle.c2), V(particle.anchor), u);
            var elapsed = Mathf.Max(0, time - particle.birth);
            var amount = EndingDefinition.Ease(elapsed / 1.2f);
            origin.x += particle.sway_x * amount * (Mathf.Sin(elapsed * particle.frequency_x + particle.phase_x) - Mathf.Sin(particle.phase_x));
            origin.y += particle.sway_y * amount * (Mathf.Sin(elapsed * particle.frequency_y + particle.phase_y) - Mathf.Sin(particle.phase_y));
            return origin;
        }

        private static Vector2 Land(EndingDefinition.Mote particle, float t)
        {
            var start = Free(particle, particle.gather);
            var velocity = (start - Free(particle, particle.gather - .02f)) / .02f;
            var control = start + velocity * (particle.landing - particle.gather) / 3;
            var target = V(particle.target);
            return Bezier(start, control, target + V(particle.approach), target, t);
        }
    }
}



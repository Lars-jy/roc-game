using System;
using UnityEngine;

namespace Roc
{
    [Serializable]
    public sealed class EndingDefinition
    {
        [Serializable] public sealed class Segment { public string id; public float refStart, refEnd, sourceStart, rate; }
        [Serializable] public sealed class Fade { public float start, end; }
        [Serializable] public class Region { public string name; public float u, v, x, y, w, h; }
        [Serializable] public sealed class Crowd : Region { public float appear, fade; }
        [Serializable] public sealed class FullLayer : Region { public string art; }
        [Serializable] public sealed class Sentence { public string id, text; public Region[] regions; }
        [Serializable] public sealed class Court
        {
            public string id, text;
            public int start, typingStart, typingEnd, holdEnd, end, glyphs;
            public FullLayer full;
            public Region[] patches;
        }
        [Serializable] public sealed class Mote
        {
            public float[] source, target, anchor, c1, c2, approach;
            public float birth, gather, landing, phase_x, phase_y, frequency_x, frequency_y, sway_x, sway_y, size, opacity, tilt, turn;
        }

        public int width, height, fps, crowdStart, crowdEnd, realityStart, sloganStart;
        public float duration;
        public string background, final, credit, atlas, patchAtlas;
        public Fade backlight, finalFade;
        public Segment[] segments;
        public Mote[] particles;
        public Court[] court;
        public FullLayer center;
        public Crowd[] people;
        public Sentence[] reality;
        public Sentence slogan;

        public static EndingDefinition Load(TextAsset asset)
        {
            if (asset == null) throw new InvalidOperationException("Resources/Roc/Data/ending 未导入。");
            return JsonUtility.FromJson<EndingDefinition>(asset.text);
        }

        public float SourceTime(float reference)
        {
            var segment = Array.Find(segments, part => reference < part.refEnd) ?? segments[segments.Length - 1];
            return segment.sourceStart + (Mathf.Clamp(reference, segment.refStart, segment.refEnd) - segment.refStart) * segment.rate;
        }

        public static float Ease(float value)
        {
            var t = Mathf.Clamp01(value);
            return t * t * (3 - 2 * t);
        }
    }
}


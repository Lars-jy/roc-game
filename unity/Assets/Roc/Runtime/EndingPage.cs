using System;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed class EndingPage : RocPage
    {
        [Serializable]
        private sealed class CourtLayer
        {
            public string title;
            public CanvasGroup group;
            public RawImage complete;
            public RawImage[] glyphs;
        }

        [Header("原稿分层和字幕时间线")]
        [SerializeField] private TextAsset timing;
        [SerializeField] private AudioClip score;
        [SerializeField] private RawImage background, center, paintedCrowd, credit;
        [SerializeField] private RawImage[] people;
        [SerializeField] private CanvasGroup crowd, slogan;
        [SerializeField] private CanvasGroup[] facts;
        [SerializeField] private CourtLayer[] verdicts;
        [SerializeField] private EndingParticleField fallingLetters;
        [SerializeField] private Image blackout;
        [SerializeField] private AudioSource soundtrack;
        [SerializeField] private float introRate = .9f;
        [SerializeField] private float volume = .6f;
        [SerializeField] private float fadeSeconds = 3f;

        private EndingDefinition data;
        private float elapsed;
        private float lightCue;
        private bool running, paused;
        private int previousFrame = -1;
        private int verdict = -1;
        private int visibleGlyphs = -1;

        public void BuildLayout()
        {
            timing = Resources.Load<TextAsset>("Roc/Data/ending");
            score = RocUi.Audio("ending-demo/reference-audio");
            var edit = EndingDefinition.Load(timing);
            soundtrack = gameObject.AddComponent<AudioSource>();
            soundtrack.playOnAwake = false;
            soundtrack.spatialBlend = 0;
            soundtrack.clip = score;
            StoryLayout.Panel(transform, "黑色底幕", Color.black, 0, 0, 1600, 900);
            background = StoryLayout.Raw(transform, "原稿会场背景", Texture(edit.background), 0, 0, 1600, 900);
            fallingLetters = StoryLayout.Rect(transform, "报告文字散落轨迹", 0, 0, 1600, 900).gameObject.AddComponent<EndingParticleField>();
            fallingLetters.SetFont(RocUi.Font);
            fallingLetters.color = new Color32(249, 247, 241, 255);
            fallingLetters.raycastTarget = false;
            center = Full(transform, edit, edit.center);

            crowd = StoryLayout.Rect(transform, "全体原稿人影与站位", 0, 0, 1600, 900).gameObject.AddComponent<CanvasGroup>();
            var sprites = Texture("crowd-atlas");
            people = new RawImage[edit.people.Length];
            for (int i = 0; i < people.Length; i++) people[i] = Slice(crowd.transform, edit, sprites, edit.people[i]);
            paintedCrowd = StoryLayout.Raw(crowd.transform, "合成画幅 · 人群全部出现", Texture(edit.final), 0, 0, 1600, 900);

            verdicts = new CourtLayer[edit.court.Length];
            var glyphAtlas = Texture(edit.patchAtlas);
            for (int i = 0; i < verdicts.Length; i++)
            {
                var line = edit.court[i];
                var root = StoryLayout.Rect(transform, "判决词 · " + line.id, 0, 0, 1600, 900).gameObject.AddComponent<CanvasGroup>();
                var complete = Full(root.transform, edit, line.full);
                var glyphs = new RawImage[line.patches.Length];
                for (int j = 0; j < glyphs.Length; j++) glyphs[j] = Slice(root.transform, edit, glyphAtlas, line.patches[j]);
                verdicts[i] = new CourtLayer { title = line.text, group = root, complete = complete, glyphs = glyphs };
            }

            var letterAtlas = Texture(edit.atlas);
            facts = new CanvasGroup[edit.reality.Length];
            for (int i = 0; i < facts.Length; i++) facts[i] = Sentence(transform, edit, letterAtlas, edit.reality[i]);
            credit = StoryLayout.Raw(transform, "信息来源", Texture(edit.credit), 0, 0, 1600, 900);
            slogan = Sentence(transform, edit, letterAtlas, edit.slogan);
            blackout = StoryLayout.Panel(transform, "淡入淡出黑幕", new Color32(0, 0, 0, 0), 0, 0, 1600, 900);
            blackout.raycastTarget = true;
        }

        private static Texture2D Texture(string art) => StoryLayout.Texture("ending-demo/" + art);

        private static RawImage Image(Transform parent, EndingDefinition edit, string name, Texture2D texture, EndingDefinition.Region region)
        {
            return StoryLayout.Raw(parent, name, texture, region.x * 1600 / edit.width, region.y * 900 / edit.height,
                region.w * 1600 / edit.width, region.h * 900 / edit.height);
        }

        private static RawImage Full(Transform parent, EndingDefinition edit, EndingDefinition.FullLayer layer) =>
            Image(parent, edit, layer.name, StoryLayout.Texture(layer.art), layer);

        private static RawImage Slice(Transform parent, EndingDefinition edit, Texture2D atlas, EndingDefinition.Region region)
        {
            var image = Image(parent, edit, region.name, atlas, region);
            if (atlas != null)
                image.uvRect = new Rect(region.u / atlas.width, 1 - (region.v + region.h) / atlas.height, region.w / atlas.width, region.h / atlas.height);
            return image;
        }

        private static CanvasGroup Sentence(Transform parent, EndingDefinition edit, Texture2D atlas, EndingDefinition.Sentence copy)
        {
            var root = StoryLayout.Rect(parent, copy.id + " · 字符", 0, 0, 1600, 900).gameObject.AddComponent<CanvasGroup>();
            foreach (var glyph in copy.regions) Slice(root.transform, edit, atlas, glyph);
            return root;
        }

        public override void Shown()
        {
            if (data == null) data = EndingDefinition.Load(timing);
            var cue = Array.Find(data.segments, segment => segment.id == "backlight-a");
            lightCue = cue?.refStart ?? 11.35f;
            elapsed = 0;
            running = true;
            paused = false;
            previousFrame = -1;
            verdict = -1;
            visibleGlyphs = -1;
            fallingLetters.Configure(data, Game.State.report);
            foreach (var page in verdicts)
            {
                page.group.gameObject.SetActive(false);
                page.complete.gameObject.SetActive(false);
                foreach (var glyph in page.glyphs) glyph.gameObject.SetActive(false);
            }
            SetStage(0, true, true);
            crowd.gameObject.SetActive(false);
            foreach (var item in facts) item.gameObject.SetActive(false);
            slogan.gameObject.SetActive(false);
            credit.gameObject.SetActive(false);
            if (score != null)
            {
                soundtrack.clip = score;
                soundtrack.mute = Game.Muted;
                soundtrack.pitch = introRate;
                soundtrack.volume = 0f;
                soundtrack.Play();
            }
            Render(0);
        }

        public override void Hidden()
        {
            running = false;
            if (soundtrack != null) soundtrack.Stop();
        }

        private void OnApplicationPause(bool pause)
        {
            if (!running || soundtrack == null) return;
            paused = pause;
            if (pause) soundtrack.Pause();
            else soundtrack.UnPause();
        }

        private void Update()
        {
            if (!running || paused) return;
            float rate = elapsed < lightCue ? introRate : 1f;
            var next = elapsed + Time.unscaledDeltaTime * rate;
            if (score != null && soundtrack.isPlaying)
            {
                soundtrack.mute = Game.Muted;
                soundtrack.pitch = rate;
                float musicScale = Game.Muted || Game.Settings.music <= 0f ? 0f : Mathf.Lerp(.35f, 1f, Game.Settings.music);
                soundtrack.volume = volume * musicScale * EndingDefinition.Ease(elapsed / Mathf.Max(.01f, fadeSeconds * introRate));
                // A monotonic clock smooths small driver/codec clock steps without changing authored cues.
                if (soundtrack.time > 0 && Mathf.Abs(soundtrack.time - next) > .22f)
                    next = Mathf.Max(elapsed, soundtrack.time);
            }
            elapsed = next;
            Render(Mathf.Min(data.duration, elapsed));
            if (elapsed >= data.duration)
            {
                running = false;
                Game.State.authorUnlocked = true;
                Game.Persist();
                Game.Go("Menu");
            }
        }

        private void Render(float reference)
        {
            float source = data.SourceTime(reference);
            int frame = Mathf.FloorToInt(source * data.fps);
            float light = data.backlight == null ? EndingDefinition.Ease((source - 11.5f) / 1.1f) :
                EndingDefinition.Ease((reference - data.backlight.start) / (data.backlight.end - data.backlight.start));
            if (data.finalFade != null)
                StoryLayout.Alpha(blackout, Mathf.InverseLerp(data.finalFade.start, data.finalFade.end, reference));
            if (frame == previousFrame && source >= 10.3f && source >= 12.6f) return;
            previousFrame = frame;
            var showParticles = source < 10.3f;
            bool showStage = frame < data.crowdEnd;
            bool showCrowd = frame >= data.crowdStart && showStage;
            SetStage(light, showStage, showParticles);
            if (showParticles)
            {
                fallingLetters.Repaint(source);
                StoryLayout.Alpha(center, .34f * EndingDefinition.Ease((source - 9f) / 1.3f));
            }

            int index = Array.FindIndex(data.court, cue => frame >= cue.start && frame < cue.end);
            PaintVerdict(index, frame);
            crowd.gameObject.SetActive(showCrowd);
            if (showCrowd) PaintCrowd((frame - data.crowdStart) / (float)data.fps);

            bool showFacts = frame >= data.realityStart && frame < data.sloganStart;
            var starts = new[] { .3f, 4f, 12.2f };
            var local = (frame - data.realityStart) / (float)data.fps;
            var fadeOut = 1 - EndingDefinition.Ease((local - 18.6f) / .9f);
            for (int i = 0; i < facts.Length; i++)
            {
                facts[i].gameObject.SetActive(showFacts);
                if (showFacts) facts[i].alpha = EndingDefinition.Ease((local - starts[Mathf.Min(i, starts.Length - 1)]) / 1.05f) * fadeOut;
            }
            credit.gameObject.SetActive(showFacts && local > 4);
            if (credit.gameObject.activeSelf) StoryLayout.Alpha(credit, EndingDefinition.Ease(local - 4) * fadeOut);
            slogan.gameObject.SetActive(frame >= data.sloganStart);
            if (slogan.gameObject.activeSelf) slogan.alpha = EndingDefinition.Ease((frame - data.sloganStart) / (float)data.fps / 1.1f);
        }

        private void SetStage(float light, bool show, bool particles)
        {
            background.gameObject.SetActive(show && !particles);
            center.gameObject.SetActive(show);
            fallingLetters.gameObject.SetActive(particles);
            if (show && !particles)
            {
                StoryLayout.Alpha(background, light);
                StoryLayout.Alpha(center, Mathf.Lerp(.34f, 1, light));
            }
        }

        private void PaintCrowd(float time)
        {
            for (int i = 0; i < people.Length; i++)
            {
                var role = data.people[i];
                bool appear = time >= role.appear && time < 20.35f;
                people[i].gameObject.SetActive(appear);
                if (appear)
                {
                    var alpha = EndingDefinition.Ease((time - role.appear) / Mathf.Max(.01f, role.fade));
                    if (Mathf.Abs(alpha - people[i].color.a) > .002f) StoryLayout.Alpha(people[i], alpha);
                }
            }
            StoryLayout.Alpha(paintedCrowd, EndingDefinition.Ease((time - 19.5f) / .85f));
        }

        private void PaintVerdict(int index, int frame)
        {
            if (index != verdict)
            {
                if (verdict >= 0) verdicts[verdict].group.gameObject.SetActive(false);
                verdict = index;
                visibleGlyphs = -1;
                if (index >= 0) verdicts[index].group.gameObject.SetActive(true);
            }
            if (index < 0) return;
            var cue = data.court[index];
            var visual = verdicts[index];
            var fraction = Mathf.InverseLerp(cue.typingStart, cue.typingEnd, frame);
            int count = Mathf.Min(visual.glyphs.Length, Mathf.FloorToInt(fraction * cue.glyphs));
            visual.group.alpha = EndingDefinition.Ease((frame - cue.start) / (data.fps * .35f)) *
                (1 - EndingDefinition.Ease((frame - cue.holdEnd) / (float)Mathf.Max(1, cue.end - cue.holdEnd)));
            if (count == visibleGlyphs) return;
            visibleGlyphs = count;
            bool complete = fraction >= 1f;
            visual.complete.gameObject.SetActive(complete);
            for (int i = 0; i < visual.glyphs.Length; i++)
                visual.glyphs[i].gameObject.SetActive(!complete && i < count);
        }
    }
}


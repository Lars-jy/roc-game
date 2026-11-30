using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed class OpeningPage : RocPage
    {
        [Serializable]
        private sealed class OpeningState
        {
            public string mode = "narration";
            public string group = "entrance";
            public int line;
            public string document;
            public List<string> read = new List<string>();
            public List<string> visited = new List<string>();
        }

        [Serializable]
        private sealed class VoiceBinding { public string id; public AudioClip clip; }

        [Header("开场文字和时代场景")]
        [SerializeField] private TextAsset storySource;
        [SerializeField] private GameObject narrationLayer, envelopeLayer, letterLayer, receptionLayer, documentLayer, speakerBackdrop;
        [SerializeField] private CanvasGroup letterGroup;
        [SerializeField] private RectTransform envelopeBox;
        [SerializeField] private Image envelopeSeal;
        [SerializeField] private Text narration, letter, caption, speaker, documentTitle, envelopeHint;
        [SerializeField] private ScrollRect documentScroll, letterScroll;
        [SerializeField] private RawImage avatar, documentPicture;
        [SerializeField] private Image[] receptionFrames;
        [SerializeField] private VoiceBinding[] recordedDialogue;
        [SerializeField] private Texture2D[] documents;
        [SerializeField] private Button revealIntro, openEnvelope, depart, nextLine, actionButton, closeDocument;
        [SerializeField] private Button[] branchButtons;
        [SerializeField] private Image sceneShade;
        [SerializeField] private AudioSource voice;
        [SerializeField] private AudioClip typewriter, door, seat, paper, placePaper;
        [SerializeField] private float characterSeconds = .055f;
        [SerializeField] private float invitationCharacterSeconds = .09f;
        [SerializeField] private float doorCurtainSeconds = 1.2f;

        private static readonly string[] SceneIds = { "arrival", "seated", "placing", "together" };
        private static readonly string[] SceneNames = { "推门抵达", "落座", "周岚放下回单", "合坐" };
        private static readonly string[] DocumentIds = { "D01", "D02", "D03" };
        private static readonly string[] DocumentNames = { "产品说明", "认购协议", "银行回单" };
        private StoryCatalog story;
        private OpeningState state;
        private Coroutine sequence, typing, fade;
        private StoryCatalog.Line current;
        private bool hooked;
        private bool transitioning;
        private bool typeComplete;
        private int activeFrame = -1;

        public void BuildLayout()
        {
            storySource = Resources.Load<TextAsset>("Roc/Data/story");
            var data = StoryCatalog.Load(storySource);
            recordedDialogue = data.reception.SelectMany(group => group.lines)
                .Where(line => !string.IsNullOrEmpty(line.voice))
                .Select(line => new VoiceBinding { id = line.voice, clip = RocUi.Audio(line.voice) })
                .ToArray();
            documents = DocumentIds.Select(id => StoryLayout.Texture("reception/documents/" + id)).ToArray();
            typewriter = RocUi.Audio("prologue/typewriter");
            door = RocUi.Audio("prologue/entry-door");
            paper = RocUi.Audio("reception/audio/paper-flip");
            placePaper = RocUi.Audio("reception/audio/place-paper");
            seat = RocUi.Audio("reception/audio/walk-sit");
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0;
            StoryLayout.Panel(transform, "黑幕", Color.black, 0, 0, 1600, 900);

            narrationLayer = StoryLayout.Rect(transform, "打字开场", 0, 0, 1600, 900).gameObject;
            revealIntro = StoryLayout.Button(narrationLayer.transform, "点击展开旁白", "", 1, 0, 0, 1600, 900);
            revealIntro.targetGraphic.color = Color.clear;
            narration = StoryLayout.Text(narrationLayer.transform, "开场旁白", data.intro, 34, StoryLayout.White, 160, 345, 1280, 160);

            envelopeLayer = StoryLayout.Rect(transform, "邀请函信封", 0, 0, 1600, 900).gameObject;
            openEnvelope = StoryLayout.Button(envelopeLayer.transform, "拆开信封", "", 30, 502, 244, 596, 355);
            openEnvelope.targetGraphic.color = Color.clear;
            openEnvelope.transform.localRotation = Quaternion.Euler(0, 0, 3f);
            envelopeBox = RocUi.Rect(openEnvelope.transform, "信封等比框", Vector2.zero, Vector2.one);
            var envFit = envelopeBox.gameObject.AddComponent<AspectRatioFitter>();
            envFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            envFit.aspectRatio = 1.68f;
            var envArt = RocUi.Picture(envelopeBox, "信封纸体", "UI/envelope-body", Vector2.zero, Vector2.one, false);
            envArt.raycastTarget = false;
            envelopeSeal = RocUi.Picture(envelopeBox, "鼎字火漆", "UI/wax-seal", new Vector2(.43f, .375f), new Vector2(.57f, .615f), true);
            envelopeSeal.raycastTarget = false;
            RocUi.Text(envelopeSeal.transform, "鼎", "鼎", 32, new Color32(214, 158, 108, 255), Vector2.zero, Vector2.one).raycastTarget = false;
            RocUi.Text(envelopeBox, "金鼎财富", "金 鼎 财 富", 22, new Color32(100, 80, 50, 255), new Vector2(.07f, .10f), new Vector2(.45f, .24f), TextAnchor.MiddleLeft).raycastTarget = false;
            RocUi.Text(envelopeBox, "亲启", "亲 启", 19, new Color32(104, 86, 56, 255), new Vector2(.68f, .10f), new Vector2(.92f, .24f), TextAnchor.MiddleRight).raycastTarget = false;
            envelopeHint = StoryLayout.Text(envelopeLayer.transform, "拆信提示", "点击拆开", 19, new Color32(170, 160, 142, 255), 532, 636, 536, 44);

            // Exact 1:1 invitation letter matching invitation-demo.html & invitation-demo.css
            letterLayer = StoryLayout.Rect(transform, "邀请函正文", 0, 0, 1600, 900).gameObject;
            letterGroup = letterLayer.AddComponent<CanvasGroup>();
            StoryLayout.Panel(letterLayer.transform, "阅读遮罩", new Color32(0, 0, 0, 212), 0, 0, 1600, 900);
            var letterPaper = RocUi.Sliced(letterLayer.transform, "邀请纸", "paper-sheet", Color.white, StoryLayout.Left(480, 42, 816), StoryLayout.Right(480, 42, 640));
            letterPaper.raycastTarget = true;
            var lp = letterPaper.transform;
            RocUi.Text(lp, "公司题头", "金  鼎  财  富", 21, new Color32(112, 88, 57, 255), new Vector2(.08f, .902f), new Vector2(.92f, .952f));
            RocUi.Text(lp, "信函题头", "私人投资交流邀请函", 28, new Color32(47, 42, 35, 255), new Vector2(.08f, .838f), new Vector2(.92f, .898f));
            RocUi.Panel(lp, "分隔线", new Color32(144, 116, 74, 235), new Vector2(.078f, .815f), new Vector2(.922f, .817f));
            RocUi.Panel(lp, "分隔细线", new Color32(144, 116, 74, 110), new Vector2(.078f, .811f), new Vector2(.922f, .8125f));

            letterScroll = StoryLayout.Scroll(letterLayer.transform, "可滚动信函", 530, 204, 540, 366);
            letter = StoryLayout.ScrollText(letterScroll, "金鼎邀请正文", 18, new Color32(47, 42, 35, 255));
            letter.supportRichText = true;
            letter.lineSpacing = 1.46f;
            letter.text =
                "尊敬的受邀嘉宾：\n\n" +
                "　　经周岚女士推荐，诚邀您莅临金鼎财富，参加「稳盈计划」专场投资交流。\n\n" +
                "　　本次会面将由客户经理陆衡先生接待，为您介绍项目运作、收益分配及认购安排，并就相关事项进行现场答疑。项目说明及认购资料将于会面时提供，供您查阅。\n\n" +
                "　　本次交流采用定向邀请方式，请您携本函到访。";
            StoryLayout.UpdateScroll(letterScroll, letter, letter.text);
            // Structured bordered .meeting block + courtesy + right-aligned signature matching invitation-demo.html
            RocUi.Panel(lp, "会面上线", new Color32(173, 153, 118, 125), new Vector2(.078f, .332f), new Vector2(.922f, .334f));
            RocUi.Text(lp, "地点标", "会面地点", 17, new Color32(121, 97, 63, 255), new Vector2(.078f, .282f), new Vector2(.24f, .326f), TextAnchor.MiddleLeft);
            RocUi.Text(lp, "地点值", "金鼎大厦 · 金鼎财富会客室", 17, new Color32(47, 42, 35, 255), new Vector2(.24f, .282f), new Vector2(.922f, .326f), TextAnchor.MiddleLeft);
            RocUi.Text(lp, "接待标", "接待人员", 17, new Color32(121, 97, 63, 255), new Vector2(.078f, .236f), new Vector2(.24f, .280f), TextAnchor.MiddleLeft);
            RocUi.Text(lp, "接待值", "陆衡　客户经理", 17, new Color32(47, 42, 35, 255), new Vector2(.24f, .236f), new Vector2(.922f, .280f), TextAnchor.MiddleLeft);
            RocUi.Panel(lp, "会面下线", new Color32(173, 153, 118, 125), new Vector2(.078f, .226f), new Vector2(.922f, .228f));

            RocUi.Text(lp, "敬语", "恭候莅临。", 18, new Color32(47, 42, 35, 255), new Vector2(.078f, .170f), new Vector2(.48f, .216f), TextAnchor.MiddleLeft);
            RocUi.Text(lp, "落款单位", "金鼎财富", 18, new Color32(47, 42, 35, 255), new Vector2(.55f, .148f), new Vector2(.916f, .188f), TextAnchor.MiddleRight);
            RocUi.Text(lp, "落款部门", "客户服务组", 18, new Color32(47, 42, 35, 255), new Vector2(.55f, .112f), new Vector2(.916f, .152f), TextAnchor.MiddleRight);

            RocUi.Panel(lp, "页脚线", new Color32(173, 153, 118, 115), new Vector2(.078f, .095f), new Vector2(.922f, .097f));
            depart = RocUi.StyledButton(lp, "赴约", "收起邀请函，前往赴约  ▸", 18, new Vector2(.20f, .022f), new Vector2(.80f, .086f), null, new Color32(87, 68, 44, 255));

            receptionLayer = StoryLayout.Rect(transform, "金鼎财富会客室", 0, 0, 1600, 900).gameObject;
            var frames = StoryLayout.Rect(receptionLayer.transform, "会客室画幅", 0, 147, 1600, 606);
            StoryLayout.Panel(frames, "画幅底色", new Color32(18, 15, 12, 255), 0, 0, 1600, 900);
            receptionFrames = new Image[SceneIds.Length];
            for (int i = 0; i < SceneIds.Length; i++)
            {
                var frame = RocUi.Picture(frames, SceneNames[i], "reception/scenes/" + SceneIds[i], Vector2.zero, Vector2.one, true);
                frame.raycastTarget = false;
                receptionFrames[i] = frame;
            }
            sceneShade = StoryLayout.Panel(receptionLayer.transform, "镜头遮幕", Color.black, 0, 147, 1600, 606);
            StoryLayout.Panel(receptionLayer.transform, "顶部黑边", Color.black, 0, 0, 1600, 147);
            StoryLayout.Panel(receptionLayer.transform, "字幕底", Color.black, 0, 753, 1600, 147);
            nextLine = StoryLayout.Button(receptionLayer.transform, "继续对白", "", 1, 0, 100, 1600, 800);
            nextLine.targetGraphic.color = Color.clear;
            caption = StoryLayout.Text(receptionLayer.transform, "对白字幕", "", 34, StoryLayout.White, 176, 762, 1248, 106);
            StoryLayout.Text(receptionLayer.transform, "交互提示", "点击补全文字 · 再次点击继续", 15, new Color32(126, 123, 117, 255), 400, 868, 800, 26);
            var spkBg = StoryLayout.Panel(receptionLayer.transform, "说话者底纹", new Color32(0, 0, 0, 170), 178, 694, 210, 52);
            speakerBackdrop = spkBg.gameObject;
            speakerBackdrop.SetActive(false);
            speaker = StoryLayout.Text(receptionLayer.transform, "说话者", "", 29, new Color32(229, 223, 210, 255), 186, 694, 225, 52, TextAnchor.MiddleLeft);
            avatar = StoryLayout.Raw(receptionLayer.transform, "说话者头像切片", StoryLayout.Texture("cast-zodiac"), 45, 645, 136, 108);
            avatar.uvRect = new Rect(0f, .6016f, .5f, .3984f);
            avatar.gameObject.SetActive(false);
            // Exact frosted white paper-choice buttons matching reception.css (#ffffff80, dark ink, right circle mark)
            actionButton = RocUi.PaperChoice(receptionLayer.transform, "当前动作", "", 25, StoryLayout.Left(680, 606, 56), StoryLayout.Right(680, 606, 240));
            actionButton.gameObject.SetActive(false);
            branchButtons = new Button[data.branches.Length];
            for (int i = 0; i < data.branches.Length; i++)
            {
                // Exact bottom-left question-menu matching reception.css (left: 5.5%, bottom: 24%)
                branchButtons[i] = RocUi.PaperChoice(receptionLayer.transform, "问询 · " + data.branches[i].id, data.branches[i].label, 23,
                    StoryLayout.Left(88, 412 + 64 * i, 54), StoryLayout.Right(88, 412 + 64 * i, 620));
                branchButtons[i].gameObject.SetActive(false);
            }

            documentLayer = StoryLayout.Rect(transform, "资料阅读", 0, 0, 1600, 900).gameObject;
            StoryLayout.Panel(documentLayer.transform, "阅读遮罩", new Color32(0, 0, 0, 218), 0, 0, 1600, 900);
            var readerShell = RocUi.Sliced(documentLayer.transform, "阅读窗口", "reader-shell", Color.white, StoryLayout.Left(260, 44, 812), StoryLayout.Right(260, 44, 1080));
            readerShell.raycastTarget = true;
            StoryLayout.Panel(documentLayer.transform, "阅读页首", new Color32(16, 21, 16, 255), 266, 50, 1068, 62);
            StoryLayout.Panel(documentLayer.transform, "页首分隔线", new Color32(139, 142, 114, 110), 266, 112, 1068, 1);
            documentTitle = StoryLayout.Text(documentLayer.transform, "资料名称", "", 23, new Color32(221, 215, 198, 255), 292, 54, 720, 54, TextAnchor.MiddleLeft);
            closeDocument = RocUi.StyledButton(documentLayer.transform, "收起资料", "收起资料  ▸", 19, StoryLayout.Left(1168, 60, 42), StoryLayout.Right(1168, 60, 146), "btn-board", new Color32(216, 210, 188, 255));
            StoryLayout.Panel(documentLayer.transform, "阅读底衬", new Color32(34, 37, 31, 255), 266, 113, 1068, 736);
            documentScroll = StoryLayout.Scroll(documentLayer.transform, "可滚动资料", 310, 122, 980, 720);
            documentPicture = RocUi.Rect(documentScroll.content, "资料照片", Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            documentPicture.color = RocUi.Paper;
            documentPicture.raycastTarget = false;
            letterLayer.SetActive(false);
            envelopeLayer.SetActive(false);
            receptionLayer.SetActive(false);
            documentLayer.SetActive(false);
        }

        private static void Facet(Transform parent, string name, Color color, Vector2 a, Vector2 b, Vector2 c)
        {
            var node = RocUi.Rect(parent, name, Vector2.zero, Vector2.one);
            var face = node.gameObject.AddComponent<EnvelopeFacet>();
            face.cornerA = a;
            face.cornerB = b;
            face.cornerC = c;
            face.color = color;
            face.raycastTarget = false;
        }

        public override void Shown()
        {
            if (story == null) story = StoryCatalog.Load(storySource);
            if (!hooked) Hook();
            StoryLayout.Readable(narration, 38);
            StoryLayout.Readable(letter, 19);
            StoryLayout.Readable(caption, 40);
            StoryLayout.Readable(speaker, 34);
            StoryLayout.Readable(StoryLayout.Label(depart), 21);
            StoryLayout.Readable(StoryLayout.Label(actionButton), 32);
            StoryLayout.Readable(StoryLayout.Label(closeDocument), 32);
            foreach (var button in branchButtons) StoryLayout.Readable(StoryLayout.Label(button), 32);
            state = ReadState();
            transitioning = false;
            activeFrame = -1;
            if (envelopeSeal != null)
            {
                envelopeSeal.gameObject.SetActive(true);
                StoryLayout.Alpha(envelopeSeal, 1f);
                envelopeSeal.rectTransform.anchoredPosition = Vector2.zero;
                envelopeSeal.rectTransform.localScale = Vector3.one;
            }
            if (envelopeHint != null) envelopeHint.text = "点击拆开";
            if (letterGroup != null) letterGroup.alpha = 1f;
            foreach (var frame in receptionFrames) frame.gameObject.SetActive(false);
            StoryLayout.Alpha(sceneShade, 0);
            Render(true);
        }

        public override void Hidden()
        {
            StopAllCoroutines();
            if (voice != null) voice.Stop();
            Game.SetVoiceDuck(false);
            sequence = typing = fade = null;
            transitioning = false;
        }

        private void Hook()
        {
            hooked = true;
            revealIntro.onClick.AddListener(RevealNarration);
            openEnvelope.onClick.AddListener(OpenLetter);
            depart.onClick.AddListener(BeginMeeting);
            nextLine.onClick.AddListener(Advance);
            actionButton.onClick.AddListener(ActivateAction);
            closeDocument.onClick.AddListener(FinishDocument);
            for (int i = 0; i < branchButtons.Length; i++)
            {
                var branch = story.branches[i];
                branchButtons[i].onClick.AddListener(() => EnterGroup(branch.id == "skip" ? "finish" : branch.id));
            }
        }

        private OpeningState ReadState()
        {
            if (!string.IsNullOrEmpty(Game.State.storyData))
            {
                try
                {
                    var restored = JsonUtility.FromJson<OpeningState>(Game.State.storyData);
                    if (restored != null && restored.read != null && restored.visited != null && story.Reception(restored.group) != null)
                        return restored;
                }
                catch (ArgumentException) { }
            }
            return new OpeningState();
        }

        private void Save()
        {
            Game.State.storyData = JsonUtility.ToJson(state);
            Game.Persist();
        }

        private void SetMode(string mode, string document = null)
        {
            state.mode = mode;
            state.document = document;
            Save();
            Render(false);
        }

        private void Render(bool initial)
        {
            narrationLayer.SetActive(state.mode == "narration");
            envelopeLayer.SetActive(state.mode == "envelope" || state.mode == "letter");
            letterLayer.SetActive(state.mode == "letter");
            if (state.mode == "letter") StoryLayout.UpdateScroll(letterScroll, letter, letter.text);
            receptionLayer.SetActive(IsReception(state.mode));
            documentLayer.SetActive(state.mode == "document");
            if (state.mode == "narration")
            {
                if (sequence != null) StopCoroutine(sequence);
                sequence = StartCoroutine(TypeNarration());
                return;
            }
            if (!IsReception(state.mode)) return;

            var group = story.Reception(state.group);
            current = group.lines[Mathf.Clamp(state.line, 0, group.lines.Length - 1)];
            var visual = state.mode == "receipt" || state.mode == "menu" || state.mode == "done" ? "together" : current.scene;
            SetFrame(visual, initial ? 0 : .38f);
            bool dialogue = state.mode == "dialogue" && !transitioning;
            nextLine.gameObject.SetActive(dialogue);
            var isAction = state.mode == "sit" || state.mode == "receipt" || state.mode == "done";
            actionButton.gameObject.SetActive(isAction && !transitioning);
            StoryLayout.Label(actionButton).text = state.mode == "sit" ? "点击坐下" : state.mode == "receipt" ? "点击回单" : "开始调查";
            for (int i = 0; i < branchButtons.Length; i++)
            {
                var item = story.branches[i];
                branchButtons[i].gameObject.SetActive(state.mode == "menu");
                var visitedSuffix = state.visited.Contains(item.id)
                    ? (item.id == "materials" ? "  （已查看）" : "  （已询问）")
                    : "";
                StoryLayout.Label(branchButtons[i]).text = item.label + visitedSuffix;
            }
            Game.SetVoiceDuck(dialogue);
            if (state.mode == "document") ShowDocument();
            if (dialogue) StartLine();
            else
            {
                StopTyping();
                caption.text = state.mode == "menu" ? "接下来想了解什么？" : current.text;
                SetSpeaker(state.mode == "menu" ? null : current.speaker);
            }
        }

        private static bool IsReception(string mode) => mode != "narration" && mode != "envelope" && mode != "letter";

        private IEnumerator TypeNarration()
        {
            if (voice != null && typewriter != null && !Game.Muted)
            {
                voice.Stop();
                voice.clip = typewriter;
                voice.volume = Game.EffectsVolume;
                voice.mute = Game.Muted;
                voice.loop = false;
                voice.Play();
            }
            narration.text = "";
            StoryLayout.Alpha(narration, 1);
            for (int i = 1; i <= story.intro.Length; i++)
            {
                narration.text = story.intro.Substring(0, i);
                yield return StoryLayout.Wait(invitationCharacterSeconds);
            }
            if (voice != null) voice.Stop();
            yield return FinishNarration();
        }

        private IEnumerator FinishNarration()
        {
            if (voice != null) voice.Stop();
            narration.text = story.intro;
            yield return StoryLayout.Wait(1.45f);
            for (float elapsed = 0; elapsed < .85f; elapsed += Time.unscaledDeltaTime)
            {
                StoryLayout.Alpha(narration, 1 - Mathf.Clamp01(elapsed / .85f));
                yield return null;
            }
            sequence = null;
            SetMode("envelope");
        }

        private void RevealNarration()
        {
            if (state.mode != "narration" || narration.text == story.intro) return;
            if (voice != null) voice.Stop();
            if (sequence != null) StopCoroutine(sequence);
            sequence = StartCoroutine(FinishNarration());
        }

        private void OpenLetter()
        {
            if (state.mode != "envelope" || transitioning) return;
            sequence = StartCoroutine(OpenEnvelopeSequence());
        }

        private IEnumerator OpenEnvelopeSequence()
        {
            transitioning = true;
            Game.PlayEffect(paper);
            if (envelopeHint != null) envelopeHint.text = "";
            // Break wax seal & subtle lift matching invitation-demo.css
            if (envelopeSeal != null)
            {
                var startPos = envelopeSeal.rectTransform.anchoredPosition;
                for (float t = 0; t < .22f; t += Time.unscaledDeltaTime)
                {
                    float p = Mathf.Clamp01(t / .22f);
                    StoryLayout.Alpha(envelopeSeal, 1f - p);
                    envelopeSeal.rectTransform.anchoredPosition = startPos + new Vector2(0, -10f * p);
                    envelopeSeal.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, .85f, p);
                    yield return null;
                }
                envelopeSeal.gameObject.SetActive(false);
            }
            yield return StoryLayout.Wait(.18f);
            transitioning = false;
            sequence = null;
            SetMode("letter");
            Game.Grant("invitation");
            if (letterGroup != null)
            {
                letterGroup.alpha = 0f;
                for (float t = 0; t < .36f; t += Time.unscaledDeltaTime)
                {
                    letterGroup.alpha = Mathf.SmoothStep(0f, 1f, t / .36f);
                    yield return null;
                }
                letterGroup.alpha = 1f;
            }
        }

        private void BeginMeeting()
        {
            if (state.mode != "letter" || transitioning) return;
            sequence = StartCoroutine(DoorTransition());
        }

        private IEnumerator DoorTransition()
        {
            transitioning = true;
            letterLayer.SetActive(false);
            envelopeLayer.SetActive(false);
            Game.PlayEffect(door);
            yield return StoryLayout.Wait(4.52f);
            nextLine.gameObject.SetActive(false);
            actionButton.gameObject.SetActive(false);
            foreach (var b in branchButtons) b.gameObject.SetActive(false);
            avatar.gameObject.SetActive(false);
            if (speakerBackdrop != null) speakerBackdrop.SetActive(false);
            speaker.text = "";
            caption.text = "";
            receptionLayer.SetActive(true);
            SetFrame("arrival", 0);
            for (float elapsed = 0; elapsed < doorCurtainSeconds; elapsed += Time.unscaledDeltaTime)
            {
                StoryLayout.Alpha(sceneShade, 1 - Mathf.SmoothStep(0, 1, elapsed / doorCurtainSeconds));
                yield return null;
            }
            StoryLayout.Alpha(sceneShade, 0);
            transitioning = false;
            sequence = null;
            EnterGroup("entrance");
        }

        private void EnterGroup(string id)
        {
            state.group = id;
            state.line = 0;
            SetMode("dialogue");
        }

        private void StopTyping()
        {
            if (typing != null) StopCoroutine(typing);
            typing = null;
            voice.Stop();
        }

        private void StartLine()
        {
            StopTyping();
            SetSpeaker(current.speaker);
            var clip = string.IsNullOrEmpty(current.voice) ? null : Array.Find(recordedDialogue, item => item.id == current.voice)?.clip;
            if (clip != null)
            {
                voice.clip = clip;
                voice.volume = current.gain * Game.Settings.voice;
                voice.mute = Game.Muted;
                voice.Play();
            }
            if (state.group == "intro" && state.line == 4) Game.PlayEffect(placePaper);
            typeComplete = false;
            typing = StartCoroutine(TypeLine());
        }

        private IEnumerator TypeLine()
        {
            string full = current.text;
            var step = current.duration > 0 ? Mathf.Min(characterSeconds, current.duration / Mathf.Max(1, full.Length)) : characterSeconds;
            for (int i = 1; i <= full.Length; i++)
            {
                caption.text = full.Substring(0, i);
                yield return StoryLayout.Wait(step);
            }
            typeComplete = true;
            typing = null;
        }

        private void SetSpeaker(string id)
        {
            var person = Array.Find(story.speakers, entry => entry.id == id);
            speaker.text = person?.name ?? "";
            if (speakerBackdrop != null) speakerBackdrop.SetActive(!string.IsNullOrEmpty(speaker.text));
            avatar.gameObject.SetActive(id == "zhou" || id == "lu");
            // Top half of the 2x2 cast-zodiac atlas (above nameplates), matching reception.css 640:510 crop
            avatar.uvRect = new Rect(id == "zhou" ? .5f : 0f, .6016f, .5f, .3984f);
        }

        private void Advance()
        {
            if (state.mode != "dialogue" || transitioning) return;
            if (!typeComplete)
            {
                if (typing != null) StopCoroutine(typing);
                typing = null;
                caption.text = current.text;
                typeComplete = true;
                return;
            }
            var group = story.Reception(state.group);
            if (state.line + 1 < group.lines.Length)
            {
                state.line++;
                Save();
                Render(false);
                return;
            }
            StopTyping();
            AdvanceGroup();
        }

        private IEnumerator AdvanceAfterVoice()
        {
            while (voice.isPlaying) yield return null;
            sequence = null;
            AdvanceGroup();
        }

        private void AdvanceGroup()
        {
            switch (state.group)
            {
                case "entrance": SetMode("sit"); break;
                case "intro": SetMode("receipt"); break;
                case "materials": SetMode("document", "D01"); break;
                case "osProduct": state.group = "materials"; state.line = 2; SetMode("document", "D02"); break;
                case "osAgreement": Visit("materials"); SetMode("menu"); break;
                case "osReceipt":
                case "osReceiptKnown": SetMode("menu"); break;
                case "lu":
                case "zhou": Visit(state.group); SetMode("menu"); break;
                case "finish": SetMode("done"); break;
            }
        }

        private void Visit(string id)
        {
            if (!state.visited.Contains(id)) state.visited.Add(id);
        }

        private void ActivateAction()
        {
            if (transitioning) return;
            switch (state.mode)
            {
                case "sit": sequence = StartCoroutine(TakeSeat()); break;
                case "receipt": SetMode("document", "D03"); break;
                case "done":
                    foreach (var id in DocumentIds) Game.Grant(id);
                    Game.State.openingComplete = true;
                    Save();
                    Game.Go("Desk");
                    break;
            }
        }

        private IEnumerator TakeSeat()
        {
            transitioning = true;
            actionButton.gameObject.SetActive(false);
            Game.PlayEffect(seat);
            yield return StoryLayout.Wait(.7f);
            SetFrame("seated", 1.2f);
            yield return StoryLayout.Wait(2.595f);
            sequence = null;
            transitioning = false;
            EnterGroup("intro");
        }

        private void ShowDocument()
        {
            var id = state.document;
            var index = Array.IndexOf(DocumentIds, id);
            if (index < 0) return;
            Game.PlayEffect(paper);
            documentTitle.text = DocumentNames[index];
            documentPicture.texture = documents[index];
            Canvas.ForceUpdateCanvases();
            var texture = documentPicture.texture;
            var height = texture == null ? 648 : documentScroll.viewport.rect.width * texture.height / texture.width;
            documentScroll.content.sizeDelta = new Vector2(0, height);
            documentScroll.verticalNormalizedPosition = 1;
        }

        private void FinishDocument()
        {
            if (state.mode != "document") return;
            var id = state.document;
            var isNew = !state.read.Contains(id);
            if (isNew) state.read.Add(id);
            Game.Grant(id);
            InvestigationPage.MarkRead(Game, id);
            if (id == "D03")
            {
                if (isNew) EnterGroup(state.visited.Contains("zhou") ? "osReceiptKnown" : "osReceipt");
                else SetMode("menu");
            }
            else if (id == "D01")
            {
                if (isNew) EnterGroup("osProduct");
                else SetMode("document", "D02");
            }
            else if (id == "D02")
            {
                if (isNew) EnterGroup("osAgreement");
                else { Visit("materials"); SetMode("menu"); }
            }
        }

        private void SetFrame(string scene, float duration)
        {
            int index = Array.IndexOf(SceneIds, scene);
            if (index < 0 || index == activeFrame) return;
            if (fade != null)
            {
                StopCoroutine(fade);
                for (int i = 0; i < receptionFrames.Length; i++) receptionFrames[i].gameObject.SetActive(i == activeFrame);
            }
            int outgoing = activeFrame;
            activeFrame = index;
            var incoming = receptionFrames[index];
            incoming.transform.SetAsLastSibling();
            incoming.gameObject.SetActive(true);
            if (duration <= 0 || outgoing < 0)
            {
                StoryLayout.Alpha(incoming, 1);
                if (outgoing >= 0) receptionFrames[outgoing].gameObject.SetActive(false);
                return;
            }
            fade = StartCoroutine(Crossfade(incoming, receptionFrames[outgoing], duration));
        }

        private IEnumerator Crossfade(Image incoming, Image outgoing, float seconds)
        {
            StoryLayout.Alpha(outgoing, 1);
            for (float elapsed = 0; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
            {
                StoryLayout.Alpha(incoming, Mathf.SmoothStep(0, 1, elapsed / seconds));
                yield return null;
            }
            StoryLayout.Alpha(incoming, 1);
            outgoing.gameObject.SetActive(false);
            fade = null;
        }
    }
}



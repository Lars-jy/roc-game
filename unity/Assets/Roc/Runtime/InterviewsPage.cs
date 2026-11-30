using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed class InterviewsPage : RocPage
    {
        [Serializable]
        private sealed class Portrait
        {
            public string id;
            public Button button;
            public Image artwork;
            public Text name, mark;
            public Sprite sprite;
            public InterviewBeam light;
        }

        [Serializable]
        private sealed class TopicButton
        {
            public string id;
            public Button button;
        }

        [Serializable]
        private sealed class Snapshot { public string id, variant; }
        [Serializable]
        private sealed class InterviewSave { public List<Snapshot> viewed = new List<Snapshot>(); }

        [Header("会客室和交谈区域")]
        [SerializeField] private TextAsset storySource;
        [SerializeField] private Image roomArtwork, roomTint, litPortrait;
        [SerializeField] private InterviewBeam conversationBeam;
        [SerializeField] private GameObject roster, closeByBlank, nameplateFrame;
        [SerializeField] private Button back, reply, privateOffer, privateDecline, privateLater, revealLineButton;
        [SerializeField] private CanvasGroup conversation;
        [SerializeField] private Text namePlate, currentSpeaker, currentText, history, portraitMark, privateOfferStatus;
        [SerializeField] private ScrollRect historyScroll, topicScroll;
        [SerializeField] private Portrait[] portraits;
        [SerializeField] private TopicButton[] topics;
        [SerializeField] private Sprite silhouette;
        [SerializeField] private float characterSeconds = .034f;
        [SerializeField] private float transitionSeconds = .45f;

        private StoryCatalog story;
        private InterviewSave saved;
        private string selected;
        private StoryCatalog.Topic playing;
        private StoryCatalog.Line[] activeLines;
        private int line;
        private bool hooked;
        private Coroutine typer, moving;
        private string activeText;
        private Action typingFinished;
        private RectTransform conversationRect;
        private Vector2 conversationAtRest;
        private readonly Dictionary<string, List<StoryCatalog.Line>> liveTranscript = new Dictionary<string, List<StoryCatalog.Line>>();

        public void BuildLayout()
        {
            storySource = Resources.Load<TextAsset>("Roc/Data/story");
            var layoutData = StoryCatalog.Load(storySource);
            silhouette = RocUi.Sprite("characters-dialogue-v1/unknown-hip-v1");
            roomArtwork = StoryLayout.Picture(transform, "会客室背景原画", "characters-room-v1/room-lights-off-v1", 0, 0, 1600, 900, false);
            roomTint = StoryLayout.Panel(transform, "会客室暗蓝遮罩", new Color32(7, 16, 28, 108), 0, 0, 1600, 900);
            StoryLayout.Text(transform, "会客室", "会客室", 32, new Color32(198, 207, 213, 255), 59, 28, 290, 56, TextAnchor.MiddleLeft);
            roster = StoryLayout.Rect(transform, "人物站位", 0, 0, 1600, 900).gameObject;
            portraits = new Portrait[layoutData.people.Length];
            for (int i = 0; i < portraits.Length; i++)
            {
                var person = layoutData.people[i];
                float x = 108 + i * 352;
                var beamRect = StoryLayout.Rect(roster.transform, person.name + " · 聚光灯", x - 20, 0, 400, 860);
                var beam = beamRect.gameObject.AddComponent<InterviewBeam>();
                beam.color = new Color32(238, 225, 202, 86);
                beam.raycastTarget = false;
                var button = StoryLayout.Button(roster.transform, person.name, "", 1, x, 148, 360, 720);
                button.targetGraphic.color = Color.clear;
                var portrait = RocUi.Picture(button.transform, person.name + " · 半身像", person.portrait, new Vector2(0, .065f), Vector2.one, true);
                portrait.raycastTarget = false;
                var title = RocUi.Text(button.transform, "名字", person.name, 20, new Color32(165, 178, 188, 255),
                    Vector2.zero, new Vector2(1, .072f));
                title.raycastTarget = false;
                var mark = RocUi.Text(button.transform, "身份面字", "", 44, new Color32(126, 144, 157, 255),
                    new Vector2(.35f, .65f), new Vector2(.65f, .8f));
                mark.raycastTarget = false;
                portraits[i] = new Portrait { id = person.id, button = button, artwork = portrait, name = title, mark = mark, sprite = portrait.sprite, light = beam };
            }

            back = StoryLayout.Button(transform, "返回调查", "", 1, 0, 406, 62, 88);
            back.targetGraphic.color = Color.clear;
            var backArrow = RocUi.Picture(back.transform, "返回箭头", "UI/arrow-left", new Vector2(.24f, .33f), new Vector2(.76f, .67f), true);
            backArrow.color = new Color32(174, 189, 199, 255);
            backArrow.raycastTarget = false;
            closeByBlank = StoryLayout.Button(transform, "点击会客室空白处退出交谈", "", 1, 0, 0, 1600, 900).gameObject;
            closeByBlank.GetComponent<Button>().targetGraphic.color = Color.clear;
            conversationBeam = StoryLayout.Rect(transform, "交谈状态聚光灯", 64, 0, 742, 900).gameObject.AddComponent<InterviewBeam>();
            conversationBeam.color = new Color32(238, 225, 202, 88);
            conversationBeam.raycastTarget = false;
            litPortrait = StoryLayout.Picture(transform, "正在交谈的人物", "", 112, 90, 640, 810);
            litPortrait.raycastTarget = true;
            portraitMark = StoryLayout.Text(transform, "客户丁剪影字样", "丁", 64, new Color32(229, 216, 189, 255), 336, 241, 180, 160);
            var plateImg = RocUi.Sliced(transform, "人物铭牌框", "nameplate", Color.white, StoryLayout.Left(272, 796, 56), StoryLayout.Right(272, 796, 320));
            plateImg.raycastTarget = false;
            nameplateFrame = plateImg.gameObject;
            namePlate = RocUi.Text(plateImg.transform, "交谈者姓名", "", 24, new Color32(231, 227, 215, 255), new Vector2(.05f, 0), new Vector2(.95f, 1), TextAnchor.MiddleCenter);

            var panel = RocUi.Sliced(transform, "交谈黑框", "talk-panel", Color.white, StoryLayout.Left(1045, 27, 833), StoryLayout.Right(1045, 27, 496));
            panel.raycastTarget = true;
            conversation = panel.gameObject.AddComponent<CanvasGroup>();
            var root = panel.transform;
            historyScroll = StoryLayout.Scroll(root, "交谈记录滚动区", 64, 34, 1472, 336);
            history = StoryLayout.ScrollText(historyScroll, "交谈记录", 21, new Color32(153, 155, 146, 255));
            StoryLayout.Panel(root, "姓名分隔线", new Color32(179, 179, 168, 212), 64, 382, 1472, 2);
            currentSpeaker = StoryLayout.Text(root, "发言人", "", 22, new Color32(199, 189, 174, 255), 64, 392, 1472, 44, TextAnchor.MiddleLeft);
            currentSpeaker.verticalOverflow = VerticalWrapMode.Overflow;
            currentText = StoryLayout.Text(root, "当前发言", "", 26, new Color32(240, 238, 225, 255), 64, 438, 1472, 162, TextAnchor.UpperLeft);
            currentText.lineSpacing = 1.28f;
            revealLineButton = StoryLayout.Button(root, "点击显示整行", "", 1, 64, 392, 1472, 212);
            revealLineButton.targetGraphic.color = Color.clear;
            topicScroll = StoryLayout.Scroll(root, "话题选项滚动区", 64, 610, 1472, 258);
            var column = topicScroll.content.gameObject.AddComponent<VerticalLayoutGroup>();
            column.spacing = 8;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            var fitter = topicScroll.content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var topicColor = new Color32(214, 215, 190, 255);
            var unique = layoutData.topics.GroupBy(item => item.id).Select(group => group.First()).ToArray();
            topics = new TopicButton[unique.Length];
            for (int i = 0; i < unique.Length; i++)
            {
                var item = unique[i];
                var button = RocUi.StyledButton(topicScroll.content, item.id + " · " + item.title, item.title, 22, Vector2.zero, Vector2.one, "btn-topic", topicColor, TextAnchor.MiddleLeft);
                var itemLayout = button.gameObject.AddComponent<LayoutElement>();
                itemLayout.preferredHeight = 56;
                topics[i] = new TopicButton { id = item.id, button = button };
            }
            privateOfferStatus = RocUi.Text(topicScroll.content, "私人追加状态", "", 20, new Color32(223, 217, 193, 255), Vector2.zero, Vector2.one, TextAnchor.MiddleLeft);
            privateOfferStatus.gameObject.AddComponent<LayoutElement>().preferredHeight = 36;
            privateOffer = RocUi.StyledButton(topicScroll.content, "查看私人追加认购", "查看认购", 22, Vector2.zero, Vector2.one, "btn-topic", topicColor, TextAnchor.MiddleLeft);
            privateOffer.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
            privateDecline = RocUi.StyledButton(topicScroll.content, "婉拒私人追加", "这次不追加", 22, Vector2.zero, Vector2.one, "btn-topic", topicColor, TextAnchor.MiddleLeft);
            privateDecline.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
            privateLater = RocUi.StyledButton(topicScroll.content, "稍后再说", "稍后再说", 22, Vector2.zero, Vector2.one, "btn-topic", topicColor, TextAnchor.MiddleLeft);
            privateLater.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
            reply = RocUi.StyledButton(root, "发送下一句", "", 23, StoryLayout.Left(64, 756, 108), StoryLayout.Right(64, 756, 1472), "btn-topic", new Color32(226, 224, 212, 255), TextAnchor.MiddleLeft);
            closeByBlank.SetActive(false);
            conversationBeam.gameObject.SetActive(false);
            portraitMark.gameObject.SetActive(false);
            litPortrait.gameObject.SetActive(false);
            nameplateFrame.SetActive(false);
            conversation.gameObject.SetActive(false);
        }

        public override void Shown()
        {
            if (story == null) story = StoryCatalog.Load(storySource);
            StoryLayout.Readable(history, 34);
            StoryLayout.Readable(currentText, 34);
            StoryLayout.Readable(currentSpeaker, 26);
            StoryLayout.Readable(StoryLayout.Label(reply), 34);
            StoryLayout.Readable(StoryLayout.Label(privateOffer), 33);
            if (privateDecline != null) StoryLayout.Readable(StoryLayout.Label(privateDecline), 33);
            if (privateLater != null) StoryLayout.Readable(StoryLayout.Label(privateLater), 33);
            if (StoryLayout.Compact)
            {
                foreach (var item in topics)
                {
                    StoryLayout.Readable(StoryLayout.Label(item.button), 33);
                    item.button.GetComponent<LayoutElement>().preferredHeight = 89;
                }
                privateOffer.GetComponent<LayoutElement>().preferredHeight = 89;
                if (privateDecline != null) privateDecline.GetComponent<LayoutElement>().preferredHeight = 89;
                if (privateLater != null) privateLater.GetComponent<LayoutElement>().preferredHeight = 89;
            }
            saved = ParseSave(Game.State.interviewData);
            liveTranscript.Clear();
            if (!hooked) Hook();
            CloseTalk(false);
        }

        public override void Hidden()
        {
            StopAllCoroutines();
            typer = moving = null;
            typingFinished = null;
            selected = null;
        }

        private void Hook()
        {
            hooked = true;
            back.onClick.AddListener(Game.ReturnToDeskOrInvestigation);
            closeByBlank.GetComponent<Button>().onClick.AddListener(() => CloseTalk(true));
            reply.onClick.AddListener(PlayTurn);
            revealLineButton.onClick.AddListener(RevealLine);
            privateOffer.onClick.AddListener(() => DeskPage.OpenPrivate(Game));
            if (privateDecline != null) privateDecline.onClick.AddListener(DeclinePrivateOffer);
            if (privateLater != null) privateLater.onClick.AddListener(HidePrivateControls);
            foreach (var portrait in portraits)
            {
                var id = portrait.id;
                portrait.button.onClick.AddListener(() => OpenTalk(id));
            }
            foreach (var topic in topics)
            {
                var id = topic.id;
                topic.button.onClick.AddListener(() => StartTopic(id));
            }
            conversationRect = (RectTransform)conversation.transform;
            conversationAtRest = conversationRect.anchoredPosition;
        }

        private static InterviewSave ParseSave(string raw)
        {
            if (!string.IsNullOrEmpty(raw))
            {
                try
                {
                    var record = JsonUtility.FromJson<InterviewSave>(raw);
                    if (record?.viewed != null) return record;
                }
                catch (ArgumentException) { }
            }
            return new InterviewSave();
        }

        public static int PendingTalkCount(RocGame game)
        {
            var page = game.GetComponentInChildren<InterviewsPage>(true);
            if (page == null || page.storySource == null) return 0;
            if (page.story == null) page.story = StoryCatalog.Load(page.storySource);
            return page.story.topics.Select(topic => topic.id).Distinct()
                .Count(id => page.Available(id) && !page.Done(id));
        }

        private bool Has(string id) => Game.HasCard(id);
        private bool Read(string id) => InvestigationPage.HasRead(Game, id);
        private bool Correct(string id) => InvestigationPage.IsCorrect(Game, id);
        private bool Done(string id) => Game.State.talks.Contains(id);
        private bool Known(string id) => id == "lu" || id == "zhou" || (id == "lin" && Done("T06")) || (id == "ding" && Done("T10"));

        private bool Available(string id)
        {
            if (Done(id)) return true;
            bool lin = Done("T06");
            switch (id)
            {
                case "T01": case "T02": case "T03": case "T04": return true;
                case "T05": return Has("D04") || Correct("project-1");
                case "T06": return Game.State.month >= 5 && (Read("D05") || Read("D09") || Read("D12A"));
                case "T07": return Correct("project-3");
                case "T08": return lin && Read("D02") && Read("D09");
                case "T09": return lin && (Has("D12A") || Correct("lin-2"));
                case "T10": return Has("D09");
                case "T11": return Done("T10");
                case "T12": return lin && Has("D06");
                case "T13": return lin && ((Read("D07") && Read("D08")) || Correct("accounts-2"));
                case "T14": return lin && Correct("accounts-4");
                case "T15": return lin && (Has("D13") || Correct("accounts-5"));
                case "T16": return lin && Game.State.month >= 7 && (Read("D10") || Read("D11"));
                case "T16:zhou": return Game.State.month >= 7 && Correct("payouts-2");
                case "T17": return Correct("project-1") && Correct("project-2") && Correct("project-3") &&
                    Correct("payouts-1") && Correct("payouts-2") && Correct("payouts-3");
                case "T18": return Read("D12B");
                case "T19": return DeskPage.PrivateOfferExists(Game);
                case "T20": return Correct("crisis-3");
                case "T21": return Correct("crisis-2");
                default: return false;
            }
        }

        private StoryCatalog.Topic FindTopic(string id, bool history = false)
        {
            var snapshot = saved.viewed.Find(item => item.id == id);
            var variant = history && snapshot != null ? snapshot.variant : Variant(id);
            return Array.Find(story.topics, item => item.id == id && item.variant == variant)
                ?? Array.Find(story.topics, item => item.id == id);
        }

        private string Variant(string id)
        {
            switch (id)
            {
                case "T09": return Has("D12A") ? "document" : "method";
                case "T15": return Read("C02") ? "ledger" : "";
                case "T16": return Read("D10") && Read("D11") ? "both" : Has("D10") ? "instruction" : "receipt";
                case "T18":
                    var noticed = DeskPage.NoticedCrisisMonths(Game);
                    return noticed.Length > 0 && noticed[noticed.Length - 1] != Game.State.month ? "historical" : "current";
                case "T19": return DeskPage.PrivateOfferPending(Game)
                    ? (Read("D12B") ? "adjusted" : "pending")
                    : Mathf.Clamp(Game.State.month, 4, 7).ToString();
                default: return "";
            }
        }

        private void RefreshRoster()
        {
            foreach (var portrait in portraits)
            {
                bool known = Known(portrait.id);
                bool newTopic = known && story.topics.Any(topic => topic.character == portrait.id && Available(topic.id) && !Done(topic.id));
                portrait.button.interactable = known;
                portrait.artwork.sprite = known ? portrait.sprite : silhouette;
                portrait.artwork.color = !known ? new Color32(62, 69, 75, 255) :
                    newTopic ? Color.white : (Color)new Color32(164, 169, 178, 255);
                portrait.name.text = known ? StoryLayout.TranscriptLabel(portrait.id, story) : "未知";
                portrait.mark.text = !known ? "?" : portrait.id == "ding" ? "丁" : "";
                portrait.light.gameObject.SetActive(newTopic);
            }
        }

        private void CloseTalk(bool animate)
        {
            if (typer != null) StopCoroutine(typer);
            typer = null;
            typingFinished = null;
            selected = null;
            playing = null;
            activeLines = null;
            roster.SetActive(true);
            back.gameObject.SetActive(true);
            closeByBlank.SetActive(false);
            conversationBeam.gameObject.SetActive(false);
            litPortrait.gameObject.SetActive(false);
            if (nameplateFrame != null) nameplateFrame.SetActive(false);
            portraitMark.gameObject.SetActive(false);
            RefreshRoster();
            TogglePanel(false, animate);
        }

        private void OpenTalk(string id)
        {
            if (!Known(id) || selected != null) return;
            selected = id;
            roster.SetActive(false);
            back.gameObject.SetActive(false);
            closeByBlank.SetActive(true);
            conversationBeam.gameObject.SetActive(true);
            ShowPortrait(id);
            namePlate.text = StoryLayout.TranscriptLabel(id, story);
            RefreshHistory();
            reply.gameObject.SetActive(false);
            topicScroll.gameObject.SetActive(false);
            TogglePanel(true, true);
            TypeLine(new StoryCatalog.Line { speaker = id, text = Array.Find(story.people, person => person.id == id).greeting }, RefreshOptions);
        }

        private void ShowPortrait(string id)
        {
            var portrait = Array.Find(portraits, item => item.id == id);
            if (portrait == null) return;
            litPortrait.sprite = portrait.sprite;
            litPortrait.color = Color.white;
            litPortrait.gameObject.SetActive(true);
            if (nameplateFrame != null) nameplateFrame.SetActive(true);
            if (namePlate != null) namePlate.text = StoryLayout.TranscriptLabel(id, story);
            portraitMark.gameObject.SetActive(id == "ding");
        }

        private void TogglePanel(bool open, bool animate)
        {
            if (moving != null) StopCoroutine(moving);
            conversation.interactable = open;
            conversation.blocksRaycasts = open;
            if (!animate)
            {
                conversationRect.anchoredPosition = conversationAtRest;
                conversation.alpha = open ? 1 : 0;
                conversation.gameObject.SetActive(open);
                return;
            }
            if (open)
            {
                conversation.gameObject.SetActive(true);
                conversation.alpha = 0;
                conversationRect.anchoredPosition = conversationAtRest + new Vector2(60, 0);
            }
            moving = StartCoroutine(SlidePanel(open));
        }

        private IEnumerator SlidePanel(bool open)
        {
            var from = conversationRect.anchoredPosition;
            var target = conversationAtRest + new Vector2(open ? 0 : 60, 0);
            var alpha = conversation.alpha;
            for (float elapsed = 0; elapsed < transitionSeconds; elapsed += Time.unscaledDeltaTime)
            {
                var p = Mathf.SmoothStep(0, 1, elapsed / transitionSeconds);
                conversation.alpha = Mathf.Lerp(alpha, open ? 1 : 0, p);
                conversationRect.anchoredPosition = Vector2.Lerp(from, target, p);
                yield return null;
            }
            conversation.alpha = open ? 1 : 0;
            conversationRect.anchoredPosition = target;
            conversation.gameObject.SetActive(open);
            moving = null;
        }

        private void RefreshOptions()
        {
            if (selected == null) return;
            topicScroll.gameObject.SetActive(true);
            reply.gameObject.SetActive(false);
            foreach (var item in topics)
            {
                var topic = FindTopic(item.id);
                var active = topic.character == selected && Available(item.id);
                item.button.gameObject.SetActive(active);
                if (!active) continue;
                var first = topic.lines[0];
                StoryLayout.Label(item.button).text = (Done(item.id) ? "" : "•  ") + (first.speaker == "player" ? first.text : topic.title);
            }
            bool showPrivateRecord = selected == "lu" && Done("T19") && DeskPage.PrivateOfferExists(Game);
            bool showPrivatePending = showPrivateRecord && DeskPage.PrivateOfferPending(Game);
            if (privateOfferStatus != null)
            {
                privateOfferStatus.gameObject.SetActive(showPrivateRecord);
                if (showPrivateRecord)
                    privateOfferStatus.text = $"{DeskPage.PrivateOfferMonth(Game)}月2日 · 私人追加邀请（{DeskPage.PrivateOfferStatus(Game)}）";
            }
            privateOffer.gameObject.SetActive(showPrivatePending);
            if (privateDecline != null) privateDecline.gameObject.SetActive(showPrivatePending);
            if (privateLater != null) privateLater.gameObject.SetActive(showPrivatePending);
            Canvas.ForceUpdateCanvases();
            topicScroll.verticalNormalizedPosition = 1;
        }

        private void DeclinePrivateOffer()
        {
            if (playing != null || selected != "lu" || !DeskPage.DeclinePrivate(Game)) return;
            playing = new StoryCatalog.Topic
            {
                id = "",
                character = "lu",
                title = "婉拒追加",
                lines = new[]
                {
                    new StoryCatalog.Line { speaker = "player", text = "这次先不追加。" },
                    new StoryCatalog.Line { speaker = "lu", text = "行，那这笔不登记。" },
                }
            };
            activeLines = playing.lines;
            line = 0;
            topicScroll.gameObject.SetActive(false);
            reply.gameObject.SetActive(false);
            PlayTurn();
        }

        private void HidePrivateControls()
        {
            privateOffer.gameObject.SetActive(false);
            if (privateDecline != null) privateDecline.gameObject.SetActive(false);
            if (privateLater != null) privateLater.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (selected != null && Input.GetKeyDown(KeyCode.Escape)) CloseTalk(true);
        }

        private void RefreshHistory()
        {
            var text = new StringBuilder();
            foreach (var topicId in Game.State.talks)
            {
                var topic = FindTopic(topicId, true);
                if (topic == null) continue;
                if (topic.character == selected)
                    foreach (var old in topic.lines) Append(text, old);
                else if (topic.id == "T06" && selected == "lin")
                    foreach (var old in topic.lines.Skip(4)) Append(text, old);
                else if (topic.id == "T10" && selected == "ding")
                    foreach (var old in topic.lines.Skip(Math.Max(0, topic.lines.Length - 3))) Append(text, old);
            }
            if (liveTranscript.TryGetValue(selected, out var live))
                foreach (var entry in live) Append(text, entry);
            StoryLayout.UpdateScroll(historyScroll, history, text.ToString(), true);
        }

        private void Append(StringBuilder text, StoryCatalog.Line line) =>
            text.Append(StoryLayout.TranscriptLabel(line.speaker, story)).Append("  ").Append(line.text).Append("\n\n");

        private void Record(StoryCatalog.Line completed)
        {
            if (!liveTranscript.TryGetValue(selected, out var live))
            {
                live = new List<StoryCatalog.Line>();
                liveTranscript.Add(selected, live);
            }
            live.Add(completed);
            RefreshHistory();
        }

        private void StartTopic(string id)
        {
            if (playing != null || selected == null || !Available(id)) return;
            playing = FindTopic(id);
            activeLines = playing.lines;
            line = 0;
            topicScroll.gameObject.SetActive(false);
            reply.gameObject.SetActive(false);
            PlayTurn();
        }

        private void PlayTurn()
        {
            if (selected == null || playing == null) return;
            reply.gameObject.SetActive(false);
            if (line >= activeLines.Length) { CompleteTopic(); return; }
            var next = activeLines[line++];
            if (next.speaker == "player")
            {
                Record(next);
                PlayResponse();
            }
            else ShowResponse(next);
        }

        private void PlayResponse()
        {
            if (line >= activeLines.Length) { CompleteTopic(); return; }
            if (activeLines[line].speaker == "player")
            {
                StoryLayout.Label(reply).text = activeLines[line].text + "   ›";
                reply.gameObject.SetActive(true);
                return;
            }
            ShowResponse(activeLines[line++]);
        }

        private void ShowResponse(StoryCatalog.Line response)
        {
            ShowPortrait(response.speaker);
            TypeLine(response, () =>
            {
                Record(response);
                if (line < activeLines.Length && activeLines[line].speaker != "player") StartCoroutine(DelayResponse(playing));
                else PlayResponse();
            });
        }

        private IEnumerator DelayResponse(StoryCatalog.Topic topic)
        {
            yield return StoryLayout.Wait(.42f);
            if (selected != null && playing == topic) PlayResponse();
        }

        private void CompleteTopic()
        {
            var item = playing;
            playing = null;
            activeLines = null;
            if (!string.IsNullOrEmpty(item.id) && !Done(item.id))
            {
                Game.State.talks.Add(item.id);
                var snapshot = saved.viewed.Find(entry => entry.id == item.id);
                if (snapshot == null) saved.viewed.Add(new Snapshot { id = item.id, variant = item.variant });
                var reward = Reward(item.id);
                if (!string.IsNullOrEmpty(reward)) Game.Grant(reward);
                Game.State.interviewData = JsonUtility.ToJson(saved);
                Game.Persist();
            }
            liveTranscript.Remove(selected);
            RefreshHistory();
            RefreshOptions();
        }

        private static string Reward(string id)
        {
            switch (id)
            {
                case "T01": return "zhou-income";
                case "T02": return "zhou-principal";
                case "T03": return "zhou-knowledge";
                case "T04": return "lu-pitch";
                case "T06": return "lin-role";
                case "T19": return "private-invitation";
                default: return "";
            }
        }

        private void TypeLine(StoryCatalog.Line item, Action after)
        {
            if (typer != null) StopCoroutine(typer);
            activeText = item.text;
            typingFinished = after;
            currentText.text = "";
            currentSpeaker.text = StoryLayout.TranscriptLabel(item.speaker, story);
            typer = StartCoroutine(RevealText());
        }

        private IEnumerator RevealText()
        {
            for (int i = 1; i <= activeText.Length; i++)
            {
                currentText.text = activeText.Substring(0, i);
                yield return StoryLayout.Wait(StoryLayout.IsPunctuation(activeText[i - 1]) ? .14f : characterSeconds);
            }
            typer = null;
            FinishType();
        }

        private void RevealLine()
        {
            if (typer == null) return;
            StopCoroutine(typer);
            typer = null;
            FinishType();
        }

        private void FinishType()
        {
            currentText.text = activeText;
            var after = typingFinished;
            typingFinished = null;
            after?.Invoke();
        }
    }
}




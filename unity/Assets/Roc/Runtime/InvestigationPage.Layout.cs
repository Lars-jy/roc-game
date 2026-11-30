using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed partial class InvestigationPage
    {
        static Vector2 V(float x, float y) => new Vector2(x, y);

        static Text Label(Transform parent, string name, string value, int size, Color tint,
            float x0, float y0, float x1, float y1, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var label = RocUi.Text(parent, name, value, size, tint, V(x0, y0), V(x1, y1), anchor);
            label.raycastTarget = false;
            return label;
        }

        static Image Panel(Transform parent, string name, Color tint, float x0, float y0, float x1, float y1)
        {
            var target = RocUi.Panel(parent, name, tint, V(x0, y0), V(x1, y1));
            target.raycastTarget = true;
            return target;
        }

        static Button Btn(Transform parent, string name, string text, int size, float x0, float y0, float x1, float y1, bool paper = false, string sprite = null)
        {
            string useSprite = sprite ?? (paper ? "btn-paper-outline" : "btn-board");
            Color ink = paper ? CardInk : new Color32(214, 212, 197, 255);
            return RocUi.StyledButton(parent, name, text, size, V(x0, y0), V(x1, y1), useSprite, ink);
        }

        NotebookDragHandle Handle(GameObject element, NotebookHandleKind kind, string id = "")
        {
            var handle = element.AddComponent<NotebookDragHandle>();
            handle.page = this;
            handle.kind = kind;
            handle.id = id;
            return handle;
        }

        public void BuildLayout()
        {
            if (viewport != null) return;
#if UNITY_EDITOR
            catalog = !Application.isPlaying ? NotebookCatalogAsset.LoadForEditing() : NotebookCatalogAsset.Load();
#else
            catalog = NotebookCatalogAsset.Load();
#endif
            Panel(transform, "背景", new Color32(17, 18, 19, 255), 0, 0, 1, 1).raycastTarget = false;

            // Header bar matching workbench.css (.workbench-header, height: 86px -> ~.095)
            var header = Panel(transform, "调查工具栏", new Color32(14, 15, 16, 248), 0, .906f, 1, 1).transform;
            Panel(transform, "顶栏边线", new Color32(154, 155, 140, 56), 0, .904f, 1, .906f).raycastTarget = false;
            Label(header, "副标", "第一章 · 问答推理桌", 11, new Color32(147, 150, 139, 255), .016f, .60f, .20f, .90f);
            Label(header, "厅名", "R.O.C", 23, new Color32(230, 228, 215, 255), .016f, .10f, .14f, .64f);
            desk = RocUi.StyledButton(header, "返回桌面", "桌面", 17, V(.43f, .15f), V(.495f, .85f), null, new Color32(156, 160, 150, 255));
            interviews = RocUi.StyledButton(header, "前往访谈", "人物访谈", 17, V(.505f, .15f), V(.595f, .85f), null, new Color32(156, 160, 150, 255));
            quick = RocUi.StyledButton(header, "测试速通", "游戏速通", 15, V(.792f, .22f), V(.852f, .78f), "btn-crimson", new Color32(236, 226, 212, 255));
            report = Btn(header, "调查报告", "调查总结", 15, .860f, .22f, .920f, .78f);
            headerExport = Btn(header, "导出记录顶栏", "导出记录", 15, .928f, .22f, .988f, .78f);

            // Left card library sidebar matching workbench.css (width: 220px -> ~.145)
            var side = Panel(transform, "卡片侧栏", new Color32(15, 16, 17, 245), 0, 0, .145f, .904f).transform;
            Panel(transform, "侧栏边线", new Color32(148, 150, 141, 78), .145f, 0, .146f, .904f).raycastTarget = false;
            Label(side, "卡片标题", "卡片", 16, new Color32(226, 224, 212, 255), .075f, .936f, .60f, .986f);
            libraryCount = Label(side, "归档数量", "11", 13, new Color32(148, 153, 141, 255), .60f, .936f, .925f, .986f, TextAnchor.MiddleRight);
            all = RocUi.StyledButton(side, "筛选全部", "全部", 14, V(.05f, .882f), V(.275f, .930f), null, new Color32(226, 220, 194, 255));
            tasks = RocUi.StyledButton(side, "筛选任务", "任务", 14, V(.275f, .882f), V(.50f, .930f), null, new Color32(138, 144, 130, 255));
            notes = RocUi.StyledButton(side, "筛选线索", "线索", 14, V(.50f, .882f), V(.725f, .930f), null, new Color32(138, 144, 130, 255));
            conclusions = RocUi.StyledButton(side, "筛选结论", "结论", 14, V(.725f, .882f), V(.95f, .930f), null, new Color32(138, 144, 130, 255));
            Panel(side, "筛选底线", new Color32(180, 182, 169, 44), .06f, .878f, .94f, .880f).raycastTarget = false;
            filterUnderline = Panel(side, "筛选红线", new Color32(174, 76, 58, 235), .07f, .876f, .255f, .881f).rectTransform;
            filterUnderline.GetComponent<Image>().raycastTarget = false;
            search = MakeInput(side, "查找卡片", "搜索名称，如周岚、认购协议", 13, .065f, .812f, .935f, .862f, 40, dark: true);
            library = Scroll(side, "归档列表", .055f, .016f, .945f, .794f, 8f);

            // Board canvas with subtle woven charcoal texture (NO square grid lines!)
            var stage = Panel(transform, "可缩放工作台", new Color32(24, 25, 27, 255), .146f, 0, 1, .904f);
            var texSprite = RocUi.Sprite("UI/board-texture");
            if (texSprite != null)
            {
                stage.sprite = texSprite;
                stage.type = Image.Type.Tiled;
                stage.color = Color.white;
            }
            viewport = stage.rectTransform;
            stage.gameObject.AddComponent<RectMask2D>();
            Handle(stage.gameObject, NotebookHandleKind.Surface);

            world = RocUi.Rect(viewport, "调查卡片（可编辑）", Center, Center);
            world.sizeDelta = V(2400, 1500);
            world.anchoredPosition = V(-75f, 0f);
            world.localScale = new Vector3(.80f, .80f, 1f);
            var wireLayer = RocUi.Rect(world, "连接线", Vector2.zero, Vector2.one);
            wires = wireLayer.gameObject.AddComponent<NotebookWireGraphic>();
            wires.raycastTarget = false;

            var nodeList = new List<NotebookCardNode>();
            var questionList = new List<NotebookQuestionView>();
            var taskIndex = 0;
            foreach (var entry in catalog.cards)
            {
                var index = entry.IsTask ? taskIndex++ : -1;
                var node = BuildNode(entry, index, questionList);
                nodeList.Add(node);
                node.gameObject.SetActive(index >= 0 && index < 4);
            }
            nodes = nodeList.ToArray();
            questions = questionList.ToArray();

            // Context bar (top-left of canvas, visible only while linking)
            var ctxBg = RocUi.Sliced(transform, "连线提示条", "btn-board", new Color32(22, 24, 23, 232), V(.160f, .845f), V(.54f, .890f));
            ctxBg.raycastTarget = false;
            linkNoticeBox = ctxBg.gameObject;
            linkNotice = Label(ctxBg.transform, "当前状态", "", 14, new Color32(221, 218, 199, 255), .03f, .05f, .97f, .95f);
            linkNoticeBox.SetActive(false);

            // Compact bottom-right floating controls dock matching workbench.css (.board-controls)
            var dock = RocUi.Sliced(transform, "进度及视图控制", "controls-dock", Color.white, V(.792f, .020f), V(.988f, .072f));
            dock.raycastTarget = true;
            var d = dock.transform;
            zoomOut = Btn(d, "缩小工作台", "−", 16, .022f, .15f, .125f, .85f);
            zoomScale = Label(d, "缩放比例", "80%", 13, new Color32(210, 210, 192, 255), .128f, .10f, .282f, .90f, TextAnchor.MiddleCenter);
            zoomIn = Btn(d, "放大工作台", "＋", 16, .285f, .15f, .388f, .85f);
            fit = Btn(d, "视野适配", "全览", 13, .405f, .15f, .565f, .85f);
            organize = Btn(d, "整理卡片", "整理", 13, .578f, .15f, .738f, .85f);
            resetView = Btn(d, "复位视角", "复位视角", 13, .752f, .15f, .978f, .85f);

            // Bottom-center toast pill matching workbench.css (.toast)
            var toastImg = RocUi.Sliced(transform, "调查通知", "btn-board", new Color32(20, 28, 18, 242), V(.445f, .024f), V(.635f, .076f));
            toastImg.raycastTarget = false;
            toastBox = toastImg.gameObject;
            toastText = Label(toastImg.transform, "调查通知文字", "您有一条新消息", 15, new Color32(221, 214, 184, 255), .06f, .05f, .94f, .95f, TextAnchor.MiddleCenter);
            toastBox.SetActive(false);

            // Top-right task progress panel with 8 rows & crimson progress bars matching investigation-preview.png
            BuildProgressPanel();

            BuildDocumentsAndReport();
            effects = GetComponent<AudioSource>();
            if (effects == null) effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            cardSound = RocUi.Audio("reception/audio/card-tap");
            paperSound = RocUi.Audio("reception/audio/paper-flip");
        }

        void BuildProgressPanel()
        {
            var summaryImg = RocUi.Sliced(transform, "逐卡进度", "progress-panel", Color.white, V(.845f, .448f), V(.988f, .890f));
            summaryImg.raycastTarget = true;
            progressPanelRect = summaryImg.rectTransform;
            var sp = summaryImg.transform;
            progressToggle = RocUi.StyledButton(sp, "折叠", "调查进度", 15, V(.05f, .885f), V(.95f, .985f), null, new Color32(216, 217, 206, 255), TextAnchor.MiddleLeft);
            progressCaret = Label(progressToggle.transform, "折叠三角", "▲", 11, new Color32(183, 185, 169, 255), .80f, 0, .98f, 1, TextAnchor.MiddleRight);
            Panel(sp, "进度分割线", new Color32(198, 199, 181, 48), .05f, .880f, .95f, .884f).raycastTarget = false;

            var listRect = RocUi.Rect(sp, "进度列表", V(.06f, .035f), V(.94f, .865f));
            progressListBox = listRect.gameObject;
            var taskCards = catalog.cards.Where(c => c.IsTask).ToArray();
            progressRows = new ProgressRow[taskCards.Length];
            float step = 1f / Mathf.Max(1, taskCards.Length);
            for (int i = 0; i < taskCards.Length; i++)
            {
                float y1 = 1f - i * step;
                float y0 = y1 - step;
                var row = RocUi.Rect(listRect, "进度 · " + taskCards[i].id, V(0, y0), V(1, y1));
                var title = Label(row, "任务名", taskCards[i].title, 14, new Color32(216, 217, 206, 255), 0, .32f, .68f, .96f, TextAnchor.MiddleLeft);
                var count = Label(row, "计数", "0 / " + taskCards[i].questions.Length, 14, new Color32(213, 214, 202, 255), .68f, .32f, 1f, .96f, TextAnchor.MiddleRight);
                var lockIcon = RocUi.Picture(row, "锁定图标", "UI/lock-icon", V(.84f, .38f), V(.98f, .86f), true);
                lockIcon.raycastTarget = false;
                lockIcon.gameObject.SetActive(false);
                var track = Panel(row, "进度底条", new Color32(126, 130, 118, 72), 0, .12f, 1, .21f);
                track.raycastTarget = false;
                var fill = Panel(track.transform, "进度红条", new Color32(174, 78, 58, 240), 0, 0, 0, 1);
                fill.raycastTarget = false;
                progressRows[i] = new ProgressRow
                {
                    id = taskCards[i].id,
                    title = title,
                    count = count,
                    lockIcon = lockIcon.gameObject,
                    fill = fill.rectTransform
                };
            }
        }

        NotebookCardNode BuildNode(NotebookCardData entry, int index, List<NotebookQuestionView> views)
        {
            if (entry.IsTask) return BuildTaskPolaroidNode(entry, index, views);
            return BuildSupportCardNode(entry);
        }

        NotebookCardNode BuildTaskPolaroidNode(NotebookCardData entry, int index, List<NotebookQuestionView> views)
        {
            const float cardW = 250f;
            const float polaroidH = 276f;
            var detailHeight = entry.questions.Sum(QuestionHeight) + 10f;
            var totalHeight = polaroidH + detailHeight - 3f;

            var rootObj = new GameObject($"卡片 · {entry.title}", typeof(RectTransform));
            var rect = rootObj.GetComponent<RectTransform>();
            rect.SetParent(world, false);
            rect.anchorMin = rect.anchorMax = Center;
            rect.pivot = V(.5f, 1f);
            rect.sizeDelta = V(cardW, totalHeight);
            rect.anchoredPosition = index >= 0
                ? V(-520 + 305 * (index % 4), 400 - 670 * (index / 4))
                : V(25, -50);

            var entryNode = rootObj.AddComponent<NotebookCardNode>();
            entryNode.id = entry.id;

            // Lower question sheet first (behind upper polaroid sheet, slightly narrower 95.2%)
            var qSheet = RocUi.Sliced(rect, "问题纸片", "question-sheet", Color.white, V(.024f, 0f), V(.976f, detailHeight / totalHeight));
            qSheet.raycastTarget = true;
            Handle(qSheet.gameObject, NotebookHandleKind.Card, entry.id);

            float topY = detailHeight - 4f;
            for (int qi = 0; qi < entry.questions.Length; qi++)
            {
                var question = entry.questions[qi];
                float qh = QuestionHeight(question);
                float y1 = topY / detailHeight;
                float y0 = (topY - qh) / detailHeight;
                if (qi > 0)
                    Panel(qSheet.transform, "分割线", new Color32(108, 117, 80, 56), .03f, y1 - 1.5f / detailHeight, .97f, y1).raycastTarget = false;
                var row = RocUi.Rect(qSheet.transform, "问题 · " + question.prompt, V(0f, y0), V(1f, y1));
                views.Add(BuildQuestion(row, question));
                topY -= qh;
            }

            // Upper Polaroid photograph paper (549:607 -> 250x276)
            float pBottom = (totalHeight - polaroidH) / totalHeight;
            var polaroid = RocUi.Sliced(rect, "拍立得相纸", "polaroid-top", Color.white, V(0f, pBottom), Vector2.one);
            polaroid.raycastTarget = true;
            Handle(polaroid.gameObject, NotebookHandleKind.Card, entry.id);

            // Huge square photograph centered inside Polaroid (left: 8.5%, top: 5.0%, 83% wide = 207x207)
            var photoFrame = Panel(polaroid.transform, "照片框", new Color32(34, 38, 33, 255), .085f, .205f, .915f, .950f);
            photoFrame.gameObject.AddComponent<RectMask2D>();
            var photoBtn = photoFrame.gameObject.AddComponent<Button>();
            photoBtn.targetGraphic = photoFrame;
            var pColors = photoBtn.colors;
            pColors.normalColor = Color.white;
            pColors.highlightedColor = new Color32(255, 250, 236, 255);
            pColors.pressedColor = new Color32(224, 218, 200, 255);
            photoBtn.colors = pColors;
            entryNode.read = photoBtn;
            if (!string.IsNullOrEmpty(entry.art))
            {
                var pic = RocUi.Picture(photoFrame.transform, "调查照片", entry.art, Vector2.zero, Vector2.one, false);
                pic.raycastTarget = false;
                var fitter = pic.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                if (pic.sprite != null && pic.sprite.rect.height > 0)
                    fitter.aspectRatio = pic.sprite.rect.width / pic.sprite.rect.height;
                // Anchor near top for person portraits so faces are framed perfectly
                if (entry.id == "zhou" || entry.id == "lu" || entry.id == "lin")
                    pic.rectTransform.pivot = V(.5f, .88f);
            }

            // Bold centered title in bottom 20% of Polaroid
            var cardTitle = Label(polaroid.transform, "卡片名称", entry.title, 23, new Color32(32, 36, 29, 255), .05f, .02f, .95f, .205f, TextAnchor.MiddleCenter);
            cardTitle.fontStyle = FontStyle.Bold;
            cardTitle.resizeTextForBestFit = true;
            cardTitle.resizeTextMinSize = 16;
            cardTitle.resizeTextMaxSize = 23;

            // Top-LEFT 3D thumbtack pin (blue for person tasks, red for case tasks!)
            bool isPerson = entry.id == "zhou" || entry.id == "lu" || entry.id == "lin";
            var pin = RocUi.Picture(polaroid.transform, "证据插口", isPerson ? "UI/pin-blue" : "UI/pin-red", V(.028f, .898f), V(.118f, .978f), true);
            pin.raycastTarget = true;
            Handle(pin.gameObject, NotebookHandleKind.Evidence, entry.id);
            entryNode.port = pin.rectTransform;

            // Red circular double-ring completion stamp overlapping bottom-right of Polaroid
            var stamp = RocUi.Picture(polaroid.transform, "核对完成章", "UI/stamp-complete", V(.70f, -.04f), V(1.03f, .25f), true);
            stamp.raycastTarget = false;
            stamp.gameObject.SetActive(false);
            entryNode.stampImage = stamp;

            return entryNode;
        }

        NotebookCardNode BuildSupportCardNode(NotebookCardData entry)
        {
            bool isNote = entry.type == "note" || entry.type == "conclusion";
            float cardW = isNote ? 228f : 168f;
            float cardH = isNote ? 142f : 206f;

            var body = RocUi.Sliced(world, $"卡片 · {entry.title}", "polaroid-top", Color.white, Center, Center);
            body.raycastTarget = true;
            var rect = body.rectTransform;
            rect.pivot = V(.5f, 1f);
            rect.sizeDelta = V(cardW, cardH);
            rect.anchoredPosition = V(25, -50);

            var entryNode = rect.gameObject.AddComponent<NotebookCardNode>();
            entryNode.id = entry.id;
            Handle(rect.gameObject, NotebookHandleKind.Card, entry.id);

            if (isNote)
            {
                var title = Label(rect, "卡片名称", entry.title, 18, new Color32(46, 53, 40, 255), .12f, .52f, .94f, .92f, TextAnchor.MiddleCenter);
                title.fontStyle = FontStyle.Bold;
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 13;
                title.resizeTextMaxSize = 18;
                var sub = Label(rect, "摘要", string.IsNullOrEmpty(entry.subtitle) ? entry.category : entry.subtitle, 13, new Color32(94, 88, 74, 255), .07f, .24f, .93f, .52f, TextAnchor.MiddleCenter);
                sub.resizeTextForBestFit = true;
                sub.resizeTextMinSize = 11;
                sub.resizeTextMaxSize = 13;
                Panel(rect, "底线", new Color32(98, 110, 79, 44), .06f, .21f, .94f, .22f).raycastTarget = false;
                entryNode.read = RocUi.StyledButton(rect, "查看档案", "查看", 13, V(.44f, .03f), V(.70f, .20f), null, new Color32(88, 100, 76, 255));
                entryNode.remove = RocUi.StyledButton(rect, "收回卡片", "收回", 13, V(.70f, .03f), V(.94f, .20f), null, new Color32(118, 72, 56, 255));
            }
            else
            {
                var frame = Panel(rect, "照片框", new Color32(214, 205, 187, 255), .08f, .36f, .92f, .92f);
                frame.gameObject.AddComponent<RectMask2D>();
                var photoBtn = frame.gameObject.AddComponent<Button>();
                photoBtn.targetGraphic = frame;
                entryNode.read = photoBtn;
                if (!string.IsNullOrEmpty(entry.art))
                {
                    var pic = RocUi.Picture(frame.transform, "调查照片", entry.art, Vector2.zero, Vector2.one, false);
                    pic.raycastTarget = false;
                    var fitter = pic.gameObject.AddComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    if (pic.sprite != null && pic.sprite.rect.height > 0)
                        fitter.aspectRatio = pic.sprite.rect.width / pic.sprite.rect.height;
                }
                else
                {
                    var docImg = RocUi.Picture(frame.transform, "文档缩略", "UI/doc-thumb", Vector2.zero, Vector2.one, false);
                    docImg.raycastTarget = false;
                    var miniTitle = Label(frame.transform, "文档纸题", entry.title, 14, new Color32(48, 56, 42, 255), .10f, .52f, .90f, .86f, TextAnchor.MiddleCenter);
                    miniTitle.fontStyle = FontStyle.Bold;
                    miniTitle.resizeTextForBestFit = true;
                    miniTitle.resizeTextMinSize = 10;
                    miniTitle.resizeTextMaxSize = 14;
                }
                var title = Label(rect, "卡片名称", entry.title, 14, new Color32(40, 43, 35, 255), .06f, .16f, .94f, .35f, TextAnchor.MiddleCenter);
                title.fontStyle = FontStyle.Bold;
                title.resizeTextForBestFit = true;
                title.resizeTextMinSize = 11;
                title.resizeTextMaxSize = 14;
                Panel(rect, "底线", new Color32(98, 110, 79, 44), .06f, .15f, .94f, .16f).raycastTarget = false;
                entryNode.remove = RocUi.StyledButton(rect, "收回卡片", "收回", 12, V(.64f, .02f), V(.94f, .15f), null, new Color32(118, 72, 56, 255));
            }

            // Top-LEFT yellow thumbtack pin for non-task support cards
            var pin = RocUi.Picture(rect, "证据插口", "UI/pin-yellow", V(.03f, .86f), V(.155f, .97f), true);
            pin.raycastTarget = true;
            Handle(pin.gameObject, NotebookHandleKind.Evidence, entry.id);
            entryNode.port = pin.rectTransform;
            return entryNode;
        }

        static float QuestionHeight(NotebookQuestionData q)
        {
            if (q.type == "number") return q.fields.Length > 1 ? 128f : 104f;
            if (q.type == "boolean") return 112f;
            return 72f;
        }

        NotebookQuestionView BuildQuestion(Transform parent, NotebookQuestionData source)
        {
            var view = parent.gameObject.AddComponent<NotebookQuestionView>();
            view.id = source.id;
            var hasInput = source.type != "link";

            // Left round bullet dot (hidden when correct) + left red checkmark (shown when correct)
            var dot = Label(parent, "小圆点", "•", 13, new Color32(48, 52, 42, 255), .024f, hasInput ? .73f : .58f, .10f, .94f, TextAnchor.MiddleCenter);
            view.bullet = dot.gameObject;
            view.checkMark = Label(parent, "正确勾", "✓", 14, new Color32(151, 81, 63, 255), .024f, hasInput ? .72f : .56f, .10f, .94f, TextAnchor.MiddleCenter);
            view.checkMark.fontStyle = FontStyle.Bold;
            view.checkMark.gameObject.SetActive(false);

            // Clean question text (left aligned after bullet, room for right port pin)
            float promptBot = source.type == "number" ? (source.fields.Length > 1 ? .66f : .58f)
                : source.type == "boolean" ? .58f : .40f;
            var title = Label(parent, "题目", source.prompt, 14, new Color32(48, 56, 42, 255), .105f, promptBot, .855f, .94f, TextAnchor.UpperLeft);
            title.lineSpacing = 1.05f;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 11;
            title.resizeTextMaxSize = 14;
            view.promptText = title;

            // Right round 3D port pin matching reference-card.css (.question-port)
            string qPin = source.type == "link" ? "UI/pin-blue" : "UI/pin-yellow";
            float pinBot = hasInput ? .71f : .54f;
            float pinTop = hasInput ? .89f : .81f;
            var port = RocUi.Picture(parent, "连线端点", qPin, V(.875f, pinBot), V(.962f, pinTop), true);
            port.raycastTarget = true;
            Handle(port.gameObject, NotebookHandleKind.Question, source.id);
            view.port = port.rectTransform;
            view.portImage = port;

            // Linked evidence chip pill at bottom (hidden until linked)
            float chipTop = hasInput ? .24f : .38f;
            var chip = RocUi.Sliced(parent, "已连标签", "chip-tag", Color.white, V(.105f, .05f), V(.86f, chipTop));
            chip.raycastTarget = false;
            view.chipBox = chip.gameObject;
            view.connections = Label(chip.transform, "已连档案", "", 11, new Color32(78, 86, 68, 255), .04f, 0, .84f, 1, TextAnchor.MiddleLeft);
            view.connections.resizeTextForBestFit = true;
            view.connections.resizeTextMinSize = 9;
            view.connections.resizeTextMaxSize = 11;
            view.disconnect = RocUi.StyledButton(chip.transform, "断开连线", "×", 13, V(.84f, 0), V(1f, 1), null, new Color32(123, 76, 58, 255));
            chip.gameObject.SetActive(false);

            if (source.type == "boolean")
            {
                view.no = RocUi.StyledButton(parent, "答案否", "×", 17, V(.105f, .29f), V(.245f, .54f), "btn-bool-idle", new Color32(90, 97, 82, 255));
                view.yes = RocUi.StyledButton(parent, "答案是", "✔", 16, V(.275f, .29f), V(.415f, .54f), "btn-bool-idle", new Color32(90, 97, 82, 255));
            }

            view.numbers = new InputField[source.fields.Length];
            for (var index = 0; index < source.fields.Length; index++)
            {
                var field = source.fields[index];
                float rowY0, rowY1;
                if (source.fields.Length == 1) { rowY0 = .30f; rowY1 = .54f; }
                else { rowY1 = .64f - index * .20f; rowY0 = rowY1 - .175f; }
                Label(parent, "字段名 " + field.id, field.label, 12, new Color32(72, 76, 64, 255), .105f, rowY0, .33f, rowY1, TextAnchor.MiddleLeft);
                var input = MakeNumberInput(parent, "输入 " + field.id, .34f, rowY0, .66f, rowY1);
                Label(parent, "单位 " + field.id, field.unit, 12, new Color32(72, 76, 64, 255), .68f, rowY0, .84f, rowY1, TextAnchor.MiddleLeft);
                view.numbers[index] = input;
            }
            return view;
        }

        static InputField MakeNumberInput(Transform parent, string name, float x0, float y0, float x1, float y1)
        {
            var bg = RocUi.Sliced(parent, name, "number-input-bg", Color.white, V(x0, y0), V(x1, y1));
            bg.raycastTarget = true;
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            var text = Label(bg.transform, "输入文字", "", 13, new Color32(47, 42, 35, 255), .06f, .04f, .92f, .96f, TextAnchor.MiddleRight);
            text.supportRichText = false;
            var hint = Label(bg.transform, "占位说明", "", 12, new Color32(130, 120, 102, 160), .06f, .04f, .92f, .96f, TextAnchor.MiddleRight);
            field.textComponent = text;
            field.placeholder = hint;
            field.characterLimit = 12;
            field.lineType = InputField.LineType.SingleLine;
            field.keyboardType = TouchScreenKeyboardType.NumbersAndPunctuation;
            field.customCaretColor = true;
            field.caretColor = CardInk;
            return field;
        }

        void BuildLibraryRow(NotebookCardData entry)
        {
            var onDesk = cardsOnBoard[entry.id].gameObject.activeSelf;
            var element = RocUi.Sliced(library, "索引 · " + entry.title, "btn-board",
                onDesk ? new Color32(238, 232, 214, 255) : new Color32(185, 190, 180, 215), Vector2.zero, Vector2.one);
            element.raycastTarget = true;
            var item = element.gameObject.AddComponent<LayoutElement>();
            item.preferredHeight = 62;

            // Left crimson/gold vertical bar when placed on desk (matching .library-card.placed)
            if (onDesk)
                Panel(element.transform, "已放红条", new Color32(174, 76, 58, 240), 0f, .03f, .018f, .97f).raycastTarget = false;

            // Left 42x50 framed thumbnail (photo OR miniature lined document sheet!)
            var frame = Panel(element.transform, "缩略框", new Color32(204, 200, 186, 255), .045f, .10f, .265f, .90f);
            frame.raycastTarget = false;
            frame.gameObject.AddComponent<RectMask2D>();
            if (!string.IsNullOrEmpty(entry.art))
            {
                var thumbnail = RocUi.Picture(frame.transform, "缩略图", entry.art, V(.06f, .06f), V(.94f, .94f), false);
                thumbnail.raycastTarget = false;
            }
            else
            {
                var docThumb = RocUi.Picture(frame.transform, "文档缩略", "UI/doc-thumb", Vector2.zero, Vector2.one, false);
                docThumb.raycastTarget = false;
                var mini = Label(frame.transform, "微缩题", entry.title, 7, new Color32(47, 42, 35, 255), .08f, .52f, .92f, .88f, TextAnchor.MiddleCenter);
                mini.resizeTextForBestFit = true;
                mini.resizeTextMinSize = 6;
                mini.resizeTextMaxSize = 8;
            }

            var title = Label(element.transform, "档案名称", entry.title, 13, new Color32(215, 214, 200, 255), .30f, .44f, .84f, .90f);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 11;
            title.resizeTextMaxSize = 13;
            Label(element.transform, "档案类型", entry.category, 11, new Color32(132, 140, 124, 255), .30f, .08f, .82f, .42f);
            Label(element.transform, "放置标记", onDesk ? "❖" : "+", 14, onDesk ? new Color32(180, 184, 168, 220) : new Color32(208, 189, 112, 255), .85f, .20f, .97f, .80f, TextAnchor.MiddleCenter);
            Handle(element.gameObject, NotebookHandleKind.Library, entry.id);
        }
    }
}

using System;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed partial class DeskPage
    {
        static readonly Color Ivory = new Color32(229, 223, 208, 255);
        static readonly Color DimGold = new Color32(165, 159, 144, 255);
        static readonly Color PaperInk = new Color32(47, 42, 35, 255);
        static readonly Color RedThread = new Color32(159, 68, 51, 255);

        [Serializable]
        sealed class TileGraphic
        {
            public GameObject node;
            public Image face;
            public Image icon;
            public Text label;
            public Button button;
        }

        [SerializeField] Text[] timeline = new Text[4];
        [SerializeField] Image[] timelineTicks = new Image[4];
        [SerializeField] Image timelineProgress;
        [SerializeField] Text cashText, earningsText, receiptStatus, receiptName, talkStatus, toast;
        [SerializeField] Image talkDot;
        [SerializeField] Button account, receipts, boardLink, interviewLink, talkLink, tutorial;
        [SerializeField] Button monthAction, restart, continueInvestigation, remove, undo, shuffle, fastClear;
        [SerializeField] Text removeBadge, undoBadge, shuffleBadge;
        [SerializeField] RectTransform field, tray, reserve;
        [SerializeField] TileGraphic[] pileTiles, trayTiles, reserveTiles;

        // Contract / Month / Tutorial modal
        [SerializeField] GameObject modal;
        [SerializeField] RectTransform modalPaper;
        [SerializeField] Text modalTitle, modalKicker, modalText, modalError;
        [SerializeField] RectTransform modalContent;
        [SerializeField] ScrollRect modalScroll;
        [SerializeField] Button closeModal;
        [SerializeField] Button[] modalActions;
        [SerializeField] Text[] modalActionLabels;
        [SerializeField] InputField amountInput, reasonInput;
        [SerializeField] Image modalImage;

        // Archive PDF / Table Reader modal (#paper-reader)
        [SerializeField] GameObject archiveModal;
        [SerializeField] Text archiveTitle, archiveHintText;
        [SerializeField] RectTransform archiveBody;
        [SerializeField] ScrollRect archiveScroll;
        [SerializeField] Button archiveClose, archiveHintBtn, archiveNextBtn, archiveBoardBtn, archiveResetBtn;

        [SerializeField] Sprite defaultFace, hiddenFace;
        [SerializeField] Sprite[] faceSprites;

        static Vector2 At(float x, float y) => new Vector2(x, y);
        static RectTransform R(Transform parent, string name, float x1, float y1, float x2, float y2) =>
            RocUi.Rect(parent, name, At(x1, y1), At(x2, y2));
        static Image P(Transform parent, string name, Color tint, float x1, float y1, float x2, float y2)
        {
            var panel = RocUi.Panel(parent, name, tint, At(x1, y1), At(x2, y2));
            panel.raycastTarget = false;
            return panel;
        }
        static Image Art(Transform parent, string name, string art, float x1, float y1, float x2, float y2, bool aspect = true)
        {
            var image = RocUi.Picture(parent, name, art, At(x1, y1), At(x2, y2), aspect);
            image.raycastTarget = false;
            return image;
        }
        static Text T(Transform parent, string name, string content, int size, Color tint, float x1, float y1, float x2, float y2, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var text = RocUi.Text(parent, name, content, size, tint, At(x1, y1), At(x2, y2), align);
            text.raycastTarget = false;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }
        static Button B(Transform parent, string name, string caption, int size, float x1, float y1, float x2, float y2, string sprite = "btn-dark")
        {
            return RocUi.StyledButton(parent, name, caption, size, At(x1, y1), At(x2, y2), sprite, Ivory);
        }

        public void BuildLayout()
        {
            defaultFace = RocUi.Sprite("desk/tile-face");
            hiddenFace = RocUi.Sprite("desk/tile-back");
            faceSprites = new Sprite[DeskBoardRules.FaceIds.Length];
            for (var i = 0; i < faceSprites.Length; i++)
                faceSprites[i] = RocUi.Sprite("desk/tiles/" + DeskBoardRules.FaceIds[i]);

            P(transform, "环境底色", new Color32(17, 16, 15, 255), 0, 0, 1, 1);
            Art(transform, "原画 · 收件窗口与桌面", "receipt-window-v1/workstation-still-v5", 0, 0, 1, 1, false)
                .color = new Color(.70f, .67f, .62f);
            P(transform, "顶部遮光", new Color32(5, 7, 9, 185), 0, .90f, 1, 1);
            P(transform, "底部遮光", new Color32(4, 6, 9, 175), 0, 0, 1, .11f);

            // Top-left brand matching 调查桌面.png (第一章 / R.O.C + short crimson underline)
            T(transform, "章名", "第 一 章", 13, new Color32(156, 157, 148, 255), .035f, .962f, .16f, .986f, TextAnchor.MiddleLeft);
            T(transform, "标题", "R . O . C", 28, Ivory, .035f, .916f, .20f, .960f, TextAnchor.MiddleLeft);
            P(transform, "品牌红线", RocUi.Red, .035f, .909f, .056f, .912f);
            BuildTimeline();

            tutorial = B(transform, "教学", "教学", 21, .91f, .915f, .972f, .978f, null);
            tutorial.GetComponentInChildren<Text>().color = new Color32(234, 213, 180, 255);

            account = B(transform, "查看资金流水", "", 20, .37f, .815f, .57f, .902f, null);
            T(account.transform, "可用现金标签", "可用现金", 16, new Color32(179, 175, 157, 255), 0, 0, .34f, 1, TextAnchor.MiddleRight);
            cashText = T(account.transform, "可用现金数值", "¥ 10,000", 36, new Color32(228, 208, 161, 255), .37f, 0, 1, 1, TextAnchor.MiddleLeft);
            var earnings = R(transform, "累计收益", .58f, .815f, .79f, .902f);
            T(earnings, "收益标签", "累计收益", 16, new Color32(179, 175, 157, 255), 0, 0, .34f, 1, TextAnchor.MiddleRight);
            earningsText = T(earnings, "收益数值", "¥ 0", 36, new Color32(193, 198, 167, 255), .37f, 0, 1, 1, TextAnchor.MiddleLeft);

            field = R(transform, "牌墙 · 240 张可编辑卡片", .282f, .243f, .882f, .817f);
            pileTiles = new TileGraphic[DeskBoardRules.Positions.Length];
            foreach (var id in DeskBoardRules.LayerOrder)
            {
                var cell = DeskBoardRules.Positions[id];
                float x = (float)(cell.X / DeskBoardRules.LogicalWidth);
                float y = 1 - (float)(cell.Y / DeskBoardRules.LogicalHeight);
                float w = (float)(.98 / DeskBoardRules.LogicalWidth);
                float h = (float)(.98 / DeskBoardRules.LogicalHeight);
                pileTiles[id] = MakeTile(field, "牌 " + (id + 1).ToString("D3") + " · " + cell.Region,
                    x, y - h, x + w, y, true);
            }

            tray = R(transform, "七格牌槽", .365f, .131f, .775f, .225f);
            trayTiles = new TileGraphic[7];
            for (var i = 0; i < trayTiles.Length; i++)
            {
                float left = i / 7f;
                float right = (i + .92f) / 7f;
                P(tray, "底槽 " + (i + 1), new Color32(4, 9, 12, 175), left, 0, right, 1);
                trayTiles[i] = MakeTile(tray, "牌槽 " + (i + 1), left + .006f, .03f, right - .006f, .968f, false);
            }
            reserve = R(transform, "移出的牌", .22f, .148f, .345f, .212f);
            reserveTiles = new TileGraphic[3];
            for (var i = 0; i < reserveTiles.Length; i++)
                reserveTiles[i] = MakeTile(reserve, "取回 " + (i + 1), i / 3f, 0, (i + .88f) / 3f, 1, true);

            // Tool bar with brass vector icons & circular count badges matching 调查桌面.png
            remove = MakeToolButton("移出三张", "UI/icon-remove", .395f, .498f, out removeBadge);
            undo = MakeToolButton("撤回", "UI/icon-undo", .510f, .590f, out undoBadge);
            shuffle = MakeToolButton("洗牌", "UI/icon-shuffle", .600f, .680f, out shuffleBadge);
            fastClear = B(transform, "速通牌局", "速通牌局", 16, .690f, .062f, .765f, .106f, "btn-fast");
            fastClear.GetComponentInChildren<Text>().color = new Color32(222, 202, 147, 255);

            // Bottom-left restart matching 调查桌面.png ("重开（只赚钱，无调查资料）")
            restart = B(transform, "重开本月现金牌局", "", 19, .035f, .038f, .265f, .094f, null);
            T(restart.transform, "重开主字", "重开", 22, new Color32(195, 177, 139, 255), 0, 0, .24f, 1, TextAnchor.MiddleLeft);
            T(restart.transform, "重开副字", "（只赚钱，无调查资料）", 14, new Color32(169, 157, 131, 255), .21f, 0, 1, 1, TextAnchor.MiddleLeft);
            continueInvestigation = B(transform, "继续调查", "继续调查", 19, .035f, .098f, .155f, .142f, null);
            continueInvestigation.GetComponentInChildren<Text>().color = new Color32(214, 195, 154, 255);

            // Bottom-right month action matching 调查桌面.png (dark translucent + thin brass/red border)
            monthAction = B(transform, "月度操作", "本月合同", 19, .886f, .042f, .966f, .098f, "btn-month");
            monthAction.GetComponentInChildren<Text>().color = new Color32(216, 199, 158, 255);

            // Right arrow triangle matching 调查桌面.png
            interviewLink = B(transform, "进入人物访谈", "", 1, .958f, .455f, .990f, .545f, null);
            var arrowImg = Art(interviewLink.transform, "右箭头", "UI/arrow-right", .15f, .18f, .85f, .82f, true);
            arrowImg.color = new Color32(215, 210, 195, 255);

            BuildBoardLink();
            BuildReceipts();
            toast = T(transform, "桌面通知", "", 18, new Color32(225, 218, 194, 255), .31f, .228f, .812f, .270f);

            BuildModal();
            BuildArchiveModal();
            BuildContracts();
        }

        Button MakeToolButton(string caption, string iconSprite, float x1, float x2, out Text badgeText)
        {
            var btn = B(transform, caption, "", 16, x1, .060f, x2, .108f, null);
            Art(btn.transform, "图标", iconSprite, .02f, .18f, .25f, .82f, true);
            T(btn.transform, "文字", caption, 16, new Color32(197, 191, 168, 255), .26f, 0, .77f, 1, TextAnchor.MiddleLeft);
            var circle = Art(btn.transform, "计数底", "UI/circle-badge", .77f, .22f, .98f, .78f, true);
            badgeText = T(circle.transform, "计数", "1", 12, new Color32(216, 202, 163, 255), 0, 0, 1, 1);
            return btn;
        }

        void BuildTimeline()
        {
            var parent = R(transform, "调查时间线 · 四至七月", .38f, .918f, .79f, .986f);
            P(parent, "基线", new Color32(135, 131, 115, 110), .125f, .22f, .875f, .24f);
            timelineProgress = P(parent, "进度线", new Color32(195, 170, 115, 235), .125f, .22f, .125f, .24f);
            for (var i = 0; i < 4; i++)
            {
                float left = i / 4f;
                timeline[i] = T(parent, "月份 " + (i + 4), (i + 4) + "月", 19, i == 0 ? Ivory : DimGold,
                    left, .34f, left + .25f, .98f);
                timelineTicks[i] = P(parent, "刻度 " + (i + 4), DimGold, left + .123f, .10f, left + .127f, .32f);
            }
        }

        TileGraphic MakeTile(Transform parent, string name, float x1, float y1, float x2, float y2, bool clickable)
        {
            var frame = P(parent, name, Color.white, x1, y1, x2, y2);
            frame.sprite = defaultFace;
            frame.raycastTarget = clickable;
            var tile = new TileGraphic
            {
                node = frame.gameObject,
                face = frame,
                icon = Art(frame.transform, "图标", "desk/tiles/folder", .17f, .26f, .83f, .90f),
                label = T(frame.transform, "类别", "档案", 11, new Color32(83, 78, 61, 255), .04f, .06f, .96f, .28f)
            };
            if (clickable)
            {
                tile.button = frame.gameObject.AddComponent<Button>();
                tile.button.targetGraphic = frame;
                tile.button.transition = Selectable.Transition.None;
            }
            return tile;
        }

        void BuildBoardLink()
        {
            boardLink = B(transform, "打开调查板", "", 17, .805f, .66f, .945f, .855f, null);
            boardLink.transform.localRotation = Quaternion.Euler(0, 0, -3f);
            boardLink.image.color = new Color32(74, 54, 36, 255);
            var chalk = P(boardLink.transform, "木框内板", new Color32(18, 36, 32, 255), .042f, .056f, .958f, .944f).transform;
            P(chalk, "纸张", new Color32(184, 176, 155, 255), .087f, .116f, .357f, .348f);
            PinPhoto(chalk, "陆衡照片", "investigation-v1/lu-v1", .11f, .48f, .372f, .907f, 9);
            PinPhoto(chalk, "周岚照片", "investigation-v1/zhou-v1", .631f, .482f, .889f, .905f, -8);
            PinPhoto(chalk, "林乔照片", "investigation-v1/lin-v1", .399f, .147f, .66f, .571f, 3);
            DrawThread(chalk, At(.24f, .756f), At(.758f, .763f));
            DrawThread(chalk, At(.24f, .756f), At(.54f, .396f));
            DrawThread(chalk, At(.758f, .763f), At(.54f, .396f));
            DrawThread(chalk, At(.201f, .257f), At(.54f, .396f));
            T(chalk, "牌板标签", "调查板", 15, new Color32(187, 187, 163, 255), .62f, .03f, .95f, .22f, TextAnchor.MiddleRight);
        }

        static void PinPhoto(Transform parent, string name, string art, float x1, float y1, float x2, float y2, float rotation)
        {
            var image = P(parent, name + "纸框", new Color32(199, 192, 173, 255), x1, y1, x2, y2);
            image.rectTransform.localRotation = Quaternion.Euler(0, 0, rotation);
            Art(image.transform, name, art, .07f, .16f, .93f, .94f, false)
                .color = new Color(.78f, .76f, .70f);
        }

        static void DrawThread(Transform parent, Vector2 from, Vector2 to)
        {
            var start = Vector2.Scale(from, new Vector2(204, 152));
            var end = Vector2.Scale(to, new Vector2(204, 152));
            var mid = (from + to) / 2;
            var line = P(parent, "红线", RedThread, mid.x, mid.y, mid.x, mid.y).rectTransform;
            line.sizeDelta = new Vector2(Vector2.Distance(start, end), 2.1f);
            line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(end.y - start.y, end.x - start.x) * Mathf.Rad2Deg);
            Art(parent, "红图钉", "UI/pin-red", from.x - .022f, from.y - .03f, from.x + .022f, from.y + .03f, true);
            Art(parent, "红图钉", "UI/pin-red", to.x - .022f, to.y - .03f, to.x + .022f, to.y + .03f, true);
        }

        void BuildReceipts()
        {
            // Perspective trapezoid receipt sheet resting on the wooden counter ABOVE "收件窗口", matching 调查桌面.png!
            receipts = B(transform, "收件纸张", "", 16, .092f, .240f, .232f, .465f, null);
            receipts.image.sprite = RocUi.Sprite("UI/desk-receipt-sheet");
            receipts.image.type = Image.Type.Simple;
            receipts.image.preserveAspect = true;
            receipts.image.color = Color.white;
            T(receipts.transform, "资料章", "金鼎财富", 14, new Color32(93, 87, 80, 255), .16f, .76f, .84f, .91f);
            receiptName = T(receipts.transform, "收件标题", "待取件", 13, new Color32(118, 84, 71, 255), .14f, .10f, .62f, .26f, TextAnchor.MiddleLeft);

            T(transform, "收件窗口字幕", "收件窗口", 17, new Color32(201, 194, 178, 255), .026f, .158f, .135f, .202f, TextAnchor.MiddleLeft);
            receiptStatus = T(transform, "待取件数值", "待取件 0", 14, new Color32(184, 176, 160, 255), .135f, .158f, .235f, .202f, TextAnchor.MiddleRight);
            talkLink = B(transform, "打开待谈话", "", 14, .145f, .122f, .235f, .162f, null);
            talkDot = Art(talkLink.transform, "待谈话提示点", "UI/pin-red", .02f, .34f, .14f, .66f, true);
            talkStatus = T(talkLink.transform, "待谈话数值", "待谈话 0", 14, new Color32(184, 176, 160, 255), .16f, 0, 1, 1, TextAnchor.MiddleRight);
        }

        void BuildModal()
        {
            var layer = P(transform, "合同、流水、资料弹窗", new Color32(2, 4, 5, 192), 0, 0, 1, 1);
            layer.raycastTarget = true;
            modal = layer.gameObject;
            var paperImg = RocUi.Sliced(layer.transform, "可编辑纸页", "paper-sheet", Color.white, At(.285f, .055f), At(.715f, .945f));
            paperImg.raycastTarget = true;
            modalPaper = paperImg.rectTransform;
            var paper = paperImg.transform;

            P(paper, "标题分割纸线", new Color32(130, 116, 91, 225), .06f, .815f, .94f, .818f);
            modalKicker = T(paper, "案卷编号", "业务编号：WY-2026-0401", 15, new Color32(107, 96, 79, 255), .07f, .918f, .88f, .968f, TextAnchor.MiddleCenter);
            modalTitle = T(paper, "文书标题", "稳盈计划 · 投资产品认购单", 30, PaperInk, .07f, .832f, .93f, .916f, TextAnchor.MiddleCenter);
            closeModal = B(paper, "收起文书", "×", 30, .90f, .91f, .975f, .975f, null);
            closeModal.GetComponentInChildren<Text>().color = PaperInk;

            var scroller = R(paper, "卷宗正文滚动区", .075f, .225f, .925f, .80f);
            modalScroll = scroller.gameObject.AddComponent<ScrollRect>();
            var viewport = R(scroller, "正文可视窗口", 0, 0, 1, 1);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            modalContent = R(viewport, "可滚动正文", 0, 1, 1, 1);
            modalContent.pivot = At(.5f, 1);
            modalContent.anchoredPosition = Vector2.zero;
            modalContent.sizeDelta = new Vector2(0, 400);
            modalText = T(modalContent, "正文文本", "", 21, PaperInk, 0, 0, .99f, 1, TextAnchor.UpperLeft);
            modalText.horizontalOverflow = HorizontalWrapMode.Wrap;
            modalText.verticalOverflow = VerticalWrapMode.Overflow;
            modalText.supportRichText = false;
            modalText.lineSpacing = 1.28f;
            modalScroll.viewport = viewport;
            modalScroll.content = modalContent;
            modalScroll.horizontal = false;
            modalScroll.movementType = ScrollRect.MovementType.Clamped;
            modalScroll.scrollSensitivity = 45;
            modalImage = Art(paper, "卷宗原图", "tutorial/01", .04f, .16f, .96f, .80f);
            modalError = T(paper, "确认提示", "", 16, new Color32(138, 48, 38, 255),
                .075f, .155f, .925f, .212f, TextAnchor.MiddleLeft);
            amountInput = MakeInput(paper, "办理金额", "填写金额（元）", .075f, .235f, .46f, .325f, true);
            reasonInput = MakeInput(paper, "退出理由", "填写退出理由", .48f, .235f, .925f, .325f, false);
            modalActions = new Button[3];
            modalActionLabels = new Text[3];
            for (var i = 0; i < 3; i++)
            {
                float start = .075f + i * .29f;
                modalActions[i] = B(paper, "文书操作 " + (i + 1), "", 19, start, .048f, start + .265f, .130f, i == 1 ? "btn-primary" : "btn-dark");
                modalActionLabels[i] = modalActions[i].GetComponentInChildren<Text>();
            }
            modal.SetActive(false);
        }

        void BuildArchiveModal()
        {
            // Exact #paper-reader modal matching board-receipt-preview.css (dark #101510 header, #22251f body, PDF pages or archive tables)
            var scrim = P(transform, "原件档案阅读器", new Color32(0, 0, 0, 198), 0, 0, 1, 1);
            scrim.raycastTarget = true;
            archiveModal = scrim.gameObject;
            var shell = RocUi.Sliced(scrim.transform, "阅读壳", "reader-shell", Color.white, At(.14f, .045f), At(.86f, .955f));
            shell.raycastTarget = true;
            var root = shell.transform;

            var hdr = P(root, "页首", new Color32(16, 21, 16, 255), .004f, .912f, .996f, .996f).transform;
            P(root, "页首线", new Color32(139, 142, 114, 110), .004f, .910f, .996f, .912f);
            archiveTitle = T(hdr, "原件标题", "", 21, new Color32(221, 215, 198, 255), .028f, .05f, .50f, .95f, TextAnchor.MiddleLeft);
            archiveResetBtn = B(hdr, "重新调查", "重新调查", 17, .52f, .14f, .63f, .86f, null);
            archiveResetBtn.GetComponentInChildren<Text>().color = new Color32(191, 182, 141, 255);
            archiveHintBtn = B(hdr, "查看提示", "查看提示", 17, .54f, .14f, .65f, .86f, null);
            archiveHintBtn.GetComponentInChildren<Text>().color = new Color32(191, 182, 141, 255);
            archiveNextBtn = B(hdr, "下一份资料", "下一份", 17, .66f, .14f, .76f, .86f, null);
            archiveNextBtn.GetComponentInChildren<Text>().color = new Color32(191, 182, 141, 255);
            archiveBoardBtn = B(hdr, "打开调查板", "调查板", 17, .77f, .14f, .87f, .86f, "btn-board");
            archiveClose = B(hdr, "收起文书", "收起", 17, .885f, .14f, .975f, .86f, "btn-board");

            P(root, "内容底色", new Color32(34, 37, 31, 255), .004f, .006f, .996f, .910f);
            var hintBg = P(root, "提示条", new Color32(22, 29, 22, 255), .004f, .845f, .996f, .910f);
            P(hintBg.transform, "提示底线", new Color32(139, 142, 114, 90), 0, 0, 1, .03f);
            archiveHintText = T(hintBg.transform, "提示文字", "", 17, new Color32(208, 199, 168, 255), .028f, .08f, .972f, .92f, TextAnchor.MiddleLeft);
            hintBg.gameObject.SetActive(false);

            var scroller = R(root, "原件滚动区", .015f, .012f, .985f, .902f);
            archiveScroll = scroller.gameObject.AddComponent<ScrollRect>();
            var vp = R(scroller, "原件可视口", 0, 0, 1, 1);
            vp.gameObject.AddComponent<RectMask2D>();
            vp.gameObject.AddComponent<Image>().color = Color.clear;
            archiveBody = R(vp, "原件内容", 0, 1, 1, 1);
            archiveBody.pivot = At(.5f, 1);
            archiveBody.anchoredPosition = Vector2.zero;
            archiveBody.sizeDelta = Vector2.zero;
            var vlg = archiveBody.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(28, 28, 20, 28);
            vlg.spacing = 18f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            archiveBody.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            archiveScroll.viewport = vp;
            archiveScroll.content = archiveBody;
            archiveScroll.horizontal = false;
            archiveScroll.movementType = ScrollRect.MovementType.Clamped;
            archiveScroll.scrollSensitivity = 48f;
            archiveModal.SetActive(false);
        }

        static InputField MakeInput(Transform parent, string name, string placeholder, float x1, float y1, float x2, float y2, bool number)
        {
            var bg = RocUi.Sliced(parent, name, "table-cell", new Color32(242, 236, 222, 255), At(x1, y1), At(x2, y2));
            bg.raycastTarget = true;
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.textComponent = T(bg.transform, "输入值", "", 20, PaperInk, .04f, 0, .96f, 1, TextAnchor.MiddleLeft);
            field.placeholder = T(bg.transform, "提示", placeholder, 18, new Color32(130, 116, 91, 255), .04f, 0, .96f, 1, TextAnchor.MiddleLeft);
            field.contentType = number ? InputField.ContentType.DecimalNumber : InputField.ContentType.Standard;
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = number ? 11 : 1000;
            return field;
        }
    }
}

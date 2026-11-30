using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed partial class DeskPage : RocPage
    {
        static readonly string[] TutorialImages = { "tutorial/01", "tutorial/02", "tutorial/03" };
        static readonly string[] InitialRecords = { "D01", "D02", "D03", "P01" };
        static readonly string[] AccountRecords = { "D06", "D07", "D08" };
        DeskCampaign data;
        readonly HashSet<string> readReceipts = new HashSet<string>();
        int pendingTalks;
        int observedCardCount = -1;

        readonly struct DeskMail
        {
            public readonly string Id;
            public readonly int CrisisMonth;
            public DeskMail(string id, int crisisMonth = 0)
            {
                Id = id;
                CrisisMonth = crisisMonth;
            }
        }
        bool hooked;
        Coroutine toastRun;
        AudioClip paperFlip, paperLand, cardTap;
        string investmentAmount = "";

        struct PaperAction
        {
            public readonly string Title;
            public readonly Action Perform;
            public PaperAction(string title, Action perform) { Title = title; Perform = perform; }
        }

        static PaperAction Do(string title, Action perform) => new PaperAction(title, perform);

        public override void Shown()
        {
            if (pileTiles == null || pileTiles.Length == 0) BuildLayout();
            Hook();
            data = GetCampaign(Game);
            if (data == null)
                data = DeskCampaign.Create(Guid.NewGuid().ToString("N"), Mathf.Clamp(Game.State.month, 4, 7), Mathf.Max(0, Game.State.cash));
            data.readCrisisMonths ??= new List<int>();
            readReceipts.Clear();
            foreach (var id in data.delivered)
                if (InvestigationPage.HasRead(Game, id)) readReceipts.Add(id);
            observedCardCount = -1;
            UpdateRecordsAndPersist();
            Render();
            if (data.day == 1 && !Game.State.finalUnlocked) OpenBusiness();
        }

        public override void Hidden()
        {
            ClearMotion();
            if (toastRun != null) StopCoroutine(toastRun);
            toastRun = null;
            if (toast != null) toast.enabled = false;
            ClosePaper();
        }

        void Hook()
        {
            if (hooked) return;
            hooked = true;
            account.onClick.AddListener(OpenLedger);
            receipts.onClick.AddListener(OpenLatestReceipt);
            boardLink.onClick.AddListener(() => Game.Go("Investigation"));
            interviewLink.onClick.AddListener(() => Game.Go("Interviews"));
            talkLink.onClick.AddListener(() => Game.Go("Interviews"));
            tutorial.onClick.AddListener(() => OpenTutorial(0));
            monthAction.onClick.AddListener(ShowMonth);
            restart.onClick.AddListener(() => Restart(true));
            continueInvestigation.onClick.AddListener(() => Restart(false));
            remove.onClick.AddListener(() => Tool(DeskBoardTool.Remove));
            undo.onClick.AddListener(() => Tool(DeskBoardTool.Undo));
            shuffle.onClick.AddListener(() => Tool(DeskBoardTool.Shuffle));
            fastClear.onClick.AddListener(FastClear);
            closeModal.onClick.AddListener(ClosePaper);
            if (archiveClose != null) archiveClose.onClick.AddListener(ClosePaper);
            if (archiveBoardBtn != null) archiveBoardBtn.onClick.AddListener(() => { ClosePaper(); Game.Go("Investigation"); });
            if (archiveResetBtn != null) archiveResetBtn.onClick.AddListener(() => { ClosePaper(); ConfirmResetInvestigation(); });
            HookContracts();
            foreach (int i in Enumerable.Range(0, pileTiles.Length))
            {
                int tileId = i;
                pileTiles[i].button.onClick.AddListener(() => Pick(tileId, false));
            }
            foreach (int i in Enumerable.Range(0, reserveTiles.Length))
            {
                int slot = i;
                reserveTiles[slot].button.onClick.AddListener(() => {
                    if (slot < data.board.reserve.Count) Pick(data.board.reserve[slot], true);
                });
            }
            paperFlip = RocUi.Audio("reception/audio/paper-flip");
            paperLand = RocUi.Audio("reception/audio/place-paper");
            cardTap = RocUi.Audio("reception/audio/card-tap");
            if (Application.isMobilePlatform)
            {
                modalText.fontSize = 31;
                modalText.lineSpacing = 1.12f;
                cashText.fontSize = 38;
                earningsText.fontSize = 38;
            }
        }

        internal static DeskCampaign GetCampaign(RocGame game)
        {
            if (game == null || game.State == null || string.IsNullOrWhiteSpace(game.State.deskData)) return null;
            try
            {
                var saved = JsonUtility.FromJson<DeskCampaign>(game.State.deskData);
                return saved?.month == game.State.month && DeskCampaign.Valid(saved) ? saved : null;
            }
            catch (ArgumentException) { return null; }
        }

        public static int PrivateOfferMonth(RocGame game) => GetCampaign(game)?.privateOfferMonth ?? 0;

        public static string PrivateOfferStatus(RocGame game)
        {
            var saved = GetCampaign(game);
            if (saved == null || saved.privateOfferMonth == 0) return "";
            if (saved.PrivateOfferPending) return "待决定";
            return saved.privateOfferDecision switch { 1 => "已认购", 2 => "已婉拒", 3 => "已过期", _ => "" };
        }

        public static bool DeclinePrivate(RocGame game)
        {
            var saved = GetCampaign(game);
            if (saved == null || !saved.PrivateOfferPending || !saved.DecidePrivate(0)) return false;
            game.State.deskData = JsonUtility.ToJson(saved);
            game.Persist();
            return true;
        }

        public static void MarkAllCrisesRead(RocGame game)
        {
            var saved = GetCampaign(game);
            if (saved == null || saved.crises == null) return;
            saved.readCrisisMonths ??= new List<int>();
            bool changed = false;
            foreach (var notice in saved.crises.Where(c => c.noticedDay > 0))
            {
                if (!saved.readCrisisMonths.Contains(notice.month))
                {
                    saved.readCrisisMonths.Add(notice.month);
                    changed = true;
                }
            }
            if (!changed) return;
            game.State.deskData = JsonUtility.ToJson(saved);
            game.Persist();
        }

        public static int[] NoticedCrisisMonths(RocGame game)
        {
            var saved = GetCampaign(game);
            if (saved == null || saved.crises == null) return Array.Empty<int>();
            return saved.crises.Where(c => c.noticedDay > 0).Select(c => c.month).Distinct().OrderBy(m => m).ToArray();
        }

        static bool HasPrerequisites(RocGame game) =>
            InvestigationPage.HasRead(game, "D06") && InvestigationPage.HasRead(game, "D07") &&
            InvestigationPage.HasRead(game, "D08");

        public static bool PrivateOfferExists(RocGame game)
        {
            var saved = GetCampaign(game);
            return saved != null && (saved.privateOfferMonth != 0 || saved.day == 2 && HasPrerequisites(game));
        }

        public static bool PrivateOfferPending(RocGame game)
        {
            var saved = GetCampaign(game);
            return saved != null && (saved.PrivateOfferPending ||
                saved.privateOfferMonth == 0 && saved.day == 2 && HasPrerequisites(game));
        }

        public static void OpenPrivate(RocGame game)
        {
            if (!PrivateOfferPending(game)) return;
            game.Go("Desk");
            var desk = UnityEngine.Object.FindAnyObjectByType<DeskPage>(FindObjectsInactive.Exclude);
            if (desk == null || desk.data == null || !desk.data.PrivateOfferPending) return;
            desk.investmentAmount = "";
            desk.OpenSubscriptionPaper(true);
        }

        void Grant(string id)
        {
            if (!Game.HasCard(id)) Game.Grant(id);
        }

        void UpdateRecordsAndPersist()
        {
            foreach (string record in InitialRecords) Grant(record);
            foreach (string record in data.delivered) Grant(record);
            if (data.crises.Any(crisis => crisis.noticedDay != 0)) Grant("D12B");
            if (data.ledger.Count > 0) Grant("C02");
            if (data.exits.Count > 0) Grant("C01");
            bool hasVerifiedAccounts = readReceipts.IsSupersetOf(AccountRecords);
            if (data.ledger.Any(entry => (entry.type == "interest-paid" || entry.type == "exit-approved") && entry.cashDelta > 0))
            {
                Grant("P02");
                if (hasVerifiedAccounts) Grant("P03");
            }
            if (hasVerifiedAccounts && data.OfferPrivate()) Notify("陆衡有一份私人认购邀请。");
            Game.State.month = data.month;
            Game.State.cash = data.cash;
            Game.State.earnings = data.TotalEarnings;
            Game.State.principal = data.principal;
            Game.State.deskData = JsonUtility.ToJson(data);
            Game.Persist();
        }

        void Render()
        {
            if (data == null) return;
            var board = data.board;
            bool active = data.day == 2 && !Game.State.finalUnlocked;
            for (var i = 0; i < timeline.Length; i++)
            {
                bool isCurrent = i + 4 == data.month;
                bool isPast = i + 4 < data.month;
                timeline[i].color = isCurrent ? new Color32(226, 208, 162, 255) : isPast ? new Color32(179, 167, 132, 255) : DimGold;
                if (timelineTicks != null && i < timelineTicks.Length && timelineTicks[i] != null)
                    timelineTicks[i].color = isCurrent ? new Color32(226, 208, 162, 255) : new Color32(116, 115, 101, 255);
            }
            if (timelineProgress != null)
                timelineProgress.rectTransform.anchorMax = new Vector2(.125f + (data.month - 4) / 3f * .75f, .24f);
            cashText.text = "¥ " + DeskCampaign.Money(data.cash);
            earningsText.text = "¥ " + DeskCampaign.Money(data.TotalEarnings);
            Caption(monthAction, Game.State.finalUnlocked ? "查看调查记录" : data.day != 2 ? "本月合同" : data.month == 7 ? "结局" : "结束本月");
            for (var i = 0; i < pileTiles.Length; i++)
            {
                var tile = pileTiles[i];
                if (board.removed[i])
                {
                    tile.node.SetActive(false);
                    continue;
                }
                bool selectable = DeskBoardRules.CanPick(board, i);
                var region = DeskBoardRules.Positions[i].Region;
                bool blind = !selectable && (region == DeskTileRegion.Left || region == DeskTileRegion.Right);
                PaintTile(tile, board.faces[i], blind, active && selectable, !selectable);
            }
            for (var i = 0; i < trayTiles.Length; i++)
            {
                var tile = trayTiles[i];
                if (i >= board.tray.Count) tile.node.SetActive(false);
                else PaintTile(tile, board.faces[board.tray[i]], false, false, false, compact: true);
            }
            for (var i = 0; i < reserveTiles.Length; i++)
            {
                var tile = reserveTiles[i];
                if (i >= board.reserve.Count) tile.node.SetActive(false);
                else PaintTile(tile, board.faces[board.reserve[i]], false, active && board.status == DeskBoardStatus.Playing, false, compact: true);
            }
            remove.interactable = active && DeskBoardRules.CanUse(board, DeskBoardTool.Remove);
            undo.interactable = active && DeskBoardRules.CanUse(board, DeskBoardTool.Undo);
            shuffle.interactable = active && DeskBoardRules.CanUse(board, DeskBoardTool.Shuffle);
            if (removeBadge != null) removeBadge.text = board.removeUsed ? "0" : "1";
            if (undoBadge != null) undoBadge.text = board.undoUsed ? "0" : "1";
            if (shuffleBadge != null) shuffleBadge.text = board.shuffleUsed ? "0" : "1";
            restart.interactable = active;
            continueInvestigation.gameObject.SetActive(active && data.CanResumeInvestigation);
            fastClear.gameObject.SetActive(true);
            fastClear.interactable = active && board.status != DeskBoardStatus.Cleared;
            RenderReceipts();
        }

        void PaintTile(TileGraphic tile, int id, bool blind, bool interactable, bool dark, bool compact = false)
        {
            tile.node.SetActive(true);
            tile.face.sprite = blind ? hiddenFace : defaultFace;
            tile.face.color = dark && !blind ? new Color(.50f, .49f, .47f) : Color.white;
            tile.icon.enabled = !blind;
            tile.label.enabled = !compact && !blind;
            tile.icon.sprite = faceSprites[id];
            tile.icon.color = dark ? new Color(.56f, .55f, .52f) : Color.white;
            tile.label.text = DeskBoardRules.FaceLabels[id];
            if (tile.button != null) tile.button.interactable = interactable;
        }

        DeskMail[] DeskDocuments() => data.delivered.Select(id => new DeskMail(id))
            .Concat(data.crises.Where(notice => notice.noticedDay != 0).Select(notice => new DeskMail("D12B", notice.month)))
            .ToArray();

        bool IsRead(DeskMail mail) => mail.CrisisMonth != 0 ? data.readCrisisMonths.Contains(mail.CrisisMonth) : readReceipts.Contains(mail.Id);

        void RenderReceipts()
        {
            var docs = DeskDocuments();
            int unread = docs.Count(mail => !IsRead(mail));
            receipts.gameObject.SetActive(docs.Length > 0);
            receipts.interactable = docs.Length > 0;
            receiptName.text = unread > 0 ? "待取件" : "已查阅";
            receipts.image.color = unread > 0 ? Color.white : new Color(.84f, .83f, .80f, 1f);
            receiptStatus.text = "待取件 " + unread;
            int cardCount = Game.State.cards.Count;
            if (observedCardCount != cardCount)
            {
                observedCardCount = cardCount;
                pendingTalks = InterviewsPage.PendingTalkCount(Game);
            }
            talkStatus.text = "待谈话 " + pendingTalks;
            talkStatus.color = pendingTalks > 0 ? new Color32(239, 207, 177, 255) : new Color32(184, 176, 160, 255);
            if (talkDot != null) talkDot.gameObject.SetActive(pendingTalks > 0);
        }

        static void Caption(Button button, string text)
        {
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null) label.text = text;
        }

        void Pick(int id, bool reserveCard)
        {
            if (Game.State.finalUnlocked) return;
            int slot = data.board.tray.Count;
            int face = data.board.faces[id];
            var source = reserveCard ? reserveTiles[data.board.reserve.IndexOf(id)] : pileTiles[id];
            int oldCash = data.cash, oldDocs = data.delivered.Count;
            bool crisisBefore = data.ThisMonthCrisis;
            if (!data.PerformPick(id, reserveCard)) return;
            PlayTileFlight(source, slot, face);
            Sound(cardTap);
            HandleBoardFinish(oldCash, oldDocs, crisisBefore);
        }

        void FastClear()
        {
            if (data == null || Game.State.finalUnlocked) return;
            int oldCash = data.cash, oldDocs = data.delivered.Count;
            bool crisisBefore = data.ThisMonthCrisis;
            if (data.FastClear()) HandleBoardFinish(oldCash, oldDocs, crisisBefore);
        }

        void HandleBoardFinish(int oldCash, int oldDocs, bool crisisBefore)
        {
            UpdateRecordsAndPersist();
            Render();
            bool gotDoc = data.delivered.Count > oldDocs;
            bool gotCrisis = !crisisBefore && data.ThisMonthCrisis;
            if (gotDoc || gotCrisis)
            {
                Sound(paperLand);
                PlayReceiptSlide();
                if (gotCrisis) Game.TriggerCrisisDuck();
            }
            if (data.cash > oldCash)
                Notify("清盘奖励  +¥ " + DeskCampaign.Money(data.cash - oldCash));
            else if (data.board.status == DeskBoardStatus.Failed) Notify("卡槽已满");
            else if (gotCrisis) Notify("收到一份新的付款通知。");
            else if (gotDoc) Notify("收到一份新的调查资料。");
        }

        void Tool(DeskBoardTool tool)
        {
            if (!data.PerformTool(tool)) return;
            Sound(cardTap);
            UpdateRecordsAndPersist();
            Render();
            if (tool == DeskBoardTool.Shuffle) PlayDeal(false);
        }

        void Restart(bool cashOnly)
        {
            if (!data.Restart(cashOnly)) return;
            Notify(cashOnly ? "本次重开只计算清盘奖金。" : "继续调查，已获得的资料保留。");
            UpdateRecordsAndPersist();
            Render();
            PlayDeal(false);
        }

        void ShowMonth()
        {
            if (Game.State.finalUnlocked) { OpenReport(); return; }
            if (data.day == 1) { OpenBusiness(); return; }
            int month = data.month;
            int connections = Game.State.linksThisMonth;
            var title = month + "月 · " + DeskCampaign.MonthTitles[month - 4];
            var message = "本月新增连线：" + connections + " 条。\n\n";
            message += connections > 0 ? "◆  本月已有新的调查连线" : "◇  去调查板添加一条新的连线";
            ShowPaper(title, "调查时间线 · " + month + "月2日", message, Do("打开调查板", () => Game.Go("Investigation")),
                month == 7 ? Do("填写调查总结", OpenReport) : Do("进入 " + (month + 1) + " 月", AdvanceMonth));
            if (month != 7) modalActions[1].interactable = connections > 0;
        }

        void OpenReport()
        {
            Game.Go("Investigation");
            var page = UnityEngine.Object.FindAnyObjectByType<InvestigationPage>(FindObjectsInactive.Exclude);
            if (page != null) page.OpenReport();
        }

        void AdvanceMonth()
        {
            if (Game.State.linksThisMonth < 1 || data.month == 7 || !data.AdvanceMonth()) return;
            Game.State.linksThisMonth = 0;
            investmentAmount = "";
            exitDraftAmount = "";
            exitDraftReason = "";
            UpdateRecordsAndPersist();
            Render();
            Game.UpdateMusic();
            if (data.ThisMonthCrisis) Game.TriggerCrisisDuck();
            var last = data.ledger.LastOrDefault();
            if (last != null && last.type == "interest-paid" && last.cashDelta > 0)
                Notify("收益到账  +¥ " + DeskCampaign.Money(last.cashDelta));
            else if (last != null && last.type == "interest-unpaid" && last.amount > 0)
                Notify("本期收益 ¥ " + DeskCampaign.Money(last.amount) + " 暂未支付，已留存记录。");
            OpenBusiness();
        }

        void OpenBusiness()
        {
            if (data.day != 1) return;
            OpenBusinessCovers();
        }

        void OpenSubscription(int page, bool privateOrder)
        {
            Sound(paperFlip);
            string letter = "金鼎财富  ·  " + data.month + "月  ·  " + (page + 1) + " / 3";
            string label = privateOrder ? "私人认购" : "稳盈计划";
            var back = Do("上一页", () => OpenSubscription(page - 1, privateOrder));
            if (page == 0)
            {
                ShowPaper(label + " · 投资产品认购", letter,
                    "认购协议书\n\n产品名称　稳盈计划一期\n项目管理方　金鼎财富\n投资期限　12个月\n宣传收益　每月固定收益 8%\n收益发放　每月结算\n\n您可以先阅读协议、风险揭示书和确认单。",
                    Do("风险揭示书", () => OpenSubscription(1, privateOrder)), Do("本次不认购", () => SubmitInvestment("0", privateOrder)));
            }
            else if (page == 1)
            {
                ShowPaper("风险揭示书", letter,
                    "办理前请阅读以下各项说明。\n\n一、项目经营和资金执行情况可能影响本金与收益。\n\n二、宣传资料中的收益不代表实际核验结果。实际到账以资金记录为准。\n\n三、认购、追加与退出为不同业务。提交认购不等于获得优先付款安排。",
                    back, Do("认购确认单", () => OpenSubscription(2, privateOrder)));
            }
            else
            {
                ShowPaper("认购确认单", letter,
                    "请确认本次认购金额。\n\n当前可用现金　¥ " + DeskCampaign.Money(data.cash) +
                    "\n\n本次提交后，金额计入认购流水。下月月初办理结算。",
                    back, Do("确认认购", () => { investmentAmount = amountInput.text; SubmitInvestment(investmentAmount, privateOrder); }),
                    Do("本次不认购", () => SubmitInvestment("0", privateOrder)));
                amountInput.gameObject.SetActive(true);
                amountInput.text = investmentAmount;
            }
        }

        void SubmitInvestment(string amountText, bool privateOrder)
        {
            if (!DeskCampaign.ParseCents(amountText, out var amount) || amount > data.cash)
            {
                modalError.text = "请输入不超过实际可用现金的金额，最多两位小数。";
                return;
            }
            bool crisisBefore = data.ThisMonthCrisis;
            if (privateOrder ? !data.DecidePrivate(amount) : !data.Begin(amount)) return;
            UpdateRecordsAndPersist();
            Render();
            ClosePaper();
            if (!privateOrder) PlayDeal(true);
            if (!crisisBefore && data.ThisMonthCrisis)
            {
                Game.TriggerCrisisDuck();
                Notify("收到一份新的付款通知。");
            }
        }

        void OpenExit(int page, string amount, string reason)
        {
            Sound(paperFlip);
            string letter = "金鼎财富  ·  " + data.month + "月1日  ·  " + (page + 1) + " / 2";
            if (page == 0)
            {
                ShowPaper("退出申请书", letter,
                    "未结清本金　¥ " + DeskCampaign.Money(data.principal) + "\n\n本月折价结算比例　" + data.Quotes +
                    "%\n\n请填写拟退出的本金金额及申请理由。",
                    Do("返回合同", OpenBusiness),
                    Do("清算确认单", () => {
                        if (!DeskCampaign.ParseCents(amountInput.text, out var amountValue) || amountValue == 0 ||
                            amountValue > data.principal || string.IsNullOrWhiteSpace(reasonInput.text))
                        {
                            modalError.text = "请输入有效本金和退出理由。";
                            return;
                        }
                        OpenExit(1, amountInput.text, reasonInput.text);
                    }));
                amountInput.gameObject.SetActive(true);
                reasonInput.gameObject.SetActive(true);
                amountInput.text = amount;
                reasonInput.text = reason;
                return;
            }
            DeskCampaign.ParseCents(amount, out int value);
            int estimated = (int)(((long)value * data.Quotes + 50) / 100);
            ShowPaper("清算确认单", letter,
                "拟退出本金　¥ " + DeskCampaign.Money(value) + "\n\n本月折价结算比例　" + data.Quotes +
                "%\n\n通过审核时预计到账　¥ " + DeskCampaign.Money(estimated) +
                "\n\n申请理由　" + reason + "\n\n以实际清算记录为准。",
                Do("修改申请", () => OpenExit(0, amount, reason)),
                Do("确认申请", () => ApplyExit(value, reason)));
        }

        void ApplyExit(int amount, string reason)
        {
            var result = data.ApplyExit(amount, reason);
            if (result == null) { modalError.text = "申请金额或办理日期无效。"; return; }
            UpdateRecordsAndPersist();
            Render();
            ShowPaper(result.approved ? "退出已清算" : "退出未获受理", "金鼎财富 · 清算回执",
                result.approved
                    ? "实际到账　¥ " + DeskCampaign.Money(result.received) + "\n\n折价损失　¥ " + DeskCampaign.Money(result.amount - result.received)
                    : "本月退出申请未获受理，资金登记不变。",
                Do("开始调查", ClosePaper));
        }

        void OpenLatestReceipt()
        {
            var docs = DeskDocuments();
            int index = Array.FindLastIndex(docs, mail => !IsRead(mail));
            if (index < 0) index = docs.Length - 1;
            if (index >= 0) OpenReceiptAt(docs, index, false);
        }

        void OpenReceiptAt(DeskMail[] docs, int index, bool showHint)
        {
            if (docs == null || docs.Length == 0) return;
            index = Mathf.Clamp(index, 0, docs.Length - 1);
            var mail = docs[index];
            var doc = RocDocuments.BuildDynamic(Game, mail.Id) ?? InvestigationPage.GetRecord(mail.Id);
            if (doc == null) { Notify("这份资料已放入调查板。"); return; }
            Sound(paperFlip);
            InvestigationPage.MarkRead(Game, mail.Id);
            if (mail.CrisisMonth == 0) readReceipts.Add(mail.Id);
            else
            {
                foreach (var crisis in data.crises.Where(c => c.noticedDay > 0))
                    if (!data.readCrisisMonths.Contains(crisis.month)) data.readCrisisMonths.Add(crisis.month);
            }
            observedCardCount = -1;
            UpdateRecordsAndPersist();
            Render();

            string hint = RocDocuments.Hint(mail.Id);
            string title = (mail.CrisisMonth != 0 ? mail.CrisisMonth + "月 · " : "") + doc.title
                + (docs.Length > 1 ? $"  （{index + 1}/{docs.Length}）" : "");
            OpenArchiveReader(title, mail.Id, doc, hint, showHint, false,
                docs.Length > 1 ? () => OpenReceiptAt(docs, (index + 1) % docs.Length, false) : (Action)null,
                () => OpenReceiptAt(docs, index, !showHint));
        }

        void OpenLedger()
        {
            Sound(paperFlip);
            OpenArchiveReader("资金流水与账户摘要", "FUNDS", null, "", false, true, null, null);
        }

        void OpenArchiveReader(string title, string docId, NotebookDocumentData fallback, string hint, bool showHint, bool isFunds, Action onNext, Action onToggleHint)
        {
            if (modal != null) modal.SetActive(false);
            CloseContracts();
            archiveModal.SetActive(true);
            archiveTitle.text = title;
            archiveResetBtn.gameObject.SetActive(isFunds);
            archiveBoardBtn.gameObject.SetActive(!isFunds);
            bool hasHint = !isFunds && !string.IsNullOrEmpty(hint);
            archiveHintBtn.gameObject.SetActive(hasHint);
            archiveHintBtn.onClick.RemoveAllListeners();
            if (hasHint && onToggleHint != null) archiveHintBtn.onClick.AddListener(() => onToggleHint());
            var hintBar = archiveHintText.transform.parent.gameObject;
            hintBar.SetActive(hasHint && showHint);
            if (hasHint && showHint) archiveHintText.text = hint;
            archiveScroll.GetComponent<RectTransform>().anchorMax = new Vector2(.985f, (hasHint && showHint) ? .838f : .902f);

            archiveNextBtn.gameObject.SetActive(onNext != null);
            archiveNextBtn.onClick.RemoveAllListeners();
            if (onNext != null) archiveNextBtn.onClick.AddListener(() => onNext());

            Canvas.ForceUpdateCanvases();
            float vpWidth = archiveScroll.viewport.rect.width > 100 ? archiveScroll.viewport.rect.width : 1080f;
            RocDocuments.PopulateArchive(archiveBody, vpWidth, Game, docId, fallback);
            Canvas.ForceUpdateCanvases();
            archiveScroll.StopMovement();
            archiveScroll.verticalNormalizedPosition = 1f;
        }

        void ConfirmResetInvestigation()
        {
            ShowPaper("重新调查", "城商银行 · 案卷 07",
                "将从4月重新开始调查。现有资金、牌局、连线与访谈记录将被清空，保留开场完成状态与作者的话解锁状态。",
                Do("取消", OpenLedger), Do("确认重新调查", ResetInvestigation));
        }

        void ResetInvestigation()
        {
            var authorUnlocked = Game.State.authorUnlocked;
            Game.State.month = 4;
            Game.State.cash = DeskCampaign.InitialCash;
            Game.State.earnings = 0;
            Game.State.principal = 0;
            Game.State.linksThisMonth = 0;
            Game.State.report = new string[4];
            Game.State.cards = new List<string>(InitialRecords);
            Game.State.talks = new List<string>();
            Game.State.openingComplete = true;
            Game.State.finalUnlocked = false;
            Game.State.authorUnlocked = authorUnlocked;
            Game.State.investigationData = "";
            Game.State.interviewData = "";
            readReceipts.Clear();
            observedCardCount = -1;
            investmentAmount = "";
            exitDraftAmount = "";
            exitDraftReason = "";
            data = DeskCampaign.Create(Guid.NewGuid().ToString("N"), 4, DeskCampaign.InitialCash);
            UpdateRecordsAndPersist();
            Render();
            Game.UpdateMusic();
            OpenBusiness();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (contractOverlay != null && contractOverlay.activeSelf) HandleContractBack();
                else if ((modal != null && modal.activeSelf) || (archiveModal != null && archiveModal.activeSelf)) ClosePaper();
            }
        }

        void OpenTutorial(int page)
        {
            var back = page > 0 ? Do("上一页", () => OpenTutorial(page - 1)) : default;
            var next = page < TutorialImages.Length - 1 ? Do("下一页", () => OpenTutorial(page + 1)) : default;
            ShowPaper("游戏教学", (page + 1) + " / " + TutorialImages.Length, "", back, next, Do("关闭", ClosePaper));
            if (modalPaper != null) { modalPaper.anchorMin = new Vector2(.10f, .06f); modalPaper.anchorMax = new Vector2(.90f, .94f); }
            modalImage.sprite = RocUi.Sprite(TutorialImages[page]);
            modalImage.gameObject.SetActive(true);
            modalScroll.gameObject.SetActive(false);
        }

        void ShowPaper(string title, string kicker, string text, params PaperAction[] actions)
        {
            if (archiveModal != null) archiveModal.SetActive(false);
            CloseContracts();
            if (modalPaper != null) { modalPaper.anchorMin = new Vector2(.285f, .055f); modalPaper.anchorMax = new Vector2(.715f, .945f); }
            modal.SetActive(true);
            modalTitle.text = title;
            modalKicker.text = kicker;
            modalText.text = text;
            modalError.text = "";
            modalImage.gameObject.SetActive(false);
            amountInput.gameObject.SetActive(false);
            reasonInput.gameObject.SetActive(false);
            modalScroll.gameObject.SetActive(true);
            for (var i = 0; i < modalActions.Length; i++)
            {
                var button = modalActions[i];
                var action = i < actions.Length ? actions[i] : default;
                button.gameObject.SetActive(action.Perform != null);
                button.interactable = true;
                button.onClick.RemoveAllListeners();
                modalActionLabels[i].text = action.Title;
                if (action.Perform != null) button.onClick.AddListener(() => action.Perform());
            }
            Canvas.ForceUpdateCanvases();
            modalContent.sizeDelta = new Vector2(0, Mathf.Max(modalScroll.viewport.rect.height, modalText.preferredHeight + 24));
            modalScroll.StopMovement();
            modalScroll.verticalNormalizedPosition = 1;
        }

        void ClosePaper()
        {
            if (modal != null) modal.SetActive(false);
            if (archiveModal != null) archiveModal.SetActive(false);
            CloseContracts();
        }

        void Sound(AudioClip clip)
        {
            if (clip != null && isActiveAndEnabled) Game.PlayEffect(clip);
        }

        void Notify(string message)
        {
            if (toast == null || !isActiveAndEnabled) return;
            if (toastRun != null) StopCoroutine(toastRun);
            toastRun = StartCoroutine(ShowToast(message));
        }

        IEnumerator ShowToast(string message)
        {
            toast.text = message;
            toast.enabled = true;
            yield return new WaitForSecondsRealtime(2.35f);
            toast.enabled = false;
            toastRun = null;
        }
    }
}





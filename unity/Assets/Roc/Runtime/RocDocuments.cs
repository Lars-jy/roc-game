using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    /// <summary>Exact document hints, rendered original PDF pages, and archive table renderer matching HTML.</summary>
    internal static class RocDocuments
    {
        [Serializable]
        sealed class PdfEntry { public string id; public string[] pages; }
        [Serializable]
        sealed class PdfManifest { public PdfEntry[] entries; }

        static Dictionary<string, string[]> pdfMap;

        static readonly Dictionary<string, string> Hints = new Dictionary<string, string>
        {
            ["D01"] = "可查看“项目介绍”和“收益与支付方式”，再对照认购协议的条款。",
            ["D02"] = "可查看批次、锁定期限、收益支付日及退出申请条款。历史客户与本人条款分别登记。",
            ["D03"] = "可查看每张回单的入账日期、金额、付款人和用途摘要。",
            ["D04"] = "可查看JD-01项目及1—3月“可分配经营收益”，并与同项目同期业务核验对照。",
            ["D05"] = "可查看核验范围、项目编号、期间、委托及成交记录、经营收益。",
            ["D06"] = "可查看C户与M户的账户名称、控制关系和核验期间。",
            ["D07"] = "可查看完整期间、期初期末余额、入款及PAY／TRF执行号；与M户及付款资料对照。",
            ["D08"] = "可查看期初期末余额及TRF执行号，与C户对应记录对照。",
            ["D09"] = "可查看各客户的认购日期、合同金额、批次、锁定期限和约定支付日。",
            ["D10"] = "可查看付款指令中的来源流水、收款客户、用途及PAY执行号。",
            ["D11"] = "可查看到账日期、实际金额及交易流水号，与同期间付款资料对照。",
            ["D12A"] = "可查看历史到期日、应付本金、累计收益及资料截止日期。",
            ["D12B"] = "可查看每次通知的发生日期、说明、影响期间，并与实际付款登记对照。",
            ["D13"] = "可查看资产盘点截止日、银行余额、其他资产和资金口径。",
            ["P01"] = "可查看本人认购日期、本金、首次约定结算日、日息及折价退出条款。",
            ["P02"] = "可查看本人实际入账日期、金额和执行编号。",
            ["P03"] = "可对照本人到账回单与本人资金登记的相同执行编号。",
            ["C01"] = "可查看每月申请金额、报价、审批结果和实际到账。",
            ["C02"] = "可查看本人资金登记的日期、类型、现金变动、本金变动及欠付记录。",
        };

        static readonly Color PaperInk = new Color32(47, 42, 35, 255);
        static readonly Color PaperMuted = new Color32(92, 81, 66, 255);
        static readonly Color PaperRule = new Color32(130, 116, 91, 220);

        public static string Hint(string id) => !string.IsNullOrEmpty(id) && Hints.TryGetValue(id, out var text) ? text : "";

        public static Sprite[] OriginalPdfPages(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "D12B") return Array.Empty<Sprite>();
            if (pdfMap == null)
            {
                pdfMap = new Dictionary<string, string[]>();
                var asset = Resources.Load<TextAsset>("Roc/Data/materials-pages");
                if (asset != null)
                {
                    var parsed = JsonUtility.FromJson<PdfManifest>(asset.text);
                    if (parsed?.entries != null)
                        foreach (var e in parsed.entries) pdfMap[e.id] = e.pages ?? Array.Empty<string>();
                }
            }
            if (!pdfMap.TryGetValue(id, out var paths) || paths.Length == 0) return Array.Empty<Sprite>();
            return paths.Select(RocUi.Sprite).Where(s => s != null).ToArray();
        }

        static string Money(int cents) => DeskCampaign.Money(cents);

        public static NotebookDocumentData BuildDynamic(RocGame game, string id)
        {
            if (game == null || game.State == null) return null;
            var desk = DeskPage.GetCampaign(game);
            int month = desk != null ? desk.month : Mathf.Clamp(game.State.month, 4, 7);
            int day = desk != null ? desk.day : 2;
            string date = $"{month}月{day}日";

            if (id == "company")
            {
                bool readD06 = InvestigationPage.HasRead(game, "D06");
                return MakeDoc("金鼎财富", "机构记录", date, "ORG-COMPANY",
                    TextSection("机构署名", "邀请函发起机构：金鼎财富客户服务组。" +
                        (readD06 ? "已查阅的账户关系表登记C户与M户均属于金鼎财富平台。" : "")));
            }
            if (id == "private-invitation")
            {
                int offerMonth = desk != null && desk.privateOfferMonth > 0 ? desk.privateOfferMonth : month;
                return MakeDoc("私人追加邀请", "谈话记录", date, "NOTE-T19",
                    TextSection("已记录的邀请", $"陆衡曾在{offerMonth}月发出一次单独认购邀请，登记有效期为该月。首次约定结算在下一月月初，按实际持有天数计算；追加不保证退出获批或优先付款。"));
            }
            if (id == "D12B")
            {
                var notices = desk?.crises?.Where(c => c.noticedDay > 0).ToArray() ?? Array.Empty<DeskCrisis>();
                var rows = notices.Select((item, idx) => Row(
                    $"CR-{item.month}-{idx + 1}", $"{item.month}月{item.noticedDay}日", "部分收益支付因系统调整暂停处理",
                    item.month == month ? "发生当期；实际支付以登记为准" : "历史通知；该期欠付另列，后续各期支付以实际登记为准")).ToArray();
                return MakeDoc("阶段性付款通知及历史登记", "金鼎财富 · 本人业务登记", date, "JD-D12B-PLAYER",
                    TableSection("已送达通知", new[] { "通知编号", "发生日期", "说明", "当前记录" }, rows),
                    TextSection("本期安排", "本通知只登记实际发生的阶段性异常。已经入账的款项不追回；过去应付未付金额继续登记，不因后续恢复自动补发。"),
                    TextSection("申请与支付", "追加不构成优先支付或本金安全保证。本人折价退出按独立申请结果登记，不保证审批成功。"));
            }
            if (id == "P01")
            {
                var lots = desk?.lots?.ToArray() ?? Array.Empty<DeskLot>();
                int quote = desk != null ? desk.Quotes : 75;
                var rows = lots.Select((lot, idx) => Row(
                    $"LOT-{lot.month}-{idx + 1}", $"{lot.month}月1日", $"¥ {Money(lot.remaining)}", $"{lot.month + 1}月1日")).ToArray();
                return MakeDoc("本人认购确认与业务条款", "金鼎财富 · 本人业务登记", date, "JD-P01-PLAYER",
                    TableSection("本人认购登记", new[] { "认购编号", "认购日期", "未结清本金", "首次约定结算日" }, rows),
                    TextSection("认购状态", lots.Length > 0 ? "仅列已实际确认的认购，收益不自动复投。" : "尚未确认认购。以下为供查阅条款，不是投资或银行付款凭证。"),
                    TextSection("日息与结算", "月约定8%单利。按自然月实际天数和每日实际未结清本金分段计息，同月合并汇总到分。认购日计息；折价结清的申请本金当日停止计息。首次约定结算为下个月月初，不足整月按实际持有天数折算。"),
                    TextSection("阶段性付款", "约定到期不等于实际到账。阶段性异常影响发生当月尚未执行的收益支付；已付收益不追回，历史欠付单独登记。"),
                    TextSection("折价退出", $"退出申请仅在月初办理窗口开放，可从全部未结清本金中自选申请金额并填写理由。每月只可有效提交一次。当前退回报价为申请本金的{quote}%。批准后按该报价支付并结清所申请的本金，折价差额计为损失；未获批准则不扣钱、不减少本金。"),
                    TextSection("阶段截止", "最后一个月（7月）仍可认购，首次约定结算日为8月1日。本阶段不提前兑现未来收益、不自动退本，也不将未结清本金自动计为损失。"));
            }
            if (id == "P02")
            {
                var receipts = desk?.ledger?.Where(e => (e.type == "interest-paid" || e.type == "exit-approved") && e.cashDelta > 0).ToArray() ?? Array.Empty<DeskLedgerEntry>();
                var rows = receipts.Select((item, idx) => Row($"{item.month}月{item.day}日", $"PAY-ME-{idx + 1:00}", item.text, $"¥ {Money(item.cashDelta)}")).ToArray();
                return MakeDoc("本人实际到账登记", "本人业务收款登记", date, "JD-P02-PLAYER",
                    TableSection("实际入账", new[] { "入账日期", "执行编号", "交易摘要", "实际金额" }, rows),
                    TextSection("范围说明", "只列本人已实际收到的收益与折价退出款，不将应付未付、约定收益或平台历史余额列为本人现金。此表不证明经营利润或完整平台资金来源。"));
            }
            if (id == "P03")
            {
                var receipts = desk?.ledger?.Where(e => (e.type == "interest-paid" || e.type == "exit-approved") && e.cashDelta > 0).ToArray() ?? Array.Empty<DeskLedgerEntry>();
                var rows = receipts.Select((item, idx) => Row($"PAY-ME-{idx + 1:00}", $"{item.month}月{item.day}日", $"¥ {Money(item.cashDelta)}", item.text)).ToArray();
                return MakeDoc("本人到账核对附件", "金鼎财富 · 本人业务登记", date, "JD-P03-PLAYER",
                    TableSection("到账与登记对照", new[] { "执行编号", "日期", "实际到账", "登记摘要" }, rows),
                    TextSection("核对边界", "此附件只核对本人回单与本人业务登记。未取得平台对手方完整流水时，不据此补写认购款来源，也不把本人记录当作历史C户完整流水。"));
            }
            if (id == "C01")
            {
                var exits = desk?.exits?.ToArray() ?? Array.Empty<DeskExitRequest>();
                var rows = exits.Select((item, idx) => Row(
                    $"{item.month}月1日", $"EX-{item.month}-{idx + 1}", $"¥ {Money(item.amount)}", $"{item.quote}%",
                    item.approved ? "已批准并执行" : "未批准", $"¥ {Money(item.received)}", $"¥ {Money(item.approved ? item.amount - item.received : 0)}")).ToArray();
                int cash = desk != null ? desk.cash : game.State.cash;
                int principal = desk != null ? desk.principal : game.State.principal;
                int unpaid = desk != null ? desk.unpaidInterest : 0;
                return MakeDoc("本人退出申请与清算确认单", "金鼎财富 · 本人业务登记", date, "JD-C01-PLAYER",
                    TableSection("已提交申请", new[] { "日期", "申请编号", "申请本金", "退回报价", "结果", "实际到账", "确认损失" }, rows),
                    TextSection("本人资金截止", $"可用现金 ¥ {Money(cash)}；未结清本金 ¥ {Money(principal)}；应付未付收益 ¥ {Money(unpaid)}。"),
                    TextSection("执行口径", "申请失败不减本金。成功时申请本金全额结清，实际退回与折价损失分别记账。已付收益保留，未付收益另列，不叠加其他批次执行折扣。"));
            }
            if (id == "C02" || id == "FUNDS")
            {
                var entries = desk?.ledger?.ToArray() ?? Array.Empty<DeskLedgerEntry>();
                int cash = desk != null ? desk.cash : game.State.cash;
                int principal = desk != null ? desk.principal : game.State.principal;
                int earnings = desk != null ? desk.TotalEarnings : game.State.earnings;
                int unpaid = desk != null ? desk.unpaidInterest : 0;
                var rows = entries.Select((item, idx) =>
                {
                    string delta = item.cashDelta < 0 ? $"-¥ {Money(Math.Abs(item.cashDelta))}" : item.cashDelta > 0 ? $"+¥ {Money(item.cashDelta)}" : "¥ 0";
                    return Row($"{item.month}月{item.day}日", $"LG-{idx + 1:00}", item.text, delta);
                }).ToArray();
                string title = id == "FUNDS" ? "资金流水与账户摘要" : "本人连续资金登记";
                return MakeDoc(title, "城商银行 · 案卷 07", date, id == "FUNDS" ? "JD-FUNDS" : "JD-C02-PLAYER",
                    TableSection("账户摘要", new[] { "可用现金", "未结清本金", "累计收益", "待核实收益" },
                        new[] { Row($"¥ {Money(cash)}", $"¥ {Money(principal)}", $"¥ {Money(earnings)}", $"¥ {Money(unpaid)}") }),
                    TableSection("本阶段资金变动", new[] { "日期", "执行编号", "摘要", "现金变动" }, rows),
                    TextSection("资料范围", "本表仅为玩家本人资金登记，不是平台银行完整流水；牌局奖金与本人投资收支分别标注。历史1—3月平台资金另查D07、D08、D13。"));
            }
            return null;
        }

        /// <summary>Populates a ScrollRect content container with either authentic rendered PDF pages or a formatted archive paper with real bordered tables.</summary>
        public static void PopulateArchive(RectTransform container, float viewportWidth, RocGame game, string id, NotebookDocumentData fallback = null)
        {
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                var child = container.GetChild(i);
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }

            // 1. Original PDF documents (D01..D13 except D12B) render exact authentic printed pages!
            var pdfPages = OriginalPdfPages(id);
            if (pdfPages.Length > 0)
            {
                float targetW = Mathf.Max(640f, viewportWidth - 36f);
                foreach (var sprite in pdfPages)
                {
                    var holder = RocUi.Panel(container, "原件页", Color.white, Vector2.zero, Vector2.one);
                    holder.sprite = sprite;
                    holder.preserveAspect = true;
                    holder.raycastTarget = false;
                    float aspect = sprite.rect.height / Mathf.Max(1f, sprite.rect.width);
                    var le = holder.gameObject.AddComponent<LayoutElement>();
                    le.preferredHeight = targetW * aspect;
                    le.minHeight = le.preferredHeight;
                }
                return;
            }

            // 2. Dynamic / note / invitation documents render as authentic vintage archive paper with real bordered tables!
            var doc = BuildDynamic(game, id) ?? fallback ?? InvestigationPage.GetRecord(id);
            if (doc == null) return;

            var sheet = RocUi.Sliced(container, "档案纸页", "paper-sheet", Color.white, Vector2.zero, Vector2.one);
            var vlg = sheet.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(44, 44, 38, 42);
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var csf = sheet.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            AddText(sheet.transform, doc.title, 28, PaperInk, TextAnchor.UpperLeft, 40f);
            string meta = string.Join("   ·   ", new[] { doc.issuer, doc.date, doc.number }.Where(p => !string.IsNullOrWhiteSpace(p)));
            if (!string.IsNullOrEmpty(meta)) AddText(sheet.transform, meta, 17, PaperMuted, TextAnchor.UpperLeft, 26f);

            var rule = RocUi.Panel(sheet.transform, "分隔线", PaperRule, Vector2.zero, Vector2.one);
            rule.gameObject.AddComponent<LayoutElement>().preferredHeight = 2f;

            if (doc.sections != null)
            {
                foreach (var section in doc.sections)
                {
                    if (!string.IsNullOrWhiteSpace(section.title))
                        AddText(sheet.transform, section.title, 22, new Color32(126, 46, 36, 255), TextAnchor.UpperLeft, 34f);
                    if (!string.IsNullOrWhiteSpace(section.text))
                        AddText(sheet.transform, section.text, 19, PaperInk, TextAnchor.UpperLeft, 30f);
                    if (section.heading != null && section.heading.Length > 0)
                        AddTable(sheet.transform, section.heading, section.rows);
                }
            }
        }

        static void AddText(Transform parent, string value, int size, Color color, TextAnchor align, float minH)
        {
            var t = RocUi.Text(parent, "段落", value, size, color, Vector2.zero, Vector2.one, align);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;
            t.lineSpacing = 1.24f;
            var le = t.gameObject.AddComponent<LayoutElement>();
            int lines = value.Split('\n').Sum(l => Mathf.Max(1, Mathf.CeilToInt(l.Length / 40f)));
            le.minHeight = Mathf.Max(minH, lines * (size * 1.42f));
        }

        static void AddTable(Transform parent, string[] heading, NotebookTableRow[] rows)
        {
            var tableGo = new GameObject("表格", typeof(RectTransform));
            tableGo.transform.SetParent(parent, false);
            var tv = tableGo.AddComponent<VerticalLayoutGroup>();
            tv.spacing = -1f;
            tv.childControlWidth = true;
            tv.childControlHeight = true;
            tv.childForceExpandWidth = true;
            tv.childForceExpandHeight = false;
            tableGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            AddTableRow(tableGo.transform, heading, true);
            if (rows != null)
            {
                foreach (var r in rows)
                    if (r?.cells != null && r.cells.Length > 0) AddTableRow(tableGo.transform, r.cells, false);
            }
        }

        static void AddTableRow(Transform parent, string[] cells, bool isHeader)
        {
            var rowGo = new GameObject(isHeader ? "表头" : "表行", typeof(RectTransform));
            rowGo.transform.SetParent(parent, false);
            var hl = rowGo.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = -1f;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = true;
            hl.childForceExpandHeight = true;
            int maxChars = cells.Max(c => c?.Length ?? 0);
            int estLines = Mathf.Max(1, Mathf.CeilToInt(maxChars / 14f));
            var rle = rowGo.AddComponent<LayoutElement>();
            rle.minHeight = isHeader ? 40f : Mathf.Max(38f, estLines * 26f + 12f);

            foreach (var raw in cells)
            {
                var cell = RocUi.Sliced(rowGo.transform, "格", isHeader ? "table-head" : "table-cell", Color.white, Vector2.zero, Vector2.one);
                var label = RocUi.Text(cell.transform, "字", raw ?? "", isHeader ? 17 : 16, PaperInk,
                    new Vector2(.05f, .06f), new Vector2(.95f, .94f), TextAnchor.MiddleLeft);
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.supportRichText = false;
            }
        }

        static NotebookDocumentData MakeDoc(string title, string issuer, string date, string number, params NotebookSectionData[] sections) =>
            new NotebookDocumentData { title = title, issuer = issuer, date = date, number = number, sections = sections };

        static NotebookSectionData TextSection(string title, string text) =>
            new NotebookSectionData { title = title, text = text, heading = Array.Empty<string>(), rows = Array.Empty<NotebookTableRow>() };

        static NotebookSectionData TableSection(string title, string[] heading, NotebookTableRow[] rows) =>
            new NotebookSectionData { title = title, text = rows.Length == 0 ? "当前暂无登记记录。" : "", heading = heading, rows = rows };

        static NotebookTableRow Row(params string[] cells) => new NotebookTableRow { cells = cells };
    }
}

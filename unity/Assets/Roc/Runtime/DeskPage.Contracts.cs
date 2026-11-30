using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed partial class DeskPage
    {
        static readonly Color ContractMuted = new Color32(107, 96, 79, 255);
        static readonly Color ContractRule = new Color32(130, 116, 91, 220);
        static readonly string[] ChineseMonths = { "四", "五", "六", "七" };

        [Header("1:1 认购与退出文书")]
        [SerializeField] GameObject contractOverlay;
        [SerializeField] Button contractBackBtn;
        [SerializeField] GameObject contractCoversRoot;
        [SerializeField] Button coverSubBtn, coverExitBtn;
        [SerializeField] Text coverSubNum, coverSubMonth, coverSubCnMonth;
        [SerializeField] Text coverExitNum, coverExitMonth, coverExitCnMonth;

        [SerializeField] GameObject contractReaderRoot;
        [SerializeField] RectTransform contractSheetRect;
        [SerializeField] CanvasGroup contractSheetGroup;
        [SerializeField] Text contractAgreementNo, contractSubTitle, contractFooter;
        [SerializeField] GameObject contractPagerRoot;
        [SerializeField] Button contractPrevBtn, contractNextBtn, contractConfirmBtn;
        [SerializeField] Text contractPageNum, contractConfirmLabel, contractErrorText;

        // Subscription 3 pages
        [SerializeField] GameObject subPage0, subPage1, subPage2;
        [SerializeField] Text subDateText, subKindText, subSettleText, subCashHint;
        [SerializeField] InputField subAmountInput;
        [SerializeField] Text subP1Amount, subP1Settle, subP1SignDate;
        [SerializeField] Button subAckBtn;
        [SerializeField] Image subAckBox;
        [SerializeField] Text subP2FinalAmount;

        // Exit 3 pages (application, preview, result)
        [SerializeField] GameObject exitPage0, exitPage1, exitPage2;
        [SerializeField] Text exitP0Date, exitP0Principal;
        [SerializeField] InputField exitAmountInput, exitReasonInput;
        [SerializeField] Text exitP1Principal, exitP1Quote, exitP1Loss, exitP1Estimated, exitP1Reason, exitP1Date;
        [SerializeField] Button exitAckBtn;
        [SerializeField] Image exitAckBox;
        [SerializeField] Text exitP2Status, exitP2Principal, exitP2Quote, exitP2Received, exitP2Loss, exitP2Record, exitP2Reason;

        enum ContractView { None, Covers, Subscription, Exit }
        ContractView contractView = ContractView.None;
        int contractPage;
        bool contractPrivateMode;
        bool contractAck;
        bool exitSubmitted;
        string exitDraftAmount = "";
        string exitDraftReason = "";
        DeskExitRequest lastExitResult;
        Coroutine pageTurnRoutine;

        void BuildContracts()
        {
            var scrim = P(transform, "认购与退出文书层", new Color32(2, 4, 5, 198), 0, 0, 1, 1);
            scrim.raycastTarget = true;
            contractOverlay = scrim.gameObject;

            // Top-left floating back arrow matching .paper-scene-back
            contractBackBtn = B(scrim.transform, "合同返回", "", 1, .018f, .912f, .056f, .974f, null);
            var backArrow = Art(contractBackBtn.transform, "返回箭头", "UI/paper-back-arrow", .06f, .08f, .94f, .92f, true);
            backArrow.color = new Color32(214, 206, 189, 255);

            BuildContractCovers(scrim.transform);
            BuildContractReader(scrim.transform);
            contractOverlay.SetActive(false);
        }

        void BuildContractCovers(Transform parent)
        {
            var root = R(parent, "业务文件封面区", 0, 0, 1, 1);
            contractCoversRoot = root.gameObject;
            coverSubBtn = BuildSingleCover(root, "投资产品认购文件", "投资产品认购文件", "认购单 · 业务确认书 · 风险揭示书",
                out coverSubNum, out coverSubMonth, out coverSubCnMonth);
            coverExitBtn = BuildSingleCover(root, "退出申请及清算文件", "退出申请及清算文件", "退出申请 · 清算确认单",
                out coverExitNum, out coverExitMonth, out coverExitCnMonth);
        }

        Button BuildSingleCover(Transform parent, string objName, string heading, string subtitle,
            out Text numberText, out Text monthText, out Text cnMonthText)
        {
            var img = RocUi.Sliced(parent, objName, "a4-sheet", Color.white, At(.5f, .5f), At(.5f, .5f));
            img.raycastTarget = true;
            var rect = img.rectTransform;
            rect.sizeDelta = new Vector2(440f, 622f);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var cols = btn.colors;
            cols.normalColor = Color.white;
            cols.highlightedColor = new Color32(255, 252, 244, 255);
            cols.pressedColor = new Color32(236, 228, 212, 255);
            btn.colors = cols;

            var p = img.transform;
            // Masthead: 金鼎财富 (left) | 客户业务文件 (right) + bottom rule
            var mastL = T(p, "抬头左", "金鼎财富", 16, PaperInk, .09f, .868f, .52f, .922f, TextAnchor.MiddleLeft);
            mastL.fontStyle = FontStyle.Bold;
            T(p, "抬头右", "客户业务文件", 14, PaperInk, .52f, .868f, .90f, .922f, TextAnchor.MiddleRight);
            P(p, "抬头线", ContractRule, .09f, .862f, .90f, .864f);

            numberText = T(p, "文件编号", "文件编号：JD-WY-2026-0401", 13, ContractMuted, .09f, .812f, .90f, .852f, TextAnchor.MiddleRight);

            var brand = T(p, "品牌", "稳 盈 计 划", 32, PaperInk, .08f, .645f, .92f, .735f);
            brand.fontStyle = FontStyle.Bold;
            var h = T(p, "主标题", heading, 24, PaperInk, .06f, .560f, .94f, .635f);
            h.fontStyle = FontStyle.Bold;
            P(p, "中线", ContractRule, .16f, .526f, .84f, .528f);
            T(p, "副标题", subtitle, 14, PaperInk, .08f, .465f, .92f, .515f);

            // Filing lines
            T(p, "客户姓名标", "客户姓名：", 15, PaperInk, .24f, .370f, .48f, .412f, TextAnchor.MiddleLeft);
            T(p, "客户姓名值", "本 人", 15, PaperInk, .47f, .372f, .76f, .414f);
            P(p, "姓名下划线", ContractRule, .47f, .371f, .76f, .373f);
            monthText = T(p, "业务月份", "业务月份：2026年4月", 15, PaperInk, .24f, .322f, .80f, .364f, TextAnchor.MiddleLeft);

            // Footer
            T(p, "落款组", "金鼎财富客户服务组", 15, PaperInk, .10f, .165f, .90f, .205f);
            cnMonthText = T(p, "落款月", "二〇二六年四月", 15, PaperInk, .10f, .125f, .90f, .165f);
            T(p, "留存标", "业务留存文件　｜　游戏虚构材料", 11, ContractMuted, .10f, .062f, .90f, .100f);

            return btn;
        }

        void BuildContractReader(Transform parent)
        {
            var root = R(parent, "A4文书阅读区", 0, 0, 1, 1);
            contractReaderRoot = root.gameObject;

            // Exact 210:297 A4 archival paper sheet centered (536 x 758 fits cleanly on both 1600x900 and 844x390!)
            var sheetImg = RocUi.Sliced(root, "A4认购纸", "a4-sheet", Color.white, At(.5f, .5f), At(.5f, .5f));
            sheetImg.raycastTarget = true;
            contractSheetRect = sheetImg.rectTransform;
            contractSheetRect.sizeDelta = new Vector2(536f, 758f);
            contractSheetRect.anchoredPosition = new Vector2(-38f, 0f);
            contractSheetGroup = sheetImg.gameObject.AddComponent<CanvasGroup>();
            var s = sheetImg.transform;

            // Header matching subscription-paper.css
            contractAgreementNo = T(s, "业务编号", "业务编号：WY-2026-0401", 13, ContractMuted, .07f, .922f, .92f, .962f);
            var h1 = T(s, "项目名", "稳盈计划", 31, PaperInk, .07f, .860f, .92f, .922f);
            h1.fontStyle = FontStyle.Bold;
            contractSubTitle = T(s, "文书名", "投资产品认购单", 23, PaperInk, .07f, .808f, .92f, .860f);
            contractSubTitle.fontStyle = FontStyle.Bold;
            P(s, "页首线", ContractRule, .062f, .796f, .924f, .798f);

            // Body container
            var body = R(s, "正文区域", .062f, .072f, .924f, .786f);
            BuildSubPage0(body);
            BuildSubPage1(body);
            BuildSubPage2(body);
            BuildExitPage0(body);
            BuildExitPage1(body);
            BuildExitPage2(body);

            contractErrorText = T(s, "表单提示", "", 13, new Color32(146, 52, 40, 255), .062f, .048f, .924f, .076f, TextAnchor.MiddleCenter);
            contractFooter = T(s, "页脚", "第 1 页 / 共 3 页 · 游戏虚构道具", 13, ContractMuted, .06f, .016f, .92f, .050f);

            // Right-side outside pager & confirm column matching .subscription-side & 认购单.png
            var side = RocUi.Rect(root, "右侧翻页栏", At(.5f, .5f), At(.5f, .5f));
            side.sizeDelta = new Vector2(118f, 758f);
            side.anchoredPosition = new Vector2(304f, 0f);

            var pager = R(side, "翻页控制", 0f, .090f, 1f, .165f);
            contractPagerRoot = pager.gameObject;
            contractPrevBtn = RocUi.StyledButton(pager, "上一页", "‹", 30, At(0f, 0f), At(.28f, 1f), null, new Color32(222, 212, 189, 255));
            contractPageNum = T(pager, "页码", "1 / 3", 14, new Color32(222, 212, 189, 255), .26f, 0f, .74f, 1f);
            contractNextBtn = RocUi.StyledButton(pager, "下一页", "›", 30, At(.72f, 0f), At(1f, 1f), null, new Color32(222, 212, 189, 255));

            contractConfirmBtn = RocUi.StyledButton(side, "确认认购", "确认", 16, At(.06f, .018f), At(.94f, .084f), "btn-summary-submit", new Color32(228, 218, 194, 255));
            contractConfirmLabel = contractConfirmBtn.GetComponentInChildren<Text>();
        }

        void BuildSubPage0(Transform parent)
        {
            var r = R(parent, "认购第1页", 0, 0, 1, 1);
            subPage0 = r.gameObject;

            T(r, "甲方标", "甲方（认购人）：", 17, PaperInk, 0f, .920f, .36f, .982f, TextAnchor.MiddleLeft);
            T(r, "甲方值", "本人", 17, PaperInk, .34f, .922f, .64f, .982f);
            P(r, "甲方线", ContractRule, .34f, .920f, .64f, .922f);
            T(r, "乙方", "乙方（项目管理方）：金鼎财富（虚构）", 17, PaperInk, 0f, .852f, 1f, .912f, TextAnchor.MiddleLeft);

            var h1 = T(r, "第一条", "第一条　产品基本信息", 18, PaperInk, 0f, .774f, 1f, .834f, TextAnchor.MiddleLeft);
            h1.fontStyle = FontStyle.Bold;

            AddKeyValueRow(r, "产品名称：", "稳盈计划", .706f, .760f);
            subDateText = AddKeyValueRow(r, "业务日期：", "2026年4月1日", .644f, .698f);
            subKindText = AddKeyValueRow(r, "业务类别：", "月初认购", .582f, .636f);
            AddKeyValueRow(r, "宣传收益：", "每月固定收益8%", .520f, .574f);
            subSettleText = AddKeyValueRow(r, "约定结算：", "每月结算，首次为5月1日", .458f, .512f);

            var h2 = T(r, "第二条", "第二条　认购金额", 18, PaperInk, 0f, .376f, 1f, .436f, TextAnchor.MiddleLeft);
            h2.fontStyle = FontStyle.Bold;

            T(r, "币种", "人民币 ¥", 17, PaperInk, 0f, .292f, .22f, .358f, TextAnchor.MiddleLeft);
            subAmountInput = MakeContractAmountInput(r, "认购金额输入", "0.00", .22f, .294f, .60f, .356f);
            T(r, "单位元", "元", 17, PaperInk, .62f, .292f, .74f, .358f, TextAnchor.MiddleLeft);

            subCashHint = T(r, "现金提示", "本人可用现金：¥ 10,000。本次不认购可填写0元。", 14, ContractMuted, 0f, .220f, 1f, .276f, TextAnchor.MiddleLeft);

            T(r, "签字左", "认购人：本人", 15, PaperInk, 0f, .092f, .50f, .152f, TextAnchor.MiddleLeft);
            T(r, "签字右", "业务登记：金鼎财富", 15, PaperInk, .50f, .092f, 1f, .152f, TextAnchor.MiddleRight);
        }

        void BuildSubPage1(Transform parent)
        {
            var r = R(parent, "认购第2页", 0, 0, 1, 1);
            subPage1 = r.gameObject;

            MakeSectionHeading(r, "一、金额登记", .918f, .974f);
            subP1Amount = MakeBodyParagraph(r, "", .796f, .914f);
            subP1Amount.supportRichText = true;

            MakeSectionHeading(r, "二、收益计算", .716f, .772f);
            MakeBodyParagraph(r, "月约定收益率8%，采用单利，不自动复投。以实际未结清本金和持有天数计算；不足整月，按所在自然月实际天数折算。同月各段合并结算到分。", .545f, .712f);

            MakeSectionHeading(r, "三、结算安排", .466f, .522f);
            subP1Settle = MakeBodyParagraph(r, "", .320f, .462f);

            MakeSectionHeading(r, "四、本人确认", .246f, .302f);
            MakeBodyParagraph(r, "本单仅登记本次业务。阅读项目文件不等于已经认购，未确认前不扣除资金。", .136f, .242f);

            T(r, "签字左", "认购人：本人", 15, PaperInk, 0f, .042f, .50f, .102f, TextAnchor.MiddleLeft);
            subP1SignDate = T(r, "签字右", "日期：4月1日", 15, PaperInk, .50f, .042f, 1f, .102f, TextAnchor.MiddleRight);
        }

        void BuildSubPage2(Transform parent)
        {
            var r = R(parent, "认购第3页", 0, 0, 1, 1);
            subPage2 = r.gameObject;

            MakeSectionHeading(r, "致认购人", .922f, .974f);
            MakeBodyParagraph(r, "请阅读以下事项，并结合您已获得的项目材料，自行决定是否参与本次认购。", .828f, .918f);

            MakeSectionHeading(r, "一、收益与付款风险", .756f, .810f);
            MakeBodyParagraph(r, "宣传和约定收益不代表项目实际经营利润，也不等于款项已经支付。实际支付可能延期；已到账与应付未付金额分别登记。", .628f, .752f);

            MakeSectionHeading(r, "二、本金与资金使用风险", .556f, .610f);
            MakeBodyParagraph(r, "认购资金划入项目后，不再计入本人可用现金。项目可能出现资金周转困难，存在本金不能按预期收回的风险。", .428f, .552f);

            MakeSectionHeading(r, "三、材料核实", .356f, .410f);
            MakeBodyParagraph(r, "历史到账回单、项目月报及他人的经历，各自只反映其记载范围。本人应独立核对材料，不将单份资料视为完整保证。", .228f, .352f);

            subAckBtn = BuildAckCheckbox(r, "勾选已阅读认购", "本人已阅读本次认购文件及风险揭示。", .130f, .198f, out subAckBox);
            subP2FinalAmount = T(r, "最终金额", "本次认购金额：<b>¥ 0</b>", 17, PaperInk, 0f, .046f, 1f, .108f, TextAnchor.MiddleLeft);
            subP2FinalAmount.supportRichText = true;
        }

        void BuildExitPage0(Transform parent)
        {
            var r = R(parent, "退出第1页", 0, 0, 1, 1);
            exitPage0 = r.gameObject;

            T(r, "申请人标", "申请人：", 16, PaperInk, 0f, .932f, .20f, .986f, TextAnchor.MiddleLeft);
            T(r, "申请人值", "本人", 16, PaperInk, .19f, .934f, .46f, .986f);
            P(r, "申请人线", ContractRule, .19f, .932f, .46f, .934f);
            T(r, "受理方", "受理方：金鼎财富（虚构）", 16, PaperInk, 0f, .876f, 1f, .926f, TextAnchor.MiddleLeft);

            MakeSectionHeading(r, "一、申请登记", .808f, .860f);
            AddKeyValueRow(r, "项目名称：", "稳盈计划", .754f, .802f);
            exitP0Date = AddKeyValueRow(r, "申请日期：", "2026年5月1日", .700f, .748f);
            exitP0Principal = AddKeyValueRow(r, "未结清本金：", "人民币 ¥ 0.00", .646f, .694f);

            MakeSectionHeading(r, "二、本次申请金额", .578f, .630f);
            T(r, "退币种", "人民币 ¥", 16, PaperInk, 0f, .506f, .22f, .568f, TextAnchor.MiddleLeft);
            exitAmountInput = MakeContractAmountInput(r, "退出金额输入", "0.00", .22f, .508f, .60f, .566f);
            T(r, "退元", "元", 16, PaperInk, .62f, .506f, .74f, .568f, TextAnchor.MiddleLeft);

            MakeSectionHeading(r, "三、退出理由", .438f, .490f);
            var reasonBg = RocUi.Sliced(r, "退出理由输入", "table-cell", new Color32(216, 206, 185, 255), At(0f, .220f), At(1f, .430f));
            reasonBg.raycastTarget = true;
            exitReasonInput = reasonBg.gameObject.AddComponent<InputField>();
            exitReasonInput.targetGraphic = reasonBg;
            var rTxt = T(reasonBg.transform, "理由字", "", 15, PaperInk, .025f, .06f, .975f, .94f, TextAnchor.UpperLeft);
            rTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            var rHint = T(reasonBg.transform, "理由提示", "请填写本次退出理由", 14, ContractMuted, .025f, .06f, .975f, .94f, TextAnchor.UpperLeft);
            exitReasonInput.textComponent = rTxt;
            exitReasonInput.placeholder = rHint;
            exitReasonInput.lineType = InputField.LineType.MultiLineNewline;
            exitReasonInput.characterLimit = 2000;

            T(r, "退出小字", "本申请可涉及本人全部未结清本金中的部分或全部。最终受理情况及实收款项以清算确认单为准。", 13, ContractMuted, 0f, .112f, 1f, .206f, TextAnchor.UpperLeft).horizontalOverflow = HorizontalWrapMode.Wrap;
            T(r, "签字左", "申请人：本人", 15, PaperInk, 0f, .036f, .50f, .092f, TextAnchor.MiddleLeft);
            T(r, "签字右", "受理登记：金鼎财富", 15, PaperInk, .50f, .036f, 1f, .092f, TextAnchor.MiddleRight);
        }

        void BuildExitPage1(Transform parent)
        {
            var r = R(parent, "退出第2页", 0, 0, 1, 1);
            exitPage1 = r.gameObject;

            var status = T(r, "受理状态", "受理状态：待本人确认 · 待审批", 16, PaperInk, 0f, .926f, 1f, .982f, TextAnchor.MiddleLeft);
            status.fontStyle = FontStyle.Bold;
            P(r, "状态线", new Color32(139, 126, 98, 120), 0f, .920f, 1f, .922f);

            MakeSectionHeading(r, "一、本次申请", .850f, .902f);
            exitP1Principal = AddKeyValueRow(r, "申请退出本金：", "¥ 0.00", .796f, .844f, .34f);
            exitP1Quote = AddKeyValueRow(r, "本次清算比例：", "80%", .742f, .790f, .34f);
            exitP1Loss = AddKeyValueRow(r, "按比例折减：", "¥ 0.00", .688f, .736f, .34f);
            exitP1Estimated = AddKeyValueRow(r, "拟结算金额：", "¥ 0.00", .634f, .682f, .34f);

            MakeSectionHeading(r, "二、申请理由", .562f, .614f);
            exitP1Reason = MakeBodyParagraph(r, "", .442f, .556f);

            MakeSectionHeading(r, "三、清算事项", .376f, .428f);
            MakeBodyParagraph(r, "上述金额为本次申请的清算条件，尚未实际到账。申请获准后，按本单比例结算；未获批准时，本次不付款，申请本金仍在项目内登记。\n本单确认后登记本次申请，本月月初业务办理随即结束。", .186f, .372f);

            exitAckBtn = BuildAckCheckbox(r, "勾选已阅读退出", "本人已阅读并确认本次申请及清算条件。", .104f, .168f, out exitAckBox);
            T(r, "签字左", "申请人：本人", 15, PaperInk, 0f, .028f, .50f, .084f, TextAnchor.MiddleLeft);
            exitP1Date = T(r, "签字右", "登记日期：5月1日", 15, PaperInk, .50f, .028f, 1f, .084f, TextAnchor.MiddleRight);
        }

        void BuildExitPage2(Transform parent)
        {
            var r = R(parent, "退出结果页", 0, 0, 1, 1);
            exitPage2 = r.gameObject;

            exitP2Status = T(r, "结果状态", "受理结果：已批准 · 清算完成", 16, PaperInk, 0f, .926f, 1f, .982f, TextAnchor.MiddleLeft);
            exitP2Status.fontStyle = FontStyle.Bold;
            P(r, "结果线", new Color32(139, 126, 98, 120), 0f, .920f, 1f, .922f);

            MakeSectionHeading(r, "一、申请登记", .850f, .902f);
            exitP2Principal = AddKeyValueRow(r, "申请退出本金：", "¥ 0.00", .796f, .844f, .34f);
            exitP2Quote = AddKeyValueRow(r, "本次清算比例：", "80%", .742f, .790f, .34f);
            exitP2Received = AddKeyValueRow(r, "实际到账：", "¥ 0.00", .688f, .736f, .34f);
            exitP2Received.fontStyle = FontStyle.Bold;
            exitP2Loss = AddKeyValueRow(r, "本次折减：", "¥ 0.00", .634f, .682f, .34f);

            MakeSectionHeading(r, "二、清算记录", .558f, .610f);
            exitP2Record = MakeBodyParagraph(r, "", .400f, .552f);

            MakeSectionHeading(r, "三、申请理由存档", .328f, .380f);
            exitP2Reason = MakeBodyParagraph(r, "", .140f, .322f);

            T(r, "签字左", "申请人：本人", 15, PaperInk, 0f, .036f, .50f, .092f, TextAnchor.MiddleLeft);
            T(r, "签字右", "业务受理：金鼎财富", 15, PaperInk, .50f, .036f, 1f, .092f, TextAnchor.MiddleRight);
        }

        Text AddKeyValueRow(Transform parent, string label, string value, float y0, float y1, float split = .28f)
        {
            T(parent, label, label, 16, PaperInk, 0f, y0, split, y1, TextAnchor.MiddleLeft);
            return T(parent, label + "值", value, 16, PaperInk, split, y0, 1f, y1, TextAnchor.MiddleLeft);
        }

        void MakeSectionHeading(Transform parent, string text, float y0, float y1)
        {
            var t = T(parent, text, text, 17, PaperInk, 0f, y0, 1f, y1, TextAnchor.MiddleLeft);
            t.fontStyle = FontStyle.Bold;
        }

        Text MakeBodyParagraph(Transform parent, string text, float y0, float y1)
        {
            var t = T(parent, "段落", text, 15, PaperInk, 0f, y0, 1f, y1, TextAnchor.UpperLeft);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.lineSpacing = 1.32f;
            return t;
        }

        InputField MakeContractAmountInput(Transform parent, string name, string placeholder, float x0, float y0, float x1, float y1)
        {
            var bg = RocUi.Sliced(parent, name, "number-input-bg", Color.white, At(x0, y0), At(x1, y1));
            bg.raycastTarget = true;
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            var txt = T(bg.transform, "输入值", "", 17, PaperInk, .04f, 0f, .96f, 1f, TextAnchor.MiddleLeft);
            var hint = T(bg.transform, "占位", placeholder, 16, ContractMuted, .04f, 0f, .96f, 1f, TextAnchor.MiddleLeft);
            field.textComponent = txt;
            field.placeholder = hint;
            field.contentType = InputField.ContentType.DecimalNumber;
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = 14;
            return field;
        }

        Button BuildAckCheckbox(Transform parent, string name, string caption, float y0, float y1, out Image boxImg)
        {
            var btn = RocUi.StyledButton(parent, name, "", 1, At(0f, y0), At(1f, y1), null, PaperInk);
            boxImg = Art(btn.transform, "勾选框", "UI/checkbox-off", 0f, .20f, .058f, .80f, true);
            T(btn.transform, "勾选文", caption, 15, PaperInk, .078f, 0f, 1f, 1f, TextAnchor.MiddleLeft);
            return btn;
        }

        void HookContracts()
        {
            if (contractBackBtn == null) return;
            contractBackBtn.onClick.AddListener(HandleContractBack);
            coverSubBtn.onClick.AddListener(() => OpenSubscriptionPaper(false));
            coverExitBtn.onClick.AddListener(OpenExitPaper);
            contractPrevBtn.onClick.AddListener(() => StepContractPage(-1));
            contractNextBtn.onClick.AddListener(() => StepContractPage(1));
            contractConfirmBtn.onClick.AddListener(ConfirmContractAction);
            subAckBtn.onClick.AddListener(ToggleContractAck);
            exitAckBtn.onClick.AddListener(ToggleContractAck);
            subAmountInput.onValueChanged.AddListener(val => { investmentAmount = val; contractAck = false; });
            exitAmountInput.onValueChanged.AddListener(val => { exitDraftAmount = val; contractAck = false; });
            exitReasonInput.onValueChanged.AddListener(val => { exitDraftReason = val; contractAck = false; });
        }

        void CloseContracts()
        {
            if (pageTurnRoutine != null) { StopCoroutine(pageTurnRoutine); pageTurnRoutine = null; }
            if (contractSheetRect != null)
            {
                contractSheetRect.localRotation = Quaternion.identity;
                contractSheetRect.pivot = At(.5f, .5f);
                contractSheetRect.anchoredPosition = new Vector2(-38f, 0f);
            }
            if (contractSheetGroup != null) contractSheetGroup.alpha = 1f;
            if (contractOverlay != null) contractOverlay.SetActive(false);
            contractView = ContractView.None;
        }

        void OpenBusinessCovers()
        {
            if (data == null || data.day != 1) return;
            ClosePaper();
            Sound(paperFlip);
            contractView = ContractView.Covers;
            contractPrivateMode = false;
            contractOverlay.SetActive(true);
            RenderContractView();
        }

        void OpenSubscriptionPaper(bool privateOrder)
        {
            ClosePaper();
            Sound(paperFlip);
            contractView = ContractView.Subscription;
            contractPrivateMode = privateOrder;
            contractPage = 0;
            contractAck = false;
            if (privateOrder) investmentAmount = "";
            contractOverlay.SetActive(true);
            RenderContractView();
        }

        void OpenExitPaper()
        {
            if (data == null || !data.CanExit) return;
            Sound(paperFlip);
            contractView = ContractView.Exit;
            contractPrivateMode = false;
            contractPage = 0;
            contractAck = false;
            exitSubmitted = false;
            contractOverlay.SetActive(true);
            RenderContractView();
        }

        void HandleContractBack()
        {
            Sound(paperFlip);
            if (contractView == ContractView.Covers || contractPrivateMode || (contractView == ContractView.Exit && exitSubmitted))
            {
                CloseContracts();
                return;
            }
            contractView = ContractView.Covers;
            RenderContractView();
        }

        void ToggleContractAck()
        {
            contractAck = !contractAck;
            Sound(cardTap);
            RenderContractView();
        }

        void StepContractPage(int delta)
        {
            if (contractErrorText != null) contractErrorText.text = "";
            if (contractView == ContractView.Subscription)
            {
                if (delta > 0 && contractPage == 0)
                {
                    string raw = string.IsNullOrWhiteSpace(investmentAmount) ? "0" : investmentAmount.Trim();
                    if (!DeskCampaign.ParseCents(raw, out int cents) || cents > data.cash)
                    {
                        if (contractErrorText != null) contractErrorText.text = "请填写可用现金范围内的金额，最多两位小数。";
                        return;
                    }
                    investmentAmount = raw;
                }
                int next = Mathf.Clamp(contractPage + delta, 0, 2);
                if (next == contractPage) return;
                Sound(paperFlip);
                contractPage = next;
                TriggerPageTurn(delta);
            }
            else if (contractView == ContractView.Exit && !exitSubmitted)
            {
                if (delta > 0 && contractPage == 0)
                {
                    if (!DeskCampaign.ParseCents(exitDraftAmount, out int cents) || cents <= 0 || cents > data.principal)
                    {
                        if (contractErrorText != null) contractErrorText.text = "请填写未结清本金范围内的退出金额，最多两位小数。";
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(exitDraftReason) || exitDraftReason.Length > 2000)
                    {
                        if (contractErrorText != null) contractErrorText.text = "请填写本次退出理由（不超过2000字）。";
                        return;
                    }
                }
                int next = Mathf.Clamp(contractPage + delta, 0, 1);
                if (next == contractPage) return;
                Sound(paperFlip);
                contractPage = next;
                TriggerPageTurn(delta);
            }
        }

        void TriggerPageTurn(int direction)
        {
            if (pageTurnRoutine != null) StopCoroutine(pageTurnRoutine);
            RenderContractView();
            if (isActiveAndEnabled) pageTurnRoutine = StartCoroutine(AnimatePageTurn(direction));
        }

        IEnumerator AnimatePageTurn(int direction)
        {
            // Smooth 3D Y-axis paper turn around binding edge matching paper-page-motion.js
            bool forward = direction >= 0;
            contractSheetRect.pivot = forward ? At(0f, .5f) : At(1f, .5f);
            float baseX = -38f + (forward ? -contractSheetRect.sizeDelta.x * .5f : contractSheetRect.sizeDelta.x * .5f);
            contractSheetRect.anchoredPosition = new Vector2(baseX, 0f);
            float startAngle = forward ? 22f : -22f;
            const float duration = .32f;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float p = Mathf.Clamp01(t / duration);
                float ease = 1f - Mathf.Pow(1f - p, 3f);
                contractSheetRect.localRotation = Quaternion.Euler(0f, Mathf.Lerp(startAngle, 0f, ease), 0f);
                contractSheetGroup.alpha = Mathf.Lerp(.78f, 1f, ease);
                yield return null;
            }
            contractSheetRect.localRotation = Quaternion.identity;
            contractSheetRect.pivot = At(.5f, .5f);
            contractSheetRect.anchoredPosition = new Vector2(-38f, 0f);
            contractSheetGroup.alpha = 1f;
            pageTurnRoutine = null;
        }

        void ConfirmContractAction()
        {
            if (!contractAck) return;
            if (contractView == ContractView.Subscription && contractPage == 2)
            {
                string raw = string.IsNullOrWhiteSpace(investmentAmount) ? "0" : investmentAmount.Trim();
                if (!DeskCampaign.ParseCents(raw, out int cents) || cents > data.cash)
                {
                    if (contractErrorText != null) contractErrorText.text = "可用现金已变化，请重新核对认购金额。";
                    contractPage = 0;
                    RenderContractView();
                    return;
                }
                bool crisisBefore = data.ThisMonthCrisis;
                if (contractPrivateMode ? !data.DecidePrivate(cents) : !data.Begin(cents)) return;
                investmentAmount = "";
                contractAck = false;
                UpdateRecordsAndPersist();
                Render();
                CloseContracts();
                if (!contractPrivateMode) PlayDeal(true);
                if (!crisisBefore && data.ThisMonthCrisis)
                {
                    Game.TriggerCrisisDuck();
                    Notify("收到一份新的付款通知。");
                }
            }
            else if (contractView == ContractView.Exit && contractPage == 1 && !exitSubmitted)
            {
                if (!DeskCampaign.ParseCents(exitDraftAmount, out int cents) || cents <= 0 || cents > data.principal || string.IsNullOrWhiteSpace(exitDraftReason))
                {
                    if (contractErrorText != null) contractErrorText.text = "本金记录或退出理由无效，请返回核对。";
                    contractPage = 0;
                    RenderContractView();
                    return;
                }
                var result = data.ApplyExit(cents, exitDraftReason.Trim());
                if (result == null)
                {
                    if (contractErrorText != null) contractErrorText.text = "申请金额或办理日期无效。";
                    return;
                }
                lastExitResult = result;
                exitSubmitted = true;
                contractPage = 2;
                Sound(paperFlip);
                UpdateRecordsAndPersist();
                Render();
                TriggerPageTurn(1);
            }
        }

        void RenderContractView()
        {
            if (data == null || contractOverlay == null) return;
            if (contractErrorText != null) contractErrorText.text = "";
            bool isCovers = contractView == ContractView.Covers;
            contractCoversRoot.SetActive(isCovers);
            contractReaderRoot.SetActive(!isCovers);

            int m = data.month;
            string mm = m.ToString("00");
            string cnMonth = ChineseMonths[Mathf.Clamp(m - 4, 0, 3)];

            if (isCovers)
            {
                bool canExit = data.CanExit;
                coverSubBtn.gameObject.SetActive(true);
                coverExitBtn.gameObject.SetActive(canExit);
                ((RectTransform)coverSubBtn.transform).anchoredPosition = canExit ? new Vector2(-242f, 0f) : Vector2.zero;
                ((RectTransform)coverExitBtn.transform).anchoredPosition = new Vector2(242f, 0f);
                coverSubNum.text = $"文件编号：JD-WY-2026-{mm}01";
                coverSubMonth.text = $"业务月份：2026年{m}月";
                coverSubCnMonth.text = $"二〇二六年{cnMonth}月";
                coverExitNum.text = $"文件编号：JD-WY-2026-{mm}02";
                coverExitMonth.text = $"业务月份：2026年{m}月";
                coverExitCnMonth.text = $"二〇二六年{cnMonth}月";
                return;
            }

            subPage0.SetActive(false); subPage1.SetActive(false); subPage2.SetActive(false);
            exitPage0.SetActive(false); exitPage1.SetActive(false); exitPage2.SetActive(false);

            var cbSpr = RocUi.Sprite(contractAck ? "UI/checkbox-on" : "UI/checkbox-off");

            if (contractView == ContractView.Subscription)
            {
                string[] titles = { "投资产品认购单", "认购业务确认书", "风险揭示书" };
                contractAgreementNo.text = $"业务编号：WY-2026-{mm}{(contractPrivateMode ? "02" : "01")}";
                contractSubTitle.text = titles[Mathf.Clamp(contractPage, 0, 2)];
                contractFooter.text = $"第 {contractPage + 1} 页 / 共 3 页 · 游戏虚构道具";

                contractPagerRoot.SetActive(true);
                contractPrevBtn.interactable = contractPage > 0;
                contractNextBtn.interactable = contractPage < 2;
                contractPageNum.text = $"{contractPage + 1} / 3";
                contractConfirmBtn.gameObject.SetActive(contractPage == 2);
                contractConfirmLabel.text = "确认";
                contractConfirmBtn.interactable = contractAck;

                int parsed = DeskCampaign.ParseCents(string.IsNullOrWhiteSpace(investmentAmount) ? "0" : investmentAmount, out int c) ? c : 0;
                string formattedAmt = DeskCampaign.Money(parsed);

                if (contractPage == 0)
                {
                    subPage0.SetActive(true);
                    subDateText.text = $"2026年{m}月{data.day}日";
                    subKindText.text = contractPrivateMode ? "老客户额外认购" : "月初认购";
                    subSettleText.text = $"每月结算，首次为{m + 1}月1日";
                    subCashHint.text = $"本人可用现金：¥ {DeskCampaign.Money(data.cash)}。本次不认购可填写0元。";
                    subAmountInput.SetTextWithoutNotify(investmentAmount);
                }
                else if (contractPage == 1)
                {
                    subPage1.SetActive(true);
                    subP1Amount.text = $"本次申请认购人民币 <b>¥\u00A0{formattedAmt}</b>。经本人确认后，从可用现金中划入项目认购登记。";
                    subP1Settle.text = $"本次认购的首次约定结算日为2026年{m + 1}月1日。约定金额与实际到账分别记录；最终以本人资金流水、到账回单为准。";
                    subP1SignDate.text = $"日期：{m}月{data.day}日";
                }
                else
                {
                    subPage2.SetActive(true);
                    if (cbSpr != null) subAckBox.sprite = cbSpr;
                    subP2FinalAmount.text = $"本次认购金额：<b>¥\u00A0{formattedAmt}</b>";
                }
            }
            else if (contractView == ContractView.Exit)
            {
                contractAgreementNo.text = $"业务编号：TC-2026-{mm}01";
                contractSubTitle.text = contractPage == 0 ? "项目退出申请书" : "项目清算确认单";
                int pageNum = contractPage == 0 ? 1 : 2;
                contractFooter.text = $"第 {pageNum} 页 / 共 2 页 · 游戏虚构道具";

                contractPagerRoot.SetActive(!exitSubmitted);
                contractPrevBtn.interactable = contractPage == 1;
                contractNextBtn.interactable = contractPage == 0;
                contractPageNum.text = $"{pageNum} / 2";
                contractConfirmBtn.gameObject.SetActive(!exitSubmitted && contractPage == 1);
                contractConfirmLabel.text = "确认申请";
                contractConfirmBtn.interactable = contractAck;

                int req = DeskCampaign.ParseCents(exitDraftAmount, out int ec) ? ec : 0;
                int est = (int)(((long)req * data.Quotes + 50) / 100);

                if (contractPage == 0)
                {
                    exitPage0.SetActive(true);
                    exitP0Date.text = $"2026年{m}月{data.day}日";
                    exitP0Principal.text = $"人民币 ¥ {DeskCampaign.Money(data.principal)}";
                    exitAmountInput.SetTextWithoutNotify(exitDraftAmount);
                    exitReasonInput.SetTextWithoutNotify(exitDraftReason);
                }
                else if (contractPage == 1)
                {
                    exitPage1.SetActive(true);
                    exitP1Principal.text = $"¥ {DeskCampaign.Money(req)}";
                    exitP1Quote.text = $"{data.Quotes}%";
                    exitP1Loss.text = $"¥ {DeskCampaign.Money(req - est)}";
                    exitP1Estimated.text = $"¥ {DeskCampaign.Money(est)}";
                    exitP1Reason.text = exitDraftReason;
                    exitP1Date.text = $"登记日期：{m}月{data.day}日";
                    if (cbSpr != null) exitAckBox.sprite = cbSpr;
                }
                else if (lastExitResult != null)
                {
                    exitPage2.SetActive(true);
                    exitP2Status.text = lastExitResult.approved ? "受理结果：已批准 · 清算完成" : "受理结果：未获批准";
                    exitP2Principal.text = $"¥ {DeskCampaign.Money(lastExitResult.amount)}";
                    exitP2Quote.text = $"{data.Quotes}%";
                    exitP2Received.text = $"¥ {DeskCampaign.Money(lastExitResult.received)}";
                    exitP2Loss.text = $"¥ {DeskCampaign.Money(lastExitResult.amount - lastExitResult.received)}";
                    exitP2Record.text = lastExitResult.approved
                        ? "本次申请已按上述清算条件办理，实际到账款项已记入本人资金流水，相关本金同步结清。"
                        : "本次申请未获批准，未产生实际付款，申请本金未予结清。本单所列清算比例未实际执行。";
                    exitP2Reason.text = exitDraftReason;
                }
            }
        }
    }
}

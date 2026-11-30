using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed partial class InvestigationPage
    {
        static InputField MakeInput(Transform parent, string name, string placeholder, int size,
            float x0, float y0, float x1, float y1, int limit, bool multiline = false, bool dark = false, bool ruled = false)
        {
            Image image;
            if (ruled)
            {
                image = RocUi.Picture(parent, name, "UI/ruled-textarea", V(x0, y0), V(x1, y1), false);
            }
            else
            {
                image = RocUi.Sliced(parent, name, dark ? "btn-board" : "table-cell",
                    dark ? new Color32(12, 14, 13, 228) : new Color32(216, 206, 185, 255), V(x0, y0), V(x1, y1));
            }
            image.raycastTarget = true;
            var element = image.gameObject.AddComponent<InputField>();
            element.targetGraphic = image;
            var alignment = multiline ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            Color ink = dark ? new Color32(221, 220, 207, 255) : CardInk;
            Color hintInk = dark ? new Color32(124, 130, 118, 255) : new Color32(117, 102, 83, 255);
            var contents = Label(image.transform, "输入文字", "", size, ink, .025f, .07f, .975f, .93f, alignment);
            contents.supportRichText = false;
            contents.lineSpacing = multiline ? 1.45f : 1f;
            var hint = Label(image.transform, "占位说明", placeholder, size, hintInk, .025f, .07f, .975f, .93f, alignment);
            element.textComponent = contents;
            element.placeholder = hint;
            element.characterLimit = limit;
            element.lineType = multiline ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
            element.customCaretColor = true;
            element.caretColor = ink;
            return element;
        }

        static RectTransform Scroll(Transform parent, string name, float x0, float y0, float x1, float y1, float spacing)
        {
            var frame = Panel(parent, name, Color.clear, x0, y0, x1, y1);
            var scroll = frame.gameObject.AddComponent<ScrollRect>();
            var viewport = Panel(frame.transform, "滚动窗口", Color.clear, 0, 0, 1, 1);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = RocUi.Rect(viewport.transform, "可滚动内容", V(0, 1), V(1, 1));
            content.pivot = V(.5f, 1);
            content.sizeDelta = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;
            scroll.viewport = viewport.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 42f;
            return content;
        }

        void BuildDocumentsAndReport()
        {
            recordDialog = Panel(transform, "档案阅读遮罩", new Color32(4, 5, 4, 215), 0, 0, 1, 1).gameObject;
            var shell = RocUi.Sliced(recordDialog.transform, "档案纸", "reader-shell", Color.white, V(.14f, .045f), V(.86f, .955f));
            shell.raycastTarget = true;
            var paper = shell.transform;
            Panel(paper, "档案页首", new Color32(16, 21, 16, 255), .004f, .912f, .996f, .996f).raycastTarget = false;
            Panel(paper, "档案页首线", new Color32(139, 142, 114, 110), .004f, .910f, .996f, .912f).raycastTarget = false;
            recordTitle = Label(paper, "档案标题", "", 22, new Color32(221, 215, 198, 255), .03f, .915f, .68f, .992f);
            recordHintButton = RocUi.StyledButton(paper, "查看提示", "查看提示", 17, V(.72f, .924f), V(.85f, .984f), null, new Color32(191, 182, 141, 255));
            recordClose = Btn(paper, "关闭档案", "关闭", 17, .87f, .924f, .972f, .984f, false);
            Panel(paper, "档案内容底", new Color32(34, 37, 31, 255), .004f, .006f, .996f, .910f).raycastTarget = false;
            recordHintText = Label(paper, "档案提示", "", 17, new Color32(214, 202, 162, 255), .03f, .848f, .97f, .906f, TextAnchor.MiddleLeft);
            recordHintText.gameObject.SetActive(false);
            recordBody = Scroll(paper, "档案正文", .025f, .016f, .975f, .898f, 16f);
            recordArt = RocUi.Picture(paper, "卡面完整原画", "", V(.06f, .04f), V(.94f, .88f), true);
            recordArt.raycastTarget = false;
            recordArt.gameObject.SetActive(false);
            recordDialog.SetActive(false);

            // Summary report modal matching preview-report-open.png & summary-paper.css
            reportDialog = Panel(transform, "调查总结遮罩", new Color32(4, 5, 4, 218), 0, 0, 1, 1).gameObject;
            var sheetImg = RocUi.Sliced(reportDialog.transform, "调查总结纸", "paper-sheet", Color.white, V(.205f, .038f), V(.795f, .962f));
            sheetImg.raycastTarget = true;
            var sheet = sheetImg.transform;
            // Subtle header strip ("调查总结" left, borderless "×" right)
            Panel(sheet, "页首底", new Color32(113, 96, 71, 14), .006f, .930f, .994f, .994f).raycastTarget = false;
            Panel(sheet, "页首线", new Color32(130, 116, 91, 110), .006f, .928f, .994f, .930f).raycastTarget = false;
            Label(sheet, "页首标", "调查总结", 17, new Color32(92, 81, 66, 255), .040f, .932f, .50f, .992f);
            reportClose = RocUi.StyledButton(sheet, "关闭调查总结", "×", 28, V(.915f, .932f), V(.978f, .992f), null, new Color32(92, 81, 66, 255));

            // Centered archival document heading
            Label(sheet, "案卷号", "R . O . C  ·  案卷 07", 13, new Color32(92, 81, 66, 255), .06f, .878f, .94f, .916f, TextAnchor.MiddleCenter);
            var docH3 = Label(sheet, "标题", "个 人 调 查 报 告", 29, CardInk, .06f, .815f, .94f, .878f, TextAnchor.MiddleCenter);
            docH3.fontStyle = FontStyle.Bold;
            Label(sheet, "调查人", "调查人：我", 15, new Color32(92, 81, 66, 255), .055f, .765f, .48f, .808f, TextAnchor.MiddleLeft);
            reportDate = Label(sheet, "记录日期", "记录日期：7月2日", 15, new Color32(92, 81, 66, 255), .52f, .765f, .945f, .808f, TextAnchor.MiddleRight);
            Panel(sheet, "题头分割线", new Color32(130, 116, 91, 210), .055f, .761f, .945f, .763f).raycastTarget = false;

            var reportBody = Scroll(sheet, "报告可滚动正文", .055f, .102f, .945f, .750f, 18f);
            reportProgress = RocUi.Text(reportBody, "作答进度", "", 15, new Color32(92, 81, 66, 255), Vector2.zero, Vector2.one, TextAnchor.MiddleLeft);
            reportProgress.raycastTarget = false;
            reportProgress.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

            reportFields = new InputField[catalog.reportFields.Length];
            for (var index = 0; index < catalog.reportFields.Length; index++)
            {
                var definition = catalog.reportFields[index];
                var row = RocUi.Rect(reportBody, "报告 · " + definition.id, Vector2.zero, Vector2.one);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 192f;
                var num = Label(row, "题号", "0" + (index + 1), 19, new Color32(124, 73, 56, 255), 0f, .79f, .055f, .99f, TextAnchor.MiddleLeft);
                num.fontStyle = FontStyle.Bold;
                Label(row, "问题", definition.label, 17, CardInk, .055f, .79f, 1f, .99f, TextAnchor.MiddleLeft);
                reportFields[index] = MakeInput(row, "玩家草稿", "", 16, 0f, .02f, 1f, .75f, 50000, multiline: true, ruled: true);
            }
            AddPaperBlock(reportBody, "准备好迎接「结局」了么……", 17, 42f, new Color32(124, 73, 56, 255), TextAnchor.MiddleCenter);

            // Tinted footer bar matching summary-paper.css ([ 结局 ] left of [ 导出调查记录 ])
            Panel(sheet, "页脚线", new Color32(130, 116, 91, 130), .006f, .092f, .994f, .094f).raycastTarget = false;
            Panel(sheet, "页脚底", new Color32(191, 174, 143, 72), .006f, .006f, .994f, .092f).raycastTarget = false;
            reportNotice = Label(sheet, "报告反馈", "", 14, new Color32(92, 81, 66, 255), .045f, .016f, .60f, .084f);
            reportSubmit = RocUi.StyledButton(sheet, "提交并观看结局", "结局", 16, V(.645f, .022f), V(.745f, .078f), "btn-summary-submit", new Color32(225, 212, 185, 255));
            export = Btn(sheet, "导出调查记录", "导出调查记录", 15, .760f, .022f, .945f, .078f, true);
            reportDialog.SetActive(false);
        }

        static void AddPaperBlock(Transform parent, string value, int size, float minHeight, Color color, TextAnchor align = TextAnchor.UpperLeft)
        {
            if (string.IsNullOrEmpty(value)) return;
            var item = RocUi.Text(parent, "正文段落", value, size, color, Vector2.zero, Vector2.one, align);
            item.raycastTarget = false;
            item.supportRichText = false;
            item.horizontalOverflow = HorizontalWrapMode.Wrap;
            item.verticalOverflow = VerticalWrapMode.Overflow;
            var layout = item.gameObject.AddComponent<LayoutElement>();
            const int charactersPerLine = 45;
            var lines = value.Split('\n').Sum(line => Mathf.Max(1, Mathf.CeilToInt(line.Length / (float)charactersPerLine)));
            layout.minHeight = Mathf.Max(minHeight, lines * (size + 7f));
        }

        void ToggleRecordHint()
        {
            if (recordHintText == null) return;
            string hint = RocDocuments.Hint(activeRecordId);
            if (string.IsNullOrEmpty(hint)) { recordHintText.gameObject.SetActive(false); return; }
            bool next = !recordHintText.gameObject.activeSelf;
            recordHintText.text = "【查阅提示】" + hint;
            recordHintText.gameObject.SetActive(next);
        }

        public void ShowCard(string id)
        {
            if (rules == null || !rules.Visible(id)) return;
            var card = cards[id];
            activeRecordId = id;
            if (!notebook.read.Contains(id))
            {
                notebook.read.Add(id);
                notebook.Save(Game);
            }
            if (id == "D12B") DeskPage.MarkAllCrisesRead(Game);
            CheckNewTopics();
            Refresh();

            if (recordHintText != null) recordHintText.gameObject.SetActive(false);
            string hint = RocDocuments.Hint(id);
            if (recordHintButton != null) recordHintButton.gameObject.SetActive(!string.IsNullOrEmpty(hint));

            var recordScroll = recordBody.GetComponentInParent<ScrollRect>(true);
            var scrollRoot = recordScroll != null ? recordScroll.gameObject : null;
            bool showFullArt = card.IsTask && id != "invitation" && !string.IsNullOrEmpty(card.art);
            if (showFullArt && recordArt != null)
            {
                var sprite = RocUi.Sprite(card.art);
                if (sprite != null)
                {
                    Play(cardSound, .52f);
                    recordTitle.text = card.title;
                    if (scrollRoot != null) scrollRoot.SetActive(false);
                    recordArt.sprite = sprite;
                    recordArt.color = Color.white;
                    recordArt.gameObject.SetActive(true);
                    recordDialog.SetActive(true);
                    return;
                }
            }

            Play(paperSound, .32f);
            if (recordArt != null) recordArt.gameObject.SetActive(false);
            if (scrollRoot != null) scrollRoot.SetActive(true);
            var record = RocDocuments.BuildDynamic(Game, id) ?? card.record;
            recordTitle.text = record?.title ?? card.title;
            recordDialog.SetActive(true);
            Canvas.ForceUpdateCanvases();
            float vpW = recordScroll != null && recordScroll.viewport.rect.width > 100 ? recordScroll.viewport.rect.width : 1040f;
            RocDocuments.PopulateArchive(recordBody, vpW, Game, id, record);
            Canvas.ForceUpdateCanvases();
            if (recordScroll != null) recordScroll.verticalNormalizedPosition = 1f;
        }

        void SaveReportDraft()
        {
            if (!reportDraftDirty) return;
            CancelInvoke(nameof(SaveReportDraft));
            reportDraftDirty = false;
            Game.Persist();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) SaveReportDraft();
        }

        void EnsureReport()
        {
            if (Game.State.report == null || Game.State.report.Length != 4)
                Game.State.report = new string[4];
        }

        public void OpenReport()
        {
            if (notebook == null) return;
            EnsureReport();
            for (var index = 0; index < reportFields.Length; index++)
                reportFields[index].SetTextWithoutNotify(Game.State.report[index] ?? "");
            if (reportDate != null) reportDate.text = $"记录日期：{Game.State.month}月2日";
            reportNotice.text = "";
            RenderReport();
            reportDialog.SetActive(true);
            Game.ReportMusic(true);
            reportFields[0].GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 1f;
        }

        void RenderReport()
        {
            var ready = ReportReady || Game.State.finalUnlocked;
            reportProgress.text = notebook != null && notebook.skipped
                ? "速通测试　现在可以整理你的调查结论。"
                : ready ? "请完成以下四项总结。" : "七月完成 28 项调查作答后开放   " + AnsweredCount + "/28";
            foreach (var input in reportFields) input.interactable = ready;
            reportSubmit.interactable = ready && Game.State.report.All(value => !string.IsNullOrWhiteSpace(value));
        }

        void SkipToReport()
        {
            if (!Game.TestShortcuts) return;
            notebook.skipped = true;
            Game.State.month = 7;
            notebook.baselineMonth = 7;
            notebook.baseline = notebook.Edges().ToList();
            Game.State.linksThisMonth = 0;
            notebook.Save(Game);
            Refresh();
            OpenReport();
        }

        void SubmitReport()
        {
            if (!(ReportReady || Game.State.finalUnlocked) || Game.State.report.Any(string.IsNullOrWhiteSpace)) return;
            Game.State.finalUnlocked = true;
            reportDraftDirty = false;
            CancelInvoke(nameof(SaveReportDraft));
            Game.Persist();
            Game.Go("Ending");
        }

        void ExportRecordWithToast()
        {
            var savedPath = WriteRecordFile();
            if (!string.IsNullOrEmpty(savedPath)) ShowToast("已导出调查记录");
        }

        void ExportRecord()
        {
            var savedPath = WriteRecordFile();
            reportNotice.text = !string.IsNullOrEmpty(savedPath)
                ? "已保存调查记录至 " + savedPath
                : "记录导出失败，请稍后重试。";
        }

        string WriteRecordFile()
        {
            var text = new StringBuilder("# R.O.C · 调查记录\n\n");
            text.AppendLine($"日期：{Game.State.month}月").AppendLine($"已作答：{AnsweredCount}/28").AppendLine();
            foreach (var card in catalog.cards.Where(card => card.IsTask && rules.Visible(card.id)))
            {
                text.AppendLine("## " + card.title);
                foreach (var question in card.questions)
                {
                    var answer = notebook.Find(question.id);
                    if (answer == null) continue;
                    text.AppendLine(question.prompt);
                    text.AppendLine(string.Join(" · ", answer.links.Where(rules.Visible).Select(id => cards[id].title)));
                    if (answer.yesNo >= 0) text.AppendLine(answer.yesNo == 1 ? "是" : "否");
                    foreach (var item in question.fields) text.AppendLine(item.label + "：" + answer.Number(item.id));
                }
                text.AppendLine();
            }
            EnsureReport();
            for (var index = 0; index < catalog.reportFields.Length; index++)
                text.AppendLine("## " + catalog.reportFields[index].label).AppendLine(Game.State.report[index]).AppendLine();
            try
            {
                var path = Path.Combine(Application.persistentDataPath, "R.O.C-调查记录.txt");
                File.WriteAllText(path, text.ToString(), Encoding.UTF8);
                return path;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Roc
{
    public sealed partial class InvestigationPage : RocPage
    {
        [Serializable]
        sealed class ProgressRow
        {
            public string id;
            public Text title;
            public Text count;
            public GameObject lockIcon;
            public RectTransform fill;
        }

        static readonly Color Background = new Color32(24, 28, 29, 255);
        static readonly Color Sidebar = new Color32(34, 39, 39, 255);
        static readonly Color Surface = new Color32(45, 50, 47, 255);
        static readonly Color Grid = new Color32(70, 72, 62, 255);
        static readonly Color CardInk = new Color32(47, 42, 35, 255);
        static readonly Color Paper = new Color32(207, 195, 171, 255);
        static readonly Color PalePaper = new Color32(216, 206, 185, 255);
        static readonly Color Gold = new Color32(219, 186, 129, 255);
        static readonly Color Muted = new Color32(169, 162, 139, 255);
        static readonly Color Red = new Color32(166, 77, 58, 255);
        static readonly Color WireString = new Color32(186, 102, 82, 230);
        static readonly Color Green = new Color32(61, 119, 78, 255);
        static readonly Vector2 Center = new Vector2(.5f, .5f);

        [SerializeField] NotebookCatalogAsset catalog;
        [SerializeField] RectTransform viewport;
        [SerializeField] RectTransform world;
        [SerializeField] NotebookWireGraphic wires;
        [SerializeField] NotebookCardNode[] nodes;
        [SerializeField] NotebookQuestionView[] questions;
        [SerializeField] Button desk, interviews, report, quick, headerExport, fit, organize, resetView, zoomIn, zoomOut;
        [SerializeField] Button all, tasks, notes, conclusions, progressToggle;
        [SerializeField] RectTransform filterUnderline, progressPanelRect;
        [SerializeField] GameObject progressListBox, linkNoticeBox, toastBox;
        [SerializeField] Text progressCaret;
        [SerializeField] ProgressRow[] progressRows;
        [SerializeField] InputField search;
        [SerializeField] RectTransform library;
        [SerializeField] Text libraryCount, linkNotice, zoomScale, toastText;
        [SerializeField] GameObject recordDialog, reportDialog;
        [SerializeField] Text recordTitle, recordHintText, reportProgress, reportNotice, reportDate;
        [SerializeField] Image recordArt;
        [SerializeField] RectTransform recordBody;
        [SerializeField] Button recordClose, recordHintButton, reportClose, reportSubmit, export;
        [SerializeField] InputField[] reportFields;
        [SerializeField] AudioSource effects;
        [SerializeField] AudioClip cardSound, paperSound;

        NotebookState notebook;
        NotebookRules rules;
        Dictionary<string, NotebookCardData> cards;
        Dictionary<string, NotebookQuestionData> questionData;
        Dictionary<string, NotebookCardNode> cardsOnBoard;
        Dictionary<string, NotebookQuestionView> questionViews;
        Dictionary<string, Vector2> authoringPositions;
        string libraryMode = "all";
        string libraryKey;
        string activeRecordId;
        int observedPendingTalks = -1;
        Coroutine toastRoutine;
        bool hooked;
        bool reportDraftDirty;

        public int AnsweredCount => rules == null ? 0 : questionData.Keys.Count(rules.Answered);
        public int CorrectCount => rules == null ? 0 : questionData.Keys.Count(rules.Correct);
        bool ReportReady => notebook != null && Game.State.month == 7 && (notebook.skipped || AnsweredCount == questionData.Count);

        public static NotebookDocumentData GetRecord(string id) =>
            NotebookCatalogAsset.Load().cards.FirstOrDefault(card => card.id == id)?.record;

        public static bool IsCorrect(RocGame game, string id) =>
            new NotebookRules(game, NotebookCatalogAsset.Load(), NotebookState.Restore(game)).Correct(id);

        public static bool HasRead(RocGame game, string id) => NotebookState.Restore(game).read.Contains(id);

        public static void MarkRead(RocGame game, string id)
        {
            var saved = NotebookState.Restore(game);
            if (saved.read.Contains(id)) return;
            saved.read.Add(id);
            saved.Save(game);
        }

        public static string FormatRecord(NotebookDocumentData value)
        {
            if (value == null) return "";
            var output = new StringBuilder();
            output.AppendLine(value.title);
            output.AppendLine(string.Join(" · ", new[] { value.issuer, value.date, value.number }.Where(part => !string.IsNullOrWhiteSpace(part))));
            foreach (var section in value.sections)
            {
                output.AppendLine().AppendLine(section.title);
                if (!string.IsNullOrWhiteSpace(section.text)) output.AppendLine(section.text);
                if (section.heading.Length > 0) output.AppendLine(string.Join("  |  ", section.heading));
                foreach (var row in section.rows) output.AppendLine(string.Join("  |  ", row.cells));
            }
            return output.ToString();
        }

        public override void Shown()
        {
            if (viewport == null) BuildLayout();
            if (!hooked) Hook();
            notebook = NotebookState.Restore(Game);
            rules = new NotebookRules(Game, catalog, notebook);
            if (notebook.baselineMonth != Game.State.month)
            {
                notebook.baselineMonth = Game.State.month;
                notebook.baseline = notebook.Edges().ToList();
                Game.State.linksThisMonth = 0;
                notebook.Save(Game);
            }
            foreach (var node in nodes)
            {
                var place = notebook.positions.Find(item => item.id == node.id);
                node.Root.anchoredPosition = place != null ? place.position : authoringPositions[node.id];
            }
            quick.gameObject.SetActive(Game.TestShortcuts);
            libraryKey = null;
            observedPendingTalks = InterviewsPage.PendingTalkCount(Game);
            if (toastBox != null) toastBox.SetActive(false);
            if (linkNoticeBox != null) linkNoticeBox.SetActive(false);
            Refresh();
        }

        public override void Hidden()
        {
            if (viewport == null) return;
            SaveReportDraft();
            EndLink();
            activeDrag = null;
            touchDistance = 0;
            pinching = false;
            if (toastRoutine != null) { StopCoroutine(toastRoutine); toastRoutine = null; }
            if (toastBox != null) toastBox.SetActive(false);
            recordDialog.SetActive(false);
            reportDialog.SetActive(false); Game.ReportMusic(false);
        }

        void Hook()
        {
            hooked = true;
            cards = catalog.cards.ToDictionary(card => card.id);
            questionData = catalog.cards.SelectMany(card => card.questions).ToDictionary(question => question.id);
            cardsOnBoard = nodes.ToDictionary(node => node.id);
            questionViews = questions.ToDictionary(question => question.id);
            authoringPositions = nodes.ToDictionary(node => node.id, node => node.Root.anchoredPosition);
            desk.onClick.AddListener(() => Game.Go("Desk"));
            interviews.onClick.AddListener(() => Game.Go("Interviews"));
            report.onClick.AddListener(OpenReport);
            quick.onClick.AddListener(SkipToReport);
            if (headerExport != null) headerExport.onClick.AddListener(ExportRecordWithToast);
            fit.onClick.AddListener(Fit);
            organize.onClick.AddListener(Organize);
            if (resetView != null) resetView.onClick.AddListener(ResetCamera);
            zoomIn.onClick.AddListener(() => SetZoom(zoom * 1.15f));
            zoomOut.onClick.AddListener(() => SetZoom(zoom / 1.15f));
            all.onClick.AddListener(() => Filter("all"));
            tasks.onClick.AddListener(() => Filter("task"));
            notes.onClick.AddListener(() => Filter("note"));
            conclusions.onClick.AddListener(() => Filter("conclusion"));
            progressToggle.onClick.AddListener(ToggleProgressPanel);
            search.onValueChanged.AddListener(_ => RenderLibrary());
            recordClose.onClick.AddListener(() => recordDialog.SetActive(false));
            if (recordHintButton != null) recordHintButton.onClick.AddListener(ToggleRecordHint);
            reportClose.onClick.AddListener(() => { SaveReportDraft(); reportDialog.SetActive(false); Game.ReportMusic(false); });
            reportSubmit.onClick.AddListener(SubmitReport);
            export.onClick.AddListener(ExportRecord);

            foreach (var node in nodes)
            {
                var id = node.id;
                if (node.read != null) node.read.onClick.AddListener(() => ShowCard(id));
                if (node.remove != null)
                {
                    node.remove.onClick.AddListener(() =>
                    {
                        if (cards[id].IsTask) return;
                        notebook.placed.Remove(id);
                        if (!notebook.removed.Contains(id)) notebook.removed.Add(id);
                        notebook.Save(Game);
                        Refresh();
                    });
                }
            }
            foreach (var view in questions)
            {
                var id = view.id;
                var definition = questionData[id];
                view.disconnect.onClick.AddListener(() =>
                {
                    notebook.Get(id).links.Clear();
                    SaveAnswers();
                });
                if (view.yes != null) view.yes.onClick.AddListener(() => PutBoolean(id, 1));
                if (view.no != null) view.no.onClick.AddListener(() => PutBoolean(id, 0));
                for (var index = 0; index < view.numbers.Length; index++)
                {
                    var field = definition.fields[index].id;
                    view.numbers[index].onValueChanged.AddListener(value => PutNumber(id, field, value));
                }
            }
            for (var index = 0; index < reportFields.Length; index++)
            {
                var field = index;
                reportFields[index].onValueChanged.AddListener(value =>
                {
                    EnsureReport();
                    Game.State.report[field] = value;
                    reportDraftDirty = true;
                    CancelInvoke(nameof(SaveReportDraft));
                    Invoke(nameof(SaveReportDraft), .18f);
                    RenderReport();
                });
            }
        }

        void ToggleProgressPanel()
        {
            if (progressListBox == null) return;
            bool open = !progressListBox.activeSelf;
            progressListBox.SetActive(open);
            if (progressCaret != null) progressCaret.text = open ? "▲" : "▾";
            if (progressPanelRect != null)
                progressPanelRect.anchorMin = V(.845f, open ? .448f : .835f);
        }

        void Filter(string mode)
        {
            libraryMode = mode;
            UpdateFilterTabs();
            RenderLibrary();
        }

        void UpdateFilterTabs()
        {
            var tabs = new[] { (all, "all", .07f, .255f), (tasks, "task", .295f, .48f), (notes, "note", .52f, .705f), (conclusions, "conclusion", .745f, .93f) };
            foreach (var (btn, key, x0, x1) in tabs)
            {
                bool active = libraryMode == key;
                var txt = btn.GetComponentInChildren<Text>();
                if (txt != null) txt.color = active ? new Color32(232, 224, 198, 255) : new Color32(138, 144, 130, 255);
                if (active && filterUnderline != null)
                {
                    filterUnderline.anchorMin = V(x0, .876f);
                    filterUnderline.anchorMax = V(x1, .881f);
                }
            }
        }

        void PutBoolean(string id, int value)
        {
            notebook.Get(id).yesNo = value;
            SaveAnswers();
        }

        void PutNumber(string id, string field, string value)
        {
            var numbers = notebook.Get(id).numbers;
            var entry = numbers.Find(item => item.id == field);
            if (entry == null)
            {
                entry = new NotebookNumber { id = field };
                numbers.Add(entry);
            }
            entry.value = value;
            SaveAnswers();
        }

        void SaveAnswers()
        {
            Game.State.linksThisMonth = notebook.Edges().Count(edge => !notebook.baseline.Contains(edge));
            notebook.Save(Game);
            CheckNewTopics();
            Refresh();
        }

        void CheckNewTopics()
        {
            int pending = InterviewsPage.PendingTalkCount(Game);
            if (observedPendingTalks >= 0 && pending > observedPendingTalks)
                ShowToast("您有一条新消息");
            observedPendingTalks = pending;
        }

        void ShowToast(string message)
        {
            if (toastBox == null || toastText == null || !isActiveAndEnabled) return;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastCoroutine(message));
        }

        System.Collections.IEnumerator ToastCoroutine(string message)
        {
            toastText.text = message;
            toastBox.SetActive(true);
            yield return new WaitForSecondsRealtime(2.6f);
            toastBox.SetActive(false);
            toastRoutine = null;
        }

        void Refresh()
        {
            if (rules == null) return;
            UpdateFilterTabs();
            foreach (var node in nodes)
            {
                var id = node.id;
                var card = cards[id];
                var active = rules.Visible(id) && (card.IsTask || notebook.placed.Contains(id));
                if (active != node.gameObject.activeSelf) node.gameObject.SetActive(active);
                if (active && card.IsTask && node.stampImage != null)
                {
                    bool allCorrect = card.questions.Length > 0 && card.questions.All(q => rules.Correct(q.id));
                    node.stampImage.gameObject.SetActive(allCorrect);
                }
            }
            var sprIdle = RocUi.Sprite("UI/btn-bool-idle");
            var sprNo = RocUi.Sprite("UI/btn-bool-no");
            var sprYes = RocUi.Sprite("UI/btn-bool-yes");
            foreach (var view in questions)
            {
                var answer = notebook.Find(view.id);
                var linked = answer?.links.Where(rules.Visible).ToArray() ?? Array.Empty<string>();
                var correct = rules.Correct(view.id);
                if (view.bullet != null) view.bullet.SetActive(!correct);
                if (view.checkMark != null) view.checkMark.gameObject.SetActive(correct);
                if (view.chipBox != null)
                {
                    view.chipBox.SetActive(linked.Length > 0);
                    if (linked.Length > 0)
                        view.connections.text = string.Join(" / ", linked.Select(item => cards[item].title));
                }
                SetPortSprite(view.id, activeQuestion == view.id);
                if (view.no != null)
                {
                    bool sel = answer?.yesNo == 0;
                    if (sprNo != null && sprIdle != null) view.no.image.sprite = sel ? sprNo : sprIdle;
                    view.no.image.color = Color.white;
                    var t = view.no.GetComponentInChildren<Text>();
                    if (t != null) t.color = sel ? new Color32(255, 251, 234, 255) : new Color32(90, 97, 82, 255);
                }
                if (view.yes != null)
                {
                    bool sel = answer?.yesNo == 1;
                    if (sprYes != null && sprIdle != null) view.yes.image.sprite = sel ? sprYes : sprIdle;
                    view.yes.image.color = Color.white;
                    var t = view.yes.GetComponentInChildren<Text>();
                    if (t != null) t.color = sel ? new Color32(255, 251, 234, 255) : new Color32(90, 97, 82, 255);
                }
                for (var index = 0; index < view.numbers.Length; index++)
                    view.numbers[index].SetTextWithoutNotify(answer?.Number(questionData[view.id].fields[index].id) ?? "");
            }

            if (progressRows != null)
            {
                foreach (var row in progressRows)
                {
                    var card = cards[row.id];
                    bool unlocked = rules.Visible(row.id);
                    int total = card.questions.Length;
                    int done = unlocked ? card.questions.Count(q => rules.Correct(q.id)) : 0;
                    bool complete = unlocked && total > 0 && done == total;
                    row.title.text = unlocked ? card.title : "未解锁";
                    row.title.color = !unlocked ? new Color32(106, 110, 102, 255)
                        : complete ? new Color32(236, 224, 178, 255) : new Color32(216, 217, 206, 255);
                    row.count.gameObject.SetActive(unlocked);
                    if (unlocked)
                    {
                        row.count.text = $"{done} / {total}";
                        row.count.color = complete ? new Color32(204, 102, 82, 255) : new Color32(213, 214, 202, 255);
                    }
                    if (row.lockIcon != null) row.lockIcon.SetActive(!unlocked);
                    if (row.fill != null)
                        row.fill.anchorMax = V(unlocked && total > 0 ? done / (float)total : 0f, 1f);
                }
            }

            ShowProgress();
            RenderLibrary();
            DrawWires();
            if (reportDialog.activeSelf) RenderReport();
        }

        void ShowProgress()
        {
            if (linkNoticeBox != null) linkNoticeBox.SetActive(activeQuestion != null || activeCard != null);
        }

        void RenderLibrary()
        {
            if (rules == null) return;
            var query = search.text.Trim();
            var visible = catalog.cards.Where(card => rules.Visible(card.id) &&
                (libraryMode == "all" || card.type == libraryMode ||
                  (libraryMode == "note" && card.type != "conclusion" && card.type != "task")) &&
                (query.Length == 0 || card.title.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    card.subtitle.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
            var key = string.Join("|", visible.Select(card => card.id + ":" + cardsOnBoard[card.id].gameObject.activeSelf));
            libraryCount.text = visible.Length.ToString(CultureInfo.InvariantCulture);
            if (libraryKey == key) return;
            libraryKey = key;
            ClearChildren(library);
            foreach (var card in visible) BuildLibraryRow(card);
        }

        static void ClearChildren(Transform parent)
        {
            for (var index = parent.childCount - 1; index >= 0; index--)
            {
                var child = parent.GetChild(index);
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        void Play(AudioClip clip, float volume)
        {
            if (clip != null && effects != null && Game.EffectsVolume > 0f)
                effects.PlayOneShot(clip, volume * Game.EffectsVolume);
        }
    }
}

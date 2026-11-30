using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Roc
{
    public sealed partial class InvestigationPage
    {
        string activeQuestion, activeCard;
        Vector2? dragEnd;
        NotebookDragHandle activeDrag;
        Vector2 dragStart, initialPosition;
        float zoom = .80f;
        float touchDistance;
        bool pinching;

        public void HandleClick(NotebookDragHandle handle)
        {
            if (rules == null) return;
            switch (handle.kind)
            {
                case NotebookHandleKind.Question:
                    if (activeCard != null) Connect(handle.id, activeCard);
                    else SelectPort(handle.id, null);
                    break;
                case NotebookHandleKind.Card:
                case NotebookHandleKind.Evidence:
                    if (activeQuestion != null) Connect(activeQuestion, handle.id);
                    else if (handle.kind == NotebookHandleKind.Evidence) SelectPort(null, handle.id);
                    else Play(cardSound, .52f);
                    break;
                case NotebookHandleKind.Library:
                    if (activeQuestion != null) Connect(activeQuestion, handle.id);
                    else Place(handle.id, null);
                    break;
                case NotebookHandleKind.Surface:
                    EndLink();
                    break;
            }
        }

        public void BeginHandle(NotebookDragHandle handle, PointerEventData data)
        {
            if (rules == null || pinching) return;
            activeDrag = handle;
            switch (handle.kind)
            {
                case NotebookHandleKind.Surface:
                    dragStart = Local(viewport, data.position, data.pressEventCamera);
                    initialPosition = world.anchoredPosition;
                    break;
                case NotebookHandleKind.Card:
                    dragStart = Local(world, data.position, data.pressEventCamera);
                    initialPosition = cardsOnBoard[handle.id].Root.anchoredPosition;
                    cardsOnBoard[handle.id].transform.SetAsLastSibling();
                    break;
                case NotebookHandleKind.Question: SelectPort(handle.id, null); break;
                case NotebookHandleKind.Evidence: SelectPort(null, handle.id); break;
            }
        }

        public void MoveHandle(NotebookDragHandle handle, PointerEventData data)
        {
            if (activeDrag != handle || pinching) return;
            switch (handle.kind)
            {
                case NotebookHandleKind.Surface:
                    world.anchoredPosition = initialPosition + Local(viewport, data.position, data.pressEventCamera) - dragStart;
                    break;
                case NotebookHandleKind.Card:
                    cardsOnBoard[handle.id].Root.anchoredPosition = initialPosition + Local(world, data.position, data.pressEventCamera) - dragStart;
                    DrawWires();
                    break;
                case NotebookHandleKind.Question:
                case NotebookHandleKind.Evidence:
                    dragEnd = Local((RectTransform)wires.transform, data.position, data.pressEventCamera);
                    DrawWires();
                    break;
            }
        }

        public void EndHandle(NotebookDragHandle handle, PointerEventData data)
        {
            if (activeDrag != handle || pinching) return;
            activeDrag = null;
            switch (handle.kind)
            {
                case NotebookHandleKind.Card:
                    notebook.PutPosition(handle.id, cardsOnBoard[handle.id].Root.anchoredPosition);
                    notebook.Save(Game);
                    break;
                case NotebookHandleKind.Library:
                    if (RectTransformUtility.RectangleContainsScreenPoint(viewport, data.position, data.pressEventCamera))
                        Place(handle.id, Local(world, data.position, data.pressEventCamera));
                    break;
                case NotebookHandleKind.Question:
                case NotebookHandleKind.Evidence:
                    var hit = data.pointerCurrentRaycast.gameObject?.GetComponentInParent<NotebookDragHandle>();
                    if (hit != null && hit != handle)
                    {
                        if (handle.kind == NotebookHandleKind.Evidence && hit.kind == NotebookHandleKind.Question) Connect(hit.id, handle.id);
                        if (handle.kind == NotebookHandleKind.Question && (hit.kind == NotebookHandleKind.Evidence || hit.kind == NotebookHandleKind.Library || hit.kind == NotebookHandleKind.Card))
                            Connect(handle.id, hit.id);
                    }
                    dragEnd = null;
                    DrawWires();
                    break;
            }
        }

        void SelectPort(string question, string card)
        {
            if (activeQuestion != null) SetPortSprite(activeQuestion, false);
            activeQuestion = question;
            activeCard = card;
            if (question != null) SetPortSprite(question, true);
            if (linkNoticeBox != null) linkNoticeBox.SetActive(question != null || card != null);
            linkNotice.text = question != null ? "连线 · " + questionData[question].prompt : "已选择「" + cards[card].title + "」，点选待连接的问题";
            DrawWires();
        }

        void SetPortSprite(string qId, bool active)
        {
            if (!questionViews.TryGetValue(qId, out var view)) return;
            string pinSprite = active ? "UI/pin-red"
                : questionData[qId].type == "link" ? "UI/pin-blue" : "UI/pin-yellow";
            var spr = RocUi.Sprite(pinSprite);
            if (spr != null) view.portImage.sprite = spr;
            view.portImage.color = Color.white;
        }

        void Connect(string question, string card)
        {
            if (!questionViews.TryGetValue(question, out var target) || !target.gameObject.activeInHierarchy ||
                !rules.Visible(card) || cards[card].questions.Any(item => item.id == question))
            {
                EndLink();
                return;
            }

            var answer = notebook.Get(question);
            if (!answer.links.Contains(card)) answer.links.Add(card);
            if (!cardsOnBoard[card].gameObject.activeSelf) Place(card, null, false);
            Play(cardSound, .52f);
            EndLink();
            SaveAnswers();
        }

        void EndLink()
        {
            if (rules != null && activeQuestion != null)
                SetPortSprite(activeQuestion, false);
            activeQuestion = null;
            activeCard = null;
            dragEnd = null;
            if (rules == null) return;
            ShowProgress();
            DrawWires();
        }

        void Place(string id, Vector2? position, bool refresh = true)
        {
            if (!rules.Visible(id)) return;
            var node = cardsOnBoard[id];
            var visible = node.gameObject.activeSelf;
            if (!notebook.placed.Contains(id)) notebook.placed.Add(id);
            notebook.removed.Remove(id);
            if (position.HasValue || (!visible && !notebook.positions.Any(item => item.id == id)))
            {
                var offset = notebook.placed.Count % 5 * 34f;
                node.Root.anchoredPosition = position ?? -world.anchoredPosition / zoom + new Vector2(120f + offset, 70f - offset);
                notebook.PutPosition(id, node.Root.anchoredPosition);
            }
            if (!position.HasValue && visible && refresh)
                world.anchoredPosition = -node.Root.anchoredPosition * zoom + new Vector2(0f, 220f);
            node.transform.SetAsLastSibling();
            if (!refresh) return;
            Play(cardSound, .52f);
            notebook.Save(Game);
            Refresh();
        }

        void DrawWires()
        {
            if (wires == null || notebook == null) return;
            wires.ClearLines();
            var rect = (RectTransform)wires.transform;
            foreach (var answer in notebook.answers)
            {
                if (!questionViews.TryGetValue(answer.id, out var node) || !node.gameObject.activeInHierarchy) continue;
                foreach (var id in answer.links)
                {
                    if (!cardsOnBoard.TryGetValue(id, out var evidence) || !evidence.gameObject.activeInHierarchy) continue;
                    wires.AddLine(Point(rect, node.port), Point(rect, evidence.port), rules.Correct(answer.id) ? WireString : new Color32(158, 102, 86, 190));
                }
            }

            if (dragEnd.HasValue)
            {
                if (activeQuestion != null) wires.AddLine(Point(rect, questionViews[activeQuestion].port), dragEnd.Value, Gold);
                else if (activeCard != null) wires.AddLine(Point(rect, cardsOnBoard[activeCard].port), dragEnd.Value, Gold);
            }
            wires.SetVerticesDirty();
        }

        static Vector2 Point(RectTransform root, RectTransform point) => root.InverseTransformPoint(point.TransformPoint(point.rect.center));

        static Vector2 Local(RectTransform rect, Vector2 screen, Camera camera)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screen, camera, out var point);
            return point;
        }

        public void HandleWheel(PointerEventData data)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, data.position, data.pressEventCamera)) return;
            SetZoom(zoom * Mathf.Pow(1.13f, data.scrollDelta.y), Local(viewport, data.position, data.pressEventCamera));
        }

        void SetZoom(float target, Vector2? around = null)
        {
            var next = Mathf.Clamp(target, .3f, 1.85f);
            if (around.HasValue) world.anchoredPosition = around.Value - (around.Value - world.anchoredPosition) * (next / zoom);
            zoom = next;
            world.localScale = new Vector3(next, next, 1f);
            zoomScale.text = Mathf.RoundToInt(100 * next) + "%";
        }

        void Fit()
        {
            var active = nodes.Where(node => node.gameObject.activeSelf).ToArray();
            if (active.Length == 0) return;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var node in active)
            {
                var pos = node.Root.anchoredPosition;
                var size = node.Root.sizeDelta;
                min = Vector2.Min(min, pos + new Vector2(-size.x / 2f, -size.y));
                max = Vector2.Max(max, pos + new Vector2(size.x / 2f, 0f));
            }
            var bound = max - min;
            SetZoom(Mathf.Min(viewport.rect.width / (bound.x + 140f), viewport.rect.height / (bound.y + 120f)));
            world.anchoredPosition = -(min + max) * (.5f * zoom);
        }

        void Organize()
        {
            var active = nodes.Where(node => node.gameObject.activeSelf).ToArray();
            if (active.Length == 0) return;
            var maxHeight = active.Max(item => item.Root.sizeDelta.y);
            for (var index = 0; index < active.Length; index++)
            {
                var node = active[index];
                var position = new Vector2(-480f + index % 4 * 320f, 450f - index / 4 * (maxHeight + 62f));
                node.Root.anchoredPosition = position;
                notebook.PutPosition(node.id, position);
            }
            notebook.Save(Game);
            DrawWires();
            Fit();
        }

        void ResetCamera()
        {
            EndLink();
            SetZoom(.80f);
            world.anchoredPosition = new Vector2(-75f, 0f);
            DrawWires();
        }

        void Update()
        {
            if (notebook == null) return;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (recordDialog.activeSelf) recordDialog.SetActive(false);
                else if (reportDialog.activeSelf) { SaveReportDraft(); reportDialog.SetActive(false); Game.ReportMusic(false); }
                else EndLink();
            }
            if (!recordDialog.activeSelf && !reportDialog.activeSelf && Input.touchCount == 2)
            {
                var a = Input.GetTouch(0);
                var b = Input.GetTouch(1);
                if (RectTransformUtility.RectangleContainsScreenPoint(viewport, a.position) &&
                    RectTransformUtility.RectangleContainsScreenPoint(viewport, b.position))
                {
                    var distance = Vector2.Distance(a.position, b.position);
                    if (!pinching && activeDrag != null)
                    {
                        if (activeDrag.kind == NotebookHandleKind.Card)
                            cardsOnBoard[activeDrag.id].Root.anchoredPosition = initialPosition;
                        activeDrag = null;
                        EndLink();
                    }
                    if (touchDistance > 0f && distance > 0f)
                        SetZoom(zoom * (distance / touchDistance), Local(viewport, (a.position + b.position) * .5f, null));
                    touchDistance = distance;
                    pinching = true;
                    return;
                }
            }
            if (Input.touchCount == 0) pinching = false;
            touchDistance = 0f;
        }
    }
}


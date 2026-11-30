using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Roc
{
    public enum NotebookHandleKind { Surface, Card, Library, Question, Evidence }

    public sealed class NotebookDragHandle : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public InvestigationPage page;
        public NotebookHandleKind kind;
        public string id;
        bool scrolling;
        ScrollRect list;

        public void OnPointerClick(PointerEventData data) => page.HandleClick(this);

        public void OnBeginDrag(PointerEventData data)
        {
            list = kind == NotebookHandleKind.Library ? GetComponentInParent<ScrollRect>() : null;
            scrolling = list != null && Mathf.Abs(data.delta.y) > Mathf.Abs(data.delta.x) * 1.2f;
            if (scrolling) list.OnBeginDrag(data);
            else page.BeginHandle(this, data);
        }

        public void OnDrag(PointerEventData data)
        {
            if (scrolling) list.OnDrag(data);
            else page.MoveHandle(this, data);
        }

        public void OnEndDrag(PointerEventData data)
        {
            if (scrolling) list.OnEndDrag(data);
            else page.EndHandle(this, data);
            scrolling = false;
        }

        public void OnScroll(PointerEventData data)
        {
            if (kind == NotebookHandleKind.Library && GetComponentInParent<ScrollRect>() is ScrollRect scroll) scroll.OnScroll(data);
            else page.HandleWheel(data);
        }
    }
}


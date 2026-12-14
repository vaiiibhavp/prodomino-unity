using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// A ScrollRect for a row that scrolls sideways inside a page that scrolls vertically (e.g. the
    /// dashboard stat cards on mobile). Drags that are mostly along the other axis are handed to
    /// the parent ScrollRect, so the page still scrolls when the finger starts on the row.
    /// </summary>
    public class NestedScrollRect : ScrollRect
    {
        private bool routeToParent;

        public override void OnInitializePotentialDrag(PointerEventData eventData)
        {
            ExecuteEvents.ExecuteHierarchy(Parent, eventData, ExecuteEvents.initializePotentialDrag);
            base.OnInitializePotentialDrag(eventData);
        }

        public override void OnBeginDrag(PointerEventData eventData)
        {
            var d = eventData.delta;
            routeToParent = horizontal && !vertical ? Mathf.Abs(d.y) > Mathf.Abs(d.x)
                : vertical && !horizontal && Mathf.Abs(d.x) > Mathf.Abs(d.y);

            if (routeToParent) ExecuteEvents.ExecuteHierarchy(Parent, eventData, ExecuteEvents.beginDragHandler);
            else base.OnBeginDrag(eventData);
        }

        public override void OnDrag(PointerEventData eventData)
        {
            if (routeToParent) ExecuteEvents.ExecuteHierarchy(Parent, eventData, ExecuteEvents.dragHandler);
            else base.OnDrag(eventData);
        }

        public override void OnEndDrag(PointerEventData eventData)
        {
            if (routeToParent) ExecuteEvents.ExecuteHierarchy(Parent, eventData, ExecuteEvents.endDragHandler);
            else base.OnEndDrag(eventData);
            routeToParent = false;
        }

        public override void OnScroll(PointerEventData data)
        {
            // Mouse wheel scrolls the page, not the row.
            ExecuteEvents.ExecuteHierarchy(Parent, data, ExecuteEvents.scrollHandler);
        }

        private GameObject Parent => transform.parent ? transform.parent.gameObject : gameObject;
    }
}

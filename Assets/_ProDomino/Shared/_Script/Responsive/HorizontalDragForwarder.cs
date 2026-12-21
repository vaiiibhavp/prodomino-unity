using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Sits next to a vertical ScrollRect that lives inside a horizontal ScrollRect (e.g. the club
    /// member list inside the sideways-scrolling member table on mobile). A drag that starts mostly
    /// sideways is handed to the parent ScrollRect and the vertical list stays still; a vertical
    /// drag is left to the list. Enabled only in portrait by ResponsiveElement.
    /// </summary>
    [RequireComponent(typeof(ScrollRect))]
    public class HorizontalDragForwarder : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        private ScrollRect list;
        private ScrollRect parentScroll;
        private bool routing;
        private bool listWasVertical;

        private void Awake() => list = GetComponent<ScrollRect>();

        private ScrollRect ParentScroll
        {
            get
            {
                if (!parentScroll && transform.parent) parentScroll = transform.parent.GetComponentInParent<ScrollRect>();
                return parentScroll && parentScroll.isActiveAndEnabled ? parentScroll : null;
            }
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            var p = ParentScroll;
            if (p) p.OnInitializePotentialDrag(eventData);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            var p = ParentScroll;
            var d = eventData.delta;
            routing = p && Mathf.Abs(d.x) > Mathf.Abs(d.y);
            if (!routing) return;
            listWasVertical = list.vertical;
            list.vertical = false;
            p.OnBeginDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (routing && parentScroll) parentScroll.OnDrag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!routing) return;
            if (parentScroll) parentScroll.OnEndDrag(eventData);
            list.vertical = listWasVertical;
            routing = false;
        }

        private void OnDisable()
        {
            if (!routing) return;
            list.vertical = listWasVertical;
            routing = false;
        }
    }
}

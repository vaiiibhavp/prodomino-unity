using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Stacks the children vertically: the mobile counterpart of a row that is horizontal on desktop.
    /// A GameObject can hold only one LayoutGroup, so this is a plain layout controller: keep it
    /// disabled and list it in the ResponsiveElement's portrait-only behaviours, with the row's
    /// HorizontalLayoutGroup in the desktop-only behaviours.
    /// Children with a flexible width fill the row; the others keep their preferred width, centred.
    /// Reports its stacked height as the preferred height, so a parent layout group sizes the row.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class PortraitVerticalStack : UIBehaviour, ILayoutGroup, ILayoutElement
    {
        [SerializeField] private float spacing = 24f;

        private float stackHeight;
        private RectTransform Rect => (RectTransform)transform;

        protected override void OnEnable() { base.OnEnable(); SetDirty(); }
        protected override void OnDisable() { SetDirty(); base.OnDisable(); }
        protected override void OnRectTransformDimensionsChange() { if (isActiveAndEnabled) SetDirty(); }
        protected virtual void OnTransformChildrenChanged() { if (isActiveAndEnabled) SetDirty(); }

        private void SetDirty()
        {
            if (!IsActive() && !gameObject.activeInHierarchy) return;
            LayoutRebuilder.MarkLayoutForRebuild(Rect);
        }

        private float ChildWidth(RectTransform child)
        {
            var width = Rect.rect.width;
            return LayoutUtility.GetFlexibleWidth(child) > 0f ? width : Mathf.Min(width, LayoutUtility.GetPreferredWidth(child));
        }

        private static bool Skip(Transform t) =>
            !t.gameObject.activeInHierarchy || (t.TryGetComponent<ILayoutIgnorer>(out var ignorer) && ignorer.ignoreLayout);

        public void CalculateLayoutInputHorizontal() { }

        public void CalculateLayoutInputVertical()
        {
            stackHeight = 0f;
            var count = 0;
            foreach (RectTransform child in transform)
            {
                if (Skip(child)) continue;
                stackHeight += LayoutUtility.GetPreferredHeight(child);
                count++;
            }
            if (count > 1) stackHeight += spacing * (count - 1);
        }

        public void SetLayoutHorizontal()
        {
            foreach (RectTransform child in transform)
            {
                if (Skip(child)) continue;
                child.anchorMin = child.anchorMax = new Vector2(0.5f, 1f);
                child.pivot = new Vector2(0.5f, 1f);
                child.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, ChildWidth(child));
            }
        }

        public void SetLayoutVertical()
        {
            var y = 0f;
            foreach (RectTransform child in transform)
            {
                if (Skip(child)) continue;
                var h = LayoutUtility.GetPreferredHeight(child);
                child.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
                child.anchoredPosition = new Vector2(0f, -y);
                y += h + spacing;
            }
        }

        // ILayoutElement: only the stacked height; everything else is left to other layout elements.
        public float minWidth => -1f;
        public float preferredWidth => -1f;
        public float flexibleWidth => -1f;
        public float minHeight => stackHeight;
        public float preferredHeight => stackHeight;
        public float flexibleHeight => -1f;
        public int layoutPriority => 2;
    }
}

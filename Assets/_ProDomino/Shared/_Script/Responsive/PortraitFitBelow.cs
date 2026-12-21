using UnityEngine;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Portrait only: for a bottom-anchored panel (pivot.y = 0) whose portrait height is
    /// <see cref="designHeight"/>. When the screen is too short for that height, the panel is lowered
    /// and its <see cref="content"/> scaled down uniformly, so its top stays <see cref="gap"/> below
    /// <see cref="above"/> instead of covering it. On taller screens it keeps the full design size.
    /// In landscape the content scale is restored and the authored desktop layout is left alone.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class PortraitFitBelow : MonoBehaviour
    {
        [SerializeField] private RectTransform above;
        [SerializeField] private RectTransform content;
        [SerializeField] private float designHeight = 516f;
        [SerializeField] private float gap = 24f;
        [SerializeField, Range(0.1f, 1f)] private float minScale = 0.5f;

        private RectTransform rect;
        private bool fitted;
        private readonly Vector3[] corners = new Vector3[4];

        public void Setup(RectTransform aboveRect, RectTransform contentRect, float height, float spacing)
        {
            above = aboveRect; content = contentRect; designHeight = height; gap = spacing;
        }

        private void OnEnable() => rect = (RectTransform)transform;

        private void LateUpdate()
        {
            if (!ResponsiveLayout.IsPortrait)
            {
                if (fitted) Restore();
                return;
            }
            if (!above || !content || !rect.parent || !above.gameObject.activeInHierarchy) return;

            var parent = (RectTransform)rect.parent;
            above.GetWorldCorners(corners);
            var aboveBottom = parent.InverseTransformPoint(corners[0]).y;
            var panelBottom = parent.rect.yMin + rect.anchoredPosition.y;
            var available = aboveBottom - gap - panelBottom;
            var height = Mathf.Clamp(available, designHeight * minScale, designHeight);
            var k = height / designHeight;

            if (Mathf.Abs(rect.sizeDelta.y - height) > 0.5f)
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            if (Mathf.Abs(content.localScale.x - k) > 0.001f)
                content.localScale = new Vector3(k, k, 1f);
            fitted = true;
        }

        private void Restore()
        {
            fitted = false;
            if (content) content.localScale = Vector3.one;
        }

        private void OnDisable()
        {
            if (fitted) Restore();
        }
    }
}

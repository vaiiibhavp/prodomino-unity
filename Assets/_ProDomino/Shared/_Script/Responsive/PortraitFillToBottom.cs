using UnityEngine;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Portrait only: stretches this element's height down to the bottom of the canvas (above the
    /// bottom safe inset, minus <see cref="bottomMargin"/>). For panels that hang from a small anchor
    /// (e.g. the notification drawer under the bell) and so cannot use stretch anchors.
    /// Does nothing in landscape, so the desktop layout keeps its authored size.
    /// Needs a top pivot (pivot.y = 1).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class PortraitFillToBottom : MonoBehaviour
    {
        [SerializeField] private float bottomMargin = 32f;

        private RectTransform rect;
        private RectTransform canvasRect;
        private readonly Vector3[] corners = new Vector3[4];

        private void OnEnable()
        {
            rect = (RectTransform)transform;
            var canvas = GetComponentInParent<Canvas>();
            canvasRect = canvas ? (RectTransform)canvas.rootCanvas.transform : null;
        }

        private void LateUpdate()
        {
            if (!ResponsiveLayout.IsPortrait || !canvasRect) return;
            rect.GetWorldCorners(corners);
            var top = canvasRect.InverseTransformPoint(corners[1]).y;
            var bottom = canvasRect.rect.yMin + ResponsiveLayout.SafeInsets.y + bottomMargin;
            var height = Mathf.Max(0f, top - bottom);
            if (Mathf.Abs(rect.sizeDelta.y - height) > 0.5f)
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }
    }
}

using System;
using UnityEngine;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Portrait only: for a pop-up that lives inside a sub-panel of the canvas (e.g. the Games
    /// mode-select pop-up inside the content area). Stretches this element (the pop-up root with its
    /// dim) over the whole canvas, so the dim covers the header like the Figma mobile pop-ups, and
    /// fits <see cref="panel"/> (portrait size <see cref="designSize"/>) inside the safe area minus
    /// <see cref="margin"/>: centred there and scaled down uniformly on screens that are too short.
    /// List it in the ResponsiveElement's portrait-only behaviours: it is disabled in landscape, where
    /// the ResponsiveElements restore the authored rects and this restores the panel's scale.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public class PortraitModalCover : MonoBehaviour
    {
        [SerializeField] private RectTransform panel;
        [SerializeField] private Vector2 designSize = new(740f, 1516f);
        [SerializeField] private float margin = 24f;

        private Vector3 panelDesktopScale = Vector3.one;
        private bool fitted;
        private readonly Vector3[] corners = new Vector3[4];

        public void Setup(RectTransform modalPanel, Vector2 size, float edge)
        {
            panel = modalPanel; designSize = size; margin = edge;
        }

        private void OnEnable()
        {
            ResponsiveLayout.Changed += Fit;
            Canvas.willRenderCanvases += Fit;
            Fit();
        }

        private void OnDisable()
        {
            ResponsiveLayout.Changed -= Fit;
            Canvas.willRenderCanvases -= Fit;
            if (fitted && panel) panel.localScale = panelDesktopScale;
            fitted = false;
        }

        private void LateUpdate()
        {
            if (Application.isPlaying) Fit();
        }

        // The canvas (and so every parent rect) is resized after orientation changes and screen
        // resizes; refit then too, not only once per frame.
        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled && !fitting) Fit();
        }

        [NonSerialized] private bool fitting;

        private void Fit()
        {
            if (fitting) return;
            fitting = true;
            try { FitNow(); }
            finally { fitting = false; }
        }

        private void FitNow()
        {
            if (!ResponsiveLayout.IsInitialized || !ResponsiveLayout.IsPortrait) return;
            var rect = (RectTransform)transform;
            if (rect.parent is not RectTransform parent) return;
            var canvas = GetComponentInParent<Canvas>(true);
            if (!canvas) return;
            var root = (RectTransform)canvas.rootCanvas.transform;

            // Canvas corners in the parent's space become stretch offsets.
            root.GetWorldCorners(corners);
            Vector2 min = parent.InverseTransformPoint(corners[0]);
            Vector2 max = parent.InverseTransformPoint(corners[2]);
            var pr = parent.rect;
            var offsetMin = min - pr.min;
            var offsetMax = max - pr.max;
            if (rect.anchorMin != Vector2.zero || rect.anchorMax != Vector2.one) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; }
            if ((rect.offsetMin - offsetMin).sqrMagnitude > 0.25f) rect.offsetMin = offsetMin;
            if ((rect.offsetMax - offsetMax).sqrMagnitude > 0.25f) rect.offsetMax = offsetMax;

            if (!panel) return;
            if (!fitted) panelDesktopScale = panel.localScale;
            fitted = true;

            // Safe area: x = left, y = bottom, z = right, w = top (canvas units).
            var insets = ResponsiveLayout.SafeInsets;
            var size = root.rect.size;
            var area = new Vector2(size.x - insets.x - insets.z, size.y - insets.y - insets.w) - 2f * margin * Vector2.one;
            var k = Mathf.Min(1f, area.x / designSize.x, area.y / designSize.y);
            if (k <= 0f) return;
            if (Mathf.Abs(panel.localScale.x - k) > 0.001f) panel.localScale = new Vector3(k, k, 1f);
            var centre = new Vector2((insets.x - insets.z) * 0.5f, (insets.y - insets.w) * 0.5f);
            if ((panel.anchoredPosition - centre).sqrMagnitude > 0.25f) panel.anchoredPosition = centre;
        }
    }
}

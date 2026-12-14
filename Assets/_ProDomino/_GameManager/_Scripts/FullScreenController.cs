using Cysharp.Threading.Tasks;
using ProDomino.Shared;
using ProDomino.Shared.Responsive;
using UnityEngine;

namespace ProDomino.GameSystem
{
    public class FullScreenController : MonoBehaviour
    {
        [SerializeField] private CanvasGroup backgroundCanvasGroup;
        [SerializeField] private RectTransform innerScreenRectTransform;
        [SerializeField] private Transform layoutReference;

        // Stored original layout values
        private Vector2 originalAnchorMin;
        private Vector2 originalAnchorMax;
        private Vector2 originalPosition;
        private Vector2 originalSize;
        private bool saved = false;

        public RectTransform InnerScreen => innerScreenRectTransform;

        /// <summary>
        /// Size the inner screen has outside fullscreen, valid in either mode.
        /// </summary>
        public Vector2 NormalInnerSize => saved && innerScreenRectTransform && innerScreenRectTransform.parent is RectTransform parent
            ? Vector2.Scale(parent.rect.size, originalAnchorMax - originalAnchorMin) + originalSize
            : innerScreenRectTransform ? innerScreenRectTransform.rect.size : Vector2.zero;

        private RectTransformPanZoomController rectTransformPanZoomController;
        private RectTransformPanZoomController RectTransformPanZoomController => rectTransformPanZoomController = rectTransformPanZoomController != null 
            ? rectTransformPanZoomController 
            : FindFirstObjectByType<RectTransformPanZoomController>();

        public bool IsBlocked => RectTransformPanZoomController ? RectTransformPanZoomController.IsBlocked : false;

        private void Awake()
        {
            // Save original values (only once)
            if (!saved)
            {
                originalAnchorMin = innerScreenRectTransform.anchorMin;
                originalAnchorMax = innerScreenRectTransform.anchorMax;
                originalPosition = innerScreenRectTransform.anchoredPosition;
                originalSize = innerScreenRectTransform.sizeDelta;
                saved = true;
            }

            ResponsiveLayout.Changing += OnLayoutChanging;
            ResponsiveLayout.Changed += OnLayoutChanged;
        }

        private void OnDestroy()
        {
            ResponsiveLayout.Changing -= OnLayoutChanging;
            ResponsiveLayout.Changed -= OnLayoutChanged;
        }

        // The mobile (portrait) layout gives the inner screen a different rect. Fullscreen is undone
        // before the switch, the normal rect is saved again afterwards and fullscreen re-applied.
        private bool isFullscreen;
        private bool refullscreenAfterLayoutChange;

        private void OnLayoutChanging()
        {
            refullscreenAfterLayoutChange = isFullscreen;
            if (isFullscreen && saved && innerScreenRectTransform) RestoreRect();
        }

        private void OnLayoutChanged()
        {
            if (!innerScreenRectTransform) return;
            originalAnchorMin = innerScreenRectTransform.anchorMin;
            originalAnchorMax = innerScreenRectTransform.anchorMax;
            originalPosition = innerScreenRectTransform.anchoredPosition;
            originalSize = innerScreenRectTransform.sizeDelta;
            saved = true;
            if (refullscreenAfterLayoutChange) StretchRect();
            refullscreenAfterLayoutChange = false;
        }

        private void StretchRect()
        {
            innerScreenRectTransform.anchorMin = Vector2.zero;
            innerScreenRectTransform.anchorMax = Vector2.one;
            innerScreenRectTransform.anchoredPosition = Vector2.zero;
            innerScreenRectTransform.sizeDelta = Vector2.zero;
        }

        private void RestoreRect()
        {
            innerScreenRectTransform.anchorMin = originalAnchorMin;
            innerScreenRectTransform.anchorMax = originalAnchorMax;
            innerScreenRectTransform.anchoredPosition = originalPosition;
            innerScreenRectTransform.sizeDelta = originalSize;
        }

        /// <summary>
        /// Toggle the value according the current background status
        /// </summary>
        public void SetFullscreen()
        {
            SetFullscreen(backgroundCanvasGroup.alpha is 1);
        }

        /// <summary>
        /// Toggles fullscreen mode.
        /// </summary>
        /// <param name="fullscreen">True = fill parent, False = restore original layout.</param>
        public async void SetFullscreen(bool fullscreen)
        {
            if (RectTransformPanZoomController is null)
            { 
                Debug.LogWarning("Zoom controller not found, couldn't check blocked state.");
                return;
            }

            if (!innerScreenRectTransform || !backgroundCanvasGroup || IsBlocked)
                return;

            isFullscreen = fullscreen;

            if (fullscreen)
            {
                // Stretch to fill parent
                innerScreenRectTransform.anchorMin = Vector2.zero;
                innerScreenRectTransform.anchorMax = Vector2.one;
                innerScreenRectTransform.anchoredPosition = Vector2.zero;
                innerScreenRectTransform.sizeDelta = Vector2.zero;
            } 
            else if (saved)
            {
                // Restore
                innerScreenRectTransform.anchorMin = originalAnchorMin;
                innerScreenRectTransform.anchorMax = originalAnchorMax;
                innerScreenRectTransform.anchoredPosition = originalPosition;
                innerScreenRectTransform.sizeDelta = originalSize;
            }

            backgroundCanvasGroup.SetActive(!fullscreen);

            // Make sure layout groups are refreshed
            (layoutReference != null 
                ? layoutReference 
                : innerScreenRectTransform != null 
                    ? innerScreenRectTransform 
                    : transform)
            ?.RefreshLayoutGroupsImmediateAndRecursive();

            await UniTask.WaitForSeconds(0.1f);

            (layoutReference != null
                ? layoutReference
                : innerScreenRectTransform != null
                    ? innerScreenRectTransform
                    : transform)
            ?.RefreshLayoutGroupsImmediateAndRecursive();
        }
    }
}

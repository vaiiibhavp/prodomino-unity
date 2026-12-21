using UnityEngine;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Portrait only: scales this element uniformly so its <see cref="designSize"/> (its portrait size,
    /// in canvas units) fits inside its parent minus <see cref="margin"/> on every side, never above 1.
    /// For fixed-size portrait popups whose content is taller than short phones allow.
    /// In landscape the authored desktop scale is restored.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class PortraitScaleToFit : MonoBehaviour
    {
        [SerializeField] private Vector2 designSize = new(740f, 1500f);
        [SerializeField] private float margin;

        private Vector3 desktopScale = Vector3.one;
        private bool fitted;

        public void Setup(Vector2 size, float edge) { designSize = size; margin = edge; }

        private void LateUpdate()
        {
            if (!ResponsiveLayout.IsPortrait)
            {
                if (fitted) Restore();
                return;
            }
            if (transform.parent is not RectTransform parent) return;

            if (!fitted) desktopScale = transform.localScale;
            var area = parent.rect.size - new Vector2(margin, margin) * 2f;
            var k = Mathf.Min(1f, area.x / designSize.x, area.y / designSize.y);
            if (k <= 0f) return;
            if (Mathf.Abs(transform.localScale.x - k) > 0.001f)
                transform.localScale = new Vector3(k, k, 1f);
            fitted = true;
        }

        private void Restore()
        {
            fitted = false;
            transform.localScale = desktopScale;
        }

        private void OnDisable()
        {
            if (fitted) Restore();
        }
    }
}

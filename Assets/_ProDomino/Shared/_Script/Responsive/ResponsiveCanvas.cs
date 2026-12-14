using UnityEngine;
using UnityEngine.UI;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Picks the layout profile from the screen shape and switches the CanvasScaler with it.
    /// Landscape keeps the authored desktop reference (1920x1080). Portrait uses twice the Figma
    /// mobile frame (402x874 pt) matched on width, so one Figma point is two canvas units and the
    /// desktop-authored sizes (fonts, icons, buttons) stay close to their mobile design sizes.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [RequireComponent(typeof(CanvasScaler))]
    public class ResponsiveCanvas : MonoBehaviour
    {
        [SerializeField] private Vector2 portraitReferenceResolution = new(804f, 1748f);
        [SerializeField, Range(0f, 1f)] private float portraitMatchWidthOrHeight;

        [Tooltip("Screens narrower than this width/height ratio use the portrait layout.")]
        [SerializeField] private float portraitAspectThreshold = 1f;

        private CanvasScaler scaler;
        private Vector2 desktopReferenceResolution;
        private float desktopMatchWidthOrHeight;
        private bool captured;
        private Vector2Int lastSize;
        private Rect lastSafeArea;

        private void Awake()
        {
            Capture();
            Evaluate(true);
        }

        private void Update() => Evaluate(false);

        private void Capture()
        {
            if (captured) return;
            scaler = GetComponent<CanvasScaler>();
            desktopReferenceResolution = scaler.referenceResolution;
            desktopMatchWidthOrHeight = scaler.matchWidthOrHeight;
            captured = true;
        }

        private void Evaluate(bool force)
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            var safe = Screen.safeArea;
            if (!force && size == lastSize && safe == lastSafeArea) return;
            Apply(size, safe);
        }

        /// <summary>Applies the profile for a screen of <paramref name="size"/> pixels.</summary>
        public void Apply(Vector2Int size, Rect safeArea, bool force = false)
        {
            Capture();
            lastSize = size;
            lastSafeArea = safeArea;
            if (size.x <= 0 || size.y <= 0) return;

            var portrait = size.x < size.y * portraitAspectThreshold;
            var reference = portrait ? portraitReferenceResolution : desktopReferenceResolution;
            var match = portrait ? portraitMatchWidthOrHeight : desktopMatchWidthOrHeight;
            scaler.referenceResolution = reference;
            scaler.matchWidthOrHeight = match;

            // Same formula as CanvasScaler (Scale With Screen Size, Match Width Or Height).
            var logW = Mathf.Log(size.x / reference.x, 2f);
            var logH = Mathf.Log(size.y / reference.y, 2f);
            var scale = Mathf.Pow(2f, Mathf.Lerp(logW, logH, match));
            var insets = scale > 0f
                ? new Vector4(safeArea.xMin, safeArea.yMin, size.x - safeArea.xMax, size.y - safeArea.yMax) / scale
                : Vector4.zero;
            // Ignore a safe area that is larger than the screen (some editors report garbage).
            insets = Vector4.Max(insets, Vector4.zero);

            if (!force && ResponsiveLayout.IsInitialized && ResponsiveLayout.IsPortrait == portrait && ResponsiveLayout.SafeInsets == insets)
                return;

            ResponsiveLayout.Set(portrait, insets, GetComponentsInChildren<ResponsiveElement>(true));
        }
    }
}

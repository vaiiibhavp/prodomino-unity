using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Portrait (mobile) overrides for one UI element. Only the parts listed in <see cref="parts"/>
    /// are changed. The desktop values are not stored in the asset: they are read from the element
    /// right before it switches to portrait and written back when it returns to landscape, so the
    /// desktop layout (and anything game code changed on it) is left exactly as it was.
    /// </summary>
    [DisallowMultipleComponent]
    public class ResponsiveElement : MonoBehaviour
    {
        [Flags]
        public enum Parts
        {
            None = 0,
            Rect = 1,
            FontSize = 2,
            LayoutGroup = 4,
            Grid = 8,
            LayoutElement = 16,
            Scale = 32,
        }

        public enum Visibility
        {
            Always,
            DesktopOnly,
            PortraitOnly,
        }

        [Flags]
        public enum SafeEdges
        {
            None = 0,
            Top = 1,
            Bottom = 2,
        }

        [Serializable]
        public struct Snapshot
        {
            public Vector2 anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta;
            public float fontSize, fontSizeMin, fontSizeMax;
            public float spacing;
            public RectOffset padding;
            public Vector2 cellSize, gridSpacing;
            public int constraintCount;
            public Vector2 minSize, preferredSize, flexibleSize;
            public bool ignoreLayout;
            public Vector3 localScale;
        }

        [SerializeField] private Parts parts;
        [SerializeField] private Snapshot portrait;

        [Tooltip("Shift the rect inside the safe area in portrait (notch / home indicator).")]
        [SerializeField] private SafeEdges safeEdges;

        [SerializeField] private Visibility visibility;

        [Tooltip("Hide with a CanvasGroup instead of SetActive, for objects whose active state game code controls.")]
        [SerializeField] private bool hideWithCanvasGroup;

        [Tooltip("Behaviours enabled only in portrait (e.g. a horizontal ScrollRect).")]
        [SerializeField] private Behaviour[] portraitOnlyBehaviours = Array.Empty<Behaviour>();

        [Tooltip("Behaviours disabled in portrait (e.g. the desktop logo image).")]
        [SerializeField] private Behaviour[] desktopOnlyBehaviours = Array.Empty<Behaviour>();

        // Runtime state. Serialized (hidden) so that an element cloned with Instantiate while the
        // portrait layout is active keeps the original desktop values instead of capturing portrait ones.
        [SerializeField, HideInInspector] private Snapshot desktop;
        [SerializeField, HideInInspector] private float desktopGroupAlpha = 1f;
        [SerializeField, HideInInspector] private bool desktopGroupInteractable = true, desktopGroupBlocksRaycasts = true;
        [SerializeField, HideInInspector] private int appliedState = -1; // -1 never, 0 desktop, 1 portrait
        [SerializeField, HideInInspector] private Vector4 appliedInsets;

        public Parts OverriddenParts { get => parts; set => parts = value; }
        public Snapshot Portrait { get => portrait; set => portrait = value; }
        public SafeEdges SafeAreaEdges { get => safeEdges; set => safeEdges = value; }
        public Visibility Show { get => visibility; set => visibility = value; }
        public bool HideWithCanvasGroup { get => hideWithCanvasGroup; set => hideWithCanvasGroup = value; }
        public Behaviour[] PortraitOnlyBehaviours { get => portraitOnlyBehaviours; set => portraitOnlyBehaviours = value ?? Array.Empty<Behaviour>(); }
        public Behaviour[] DesktopOnlyBehaviours { get => desktopOnlyBehaviours; set => desktopOnlyBehaviours = value ?? Array.Empty<Behaviour>(); }

        private void Awake() => ResponsiveLayout.Register(this);

        private void OnEnable()
        {
            ResponsiveLayout.Register(this);
            ApplyCurrent();
        }

        private void OnDestroy() => ResponsiveLayout.Unregister(this);

        // Hidden through the CanvasGroup for this orientation: other scripts may still show or hide the
        // element (e.g. a button that appears on sign-in). Their change is kept as the value to restore
        // in the other orientation, and the element stays hidden in this one.
        [NonSerialized] private CanvasGroup hiddenGroup;

        private void LateUpdate()
        {
            if (!hiddenGroup) return;
            if (hiddenGroup.alpha <= 0f && !hiddenGroup.interactable && !hiddenGroup.blocksRaycasts) return;
            desktopGroupAlpha = hiddenGroup.alpha;
            desktopGroupInteractable = hiddenGroup.interactable;
            desktopGroupBlocksRaycasts = hiddenGroup.blocksRaycasts;
            hiddenGroup.alpha = 0f;
            hiddenGroup.interactable = false;
            hiddenGroup.blocksRaycasts = false;
        }

        /// <summary>Switches to the profile <see cref="ResponsiveLayout"/> currently reports.</summary>
        public void ApplyCurrent()
        {
            if (!ResponsiveLayout.IsInitialized) return;
            Apply(ResponsiveLayout.IsPortrait, ResponsiveLayout.SafeInsets);
        }

        public void Apply(bool isPortrait, Vector4 insets)
        {
            var state = isPortrait ? 1 : 0;
            if (state == appliedState && (!isPortrait || insets == appliedInsets)) return;

            if (isPortrait)
            {
                if (appliedState != 1) desktop = Capture();
                Write(portrait, insets);
            }
            else if (appliedState == 1)
            {
                Write(desktop, Vector4.zero, true);
            }

            foreach (var b in portraitOnlyBehaviours)
                if (b) b.enabled = isPortrait;
            foreach (var b in desktopOnlyBehaviours)
                if (b) b.enabled = !isPortrait;

            ApplyVisibility(isPortrait);
            appliedState = state;
            appliedInsets = insets;
        }

        private void ApplyVisibility(bool isPortrait)
        {
            if (visibility == Visibility.Always) return;
            var visible = visibility == Visibility.PortraitOnly ? isPortrait : !isPortrait;

            if (!hideWithCanvasGroup)
            {
                if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
                return;
            }

            var group = GetComponent<CanvasGroup>();
            if (!group) group = gameObject.AddComponent<CanvasGroup>();
            if (!visible)
            {
                if (appliedState != (isPortrait ? 1 : 0) && group.alpha > 0f)
                {
                    desktopGroupAlpha = group.alpha;
                    desktopGroupInteractable = group.interactable;
                    desktopGroupBlocksRaycasts = group.blocksRaycasts;
                }
                group.alpha = 0f;
                group.interactable = false;
                group.blocksRaycasts = false;
                hiddenGroup = group;
            }
            else
            {
                hiddenGroup = null;
                group.alpha = desktopGroupAlpha;
                group.interactable = desktopGroupInteractable;
                group.blocksRaycasts = desktopGroupBlocksRaycasts;
            }
        }

        private Snapshot Capture()
        {
            var s = new Snapshot { localScale = transform.localScale };
            if (transform is RectTransform rt)
            {
                s.anchorMin = rt.anchorMin; s.anchorMax = rt.anchorMax; s.pivot = rt.pivot;
                s.anchoredPosition = rt.anchoredPosition; s.sizeDelta = rt.sizeDelta;
            }
            if (TryGetComponent<TMP_Text>(out var text))
            {
                s.fontSize = text.fontSize; s.fontSizeMin = text.fontSizeMin; s.fontSizeMax = text.fontSizeMax;
            }
            if (TryGetComponent<HorizontalOrVerticalLayoutGroup>(out var group))
            {
                s.spacing = group.spacing;
                s.padding = Copy(group.padding);
            }
            if (TryGetComponent<GridLayoutGroup>(out var grid))
            {
                s.cellSize = grid.cellSize; s.gridSpacing = grid.spacing; s.constraintCount = grid.constraintCount;
                s.padding = Copy(grid.padding);
            }
            if (TryGetComponent<LayoutElement>(out var le))
            {
                s.minSize = new Vector2(le.minWidth, le.minHeight);
                s.preferredSize = new Vector2(le.preferredWidth, le.preferredHeight);
                s.flexibleSize = new Vector2(le.flexibleWidth, le.flexibleHeight);
                s.ignoreLayout = le.ignoreLayout;
            }
            return s;
        }

        private void Write(Snapshot s, Vector4 insets, bool restoringDesktop = false)
        {
            if ((parts & Parts.Rect) != 0 && transform is RectTransform rt)
            {
                rt.anchorMin = s.anchorMin; rt.anchorMax = s.anchorMax; rt.pivot = s.pivot;
                rt.sizeDelta = s.sizeDelta; rt.anchoredPosition = s.anchoredPosition;
                if (!restoringDesktop) ApplySafeArea(rt, insets);
            }
            if ((parts & Parts.Scale) != 0 && s.localScale != Vector3.zero)
                transform.localScale = s.localScale;
            if ((parts & Parts.FontSize) != 0 && TryGetComponent<TMP_Text>(out var text))
            {
                text.fontSize = s.fontSize;
                if (s.fontSizeMin > 0f) text.fontSizeMin = s.fontSizeMin;
                if (s.fontSizeMax > 0f) text.fontSizeMax = s.fontSizeMax;
            }
            if ((parts & Parts.LayoutGroup) != 0 && TryGetComponent<HorizontalOrVerticalLayoutGroup>(out var group))
            {
                group.spacing = s.spacing;
                if (s.padding != null) group.padding = Copy(s.padding);
            }
            if ((parts & Parts.Grid) != 0 && TryGetComponent<GridLayoutGroup>(out var grid))
            {
                grid.cellSize = s.cellSize; grid.spacing = s.gridSpacing;
                if (s.constraintCount > 0) grid.constraintCount = s.constraintCount;
                if (s.padding != null) grid.padding = Copy(s.padding);
            }
            if ((parts & Parts.LayoutElement) != 0 && TryGetComponent<LayoutElement>(out var le))
            {
                le.minWidth = s.minSize.x; le.minHeight = s.minSize.y;
                le.preferredWidth = s.preferredSize.x; le.preferredHeight = s.preferredSize.y;
                le.flexibleWidth = s.flexibleSize.x; le.flexibleHeight = s.flexibleSize.y;
                le.ignoreLayout = s.ignoreLayout;
            }
        }

        private void ApplySafeArea(RectTransform rt, Vector4 insets)
        {
            if (safeEdges == SafeEdges.None) return;
            var top = (safeEdges & SafeEdges.Top) != 0 ? insets.w : 0f;
            var bottom = (safeEdges & SafeEdges.Bottom) != 0 ? insets.y : 0f;

            var stretchedY = !Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y);
            if (stretchedY)
            {
                rt.offsetMax -= new Vector2(0f, top);
                rt.offsetMin += new Vector2(0f, bottom);
            }
            else if (rt.anchorMin.y >= 0.5f)
            {
                rt.anchoredPosition -= new Vector2(0f, top);
            }
            else
            {
                rt.anchoredPosition += new Vector2(0f, bottom);
            }
        }

        private static RectOffset Copy(RectOffset o) => o == null ? null : new RectOffset(o.left, o.right, o.top, o.bottom);

        /// <summary>Editor helper: a snapshot of the element as it is now.</summary>
        public Snapshot CaptureCurrent() => Capture();
    }
}

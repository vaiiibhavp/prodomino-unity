using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Mobile navigation drawer. In portrait the desktop sidebar objects are moved (at runtime only)
    /// into a panel that slides in from the left when the header's menu button is pressed, as in the
    /// Figma mobile dashboard. In landscape they go back to their original parent and order, so the
    /// desktop sidebar is unchanged. The objects keep all their components and references.
    /// </summary>
    public class MobileNavDrawer : MonoBehaviour
    {
        [SerializeField] private RectTransform panel;
        [SerializeField] private RectTransform itemsRoot;
        [SerializeField] private Button scrim;
        [SerializeField] private Button openButton;
        [SerializeField] private RectTransform[] movedItems = Array.Empty<RectTransform>();
        [SerializeField] private float slideSeconds = 0.2f;

        private struct Origin
        {
            public Transform parent;
            public int siblingIndex;
        }

        private readonly Dictionary<RectTransform, Origin> origins = new();
        private readonly List<Button> hookedButtons = new();
        private CanvasGroup scrimGroup, panelGroup;
        private bool isOpen;
        private float t; // 0 closed .. 1 open

        public bool IsOpen => isOpen;

        private void Awake()
        {
            if (scrim)
            {
                scrimGroup = scrim.GetComponent<CanvasGroup>();
                if (!scrimGroup) scrimGroup = scrim.gameObject.AddComponent<CanvasGroup>();
                scrim.onClick.AddListener(Close);
            }
            if (openButton) openButton.onClick.AddListener(Toggle);
            if (panel)
            {
                panelGroup = panel.GetComponent<CanvasGroup>();
                if (!panelGroup) panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            }

            ResponsiveLayout.Changing += OnLayoutChanging;
            if (ResponsiveLayout.IsInitialized) OnLayoutChanging();
            SetProgress(0f);
        }

        private void OnDestroy()
        {
            ResponsiveLayout.Changing -= OnLayoutChanging;
            foreach (var b in hookedButtons)
                if (b) b.onClick.RemoveListener(Close);
        }

        // Runs before elements switch profile, so their portrait rects apply inside the drawer and
        // their desktop rects are restored under the original parent.
        private void OnLayoutChanging()
        {
            var portrait = ResponsiveLayout.PendingPortrait;
            if (portrait) MoveIn();
            else MoveOut();
        }

        /// <summary>Moves the items in or out explicitly (used by editor previews).</summary>
        public void SetPortrait(bool portrait)
        {
            if (portrait) MoveIn();
            else MoveOut();
        }

        private void MoveIn()
        {
            if (!itemsRoot) return;
            foreach (var item in movedItems)
            {
                if (!item || origins.ContainsKey(item)) continue;
                origins[item] = new Origin { parent = item.parent, siblingIndex = item.GetSiblingIndex() };
                item.SetParent(itemsRoot, false);
            }
            HookButtons();
            Close(true);
        }

        private void MoveOut()
        {
            // Restore in original sibling order (lowest index first) so indices stay valid.
            var list = new List<KeyValuePair<RectTransform, Origin>>(origins);
            list.Sort((a, b) => a.Value.siblingIndex.CompareTo(b.Value.siblingIndex));
            foreach (var kv in list)
            {
                if (!kv.Key || !kv.Value.parent) continue;
                kv.Key.SetParent(kv.Value.parent, false);
                kv.Key.SetSiblingIndex(Mathf.Min(kv.Value.siblingIndex, kv.Value.parent.childCount - 1));
            }
            origins.Clear();
            Close(true);
        }

        // Any button in the drawer (navigation, settings, help, invite) closes it after its own action.
        private void HookButtons()
        {
            foreach (var b in itemsRoot.GetComponentsInChildren<Button>(true))
            {
                if (hookedButtons.Contains(b)) continue;
                b.onClick.AddListener(Close);
                hookedButtons.Add(b);
            }
        }

        /// <summary>Editor preview: shows the drawer fully open or closed without animating.</summary>
        public void SetOpenImmediate(bool open)
        {
            isOpen = open;
            SetProgress(open ? 1f : 0f);
        }

        public void Toggle()
        {
            if (isOpen) Close();
            else Open();
        }

        public void Open()
        {
            isOpen = true;
            if (scrim) scrim.gameObject.SetActive(true);
            enabled = true;
        }

        public void Close() => Close(false);

        private void Close(bool immediate)
        {
            isOpen = false;
            if (immediate) SetProgress(0f);
            enabled = true;
        }

        private void Update()
        {
            var target = isOpen ? 1f : 0f;
            var step = slideSeconds > 0f ? Time.unscaledDeltaTime / slideSeconds : 1f;
            t = Mathf.MoveTowards(t, target, step);
            SetProgress(t);
            if (Mathf.Approximately(t, target)) enabled = false;
        }

        private void SetProgress(float value)
        {
            t = value;
            var eased = 1f - (1f - value) * (1f - value);
            if (panel) panel.anchoredPosition = new Vector2(Mathf.Lerp(-panel.rect.width, 0f, eased), panel.anchoredPosition.y);
            if (scrimGroup)
            {
                scrimGroup.alpha = eased;
                scrimGroup.blocksRaycasts = value > 0f;
                scrimGroup.interactable = value > 0f;
            }
            var visible = value > 0f;
            // The panel stays active (it holds the navigation controller); closed, it is off-screen
            // and ignores input.
            if (panelGroup)
            {
                panelGroup.blocksRaycasts = visible;
                panelGroup.interactable = visible;
            }
            if (scrim && scrim.gameObject.activeSelf != visible) scrim.gameObject.SetActive(visible);
        }
    }
}

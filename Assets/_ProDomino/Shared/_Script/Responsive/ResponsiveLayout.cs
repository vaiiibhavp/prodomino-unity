using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Current layout profile of the app. The desktop layout (authored at 1920x1080) is used for
    /// landscape screens; portrait screens (phones held upright) switch to the mobile layout from the
    /// Figma "Mobile Responsive UI" page. <see cref="ResponsiveCanvas"/> decides the profile and
    /// raises <see cref="Changing"/> (before elements switch) and <see cref="Changed"/> (after).
    /// </summary>
    public static class ResponsiveLayout
    {
        private static readonly HashSet<ResponsiveElement> elements = new();

        /// <summary>True while the mobile portrait layout is active.</summary>
        public static bool IsPortrait { get; private set; }

        /// <summary>True once a <see cref="ResponsiveCanvas"/> has decided the profile.</summary>
        public static bool IsInitialized { get; private set; }

        /// <summary>Safe-area insets (left, bottom, right, top) in units of the main canvas.</summary>
        public static Vector4 SafeInsets { get; private set; }

        /// <summary>Raised before elements switch profile. Undo hand-made layout changes here.</summary>
        public static event Action Changing;

        /// <summary>Raised after every element has switched profile.</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            elements.Clear();
            IsPortrait = PendingPortrait = IsInitialized = false;
            SafeInsets = Vector4.zero;
            Changing = null;
            Changed = null;
        }

        internal static void Register(ResponsiveElement element) => elements.Add(element);

        internal static void Unregister(ResponsiveElement element) => elements.Remove(element);

        /// <summary>The profile being switched to; valid inside <see cref="Changing"/>.</summary>
        public static bool PendingPortrait { get; private set; }

        internal static void Set(bool portrait, Vector4 safeInsets, IEnumerable<ResponsiveElement> extraElements)
        {
            PendingPortrait = portrait;
            Changing?.Invoke();

            IsPortrait = portrait;
            SafeInsets = safeInsets;
            IsInitialized = true;

            // Parents are listed before children by GetComponentsInChildren, so stretched parents
            // have their final size before children that depend on it are applied.
            var applied = new HashSet<ResponsiveElement>();
            if (extraElements != null)
                foreach (var e in extraElements)
                    if (e && applied.Add(e)) e.ApplyCurrent();
            foreach (var e in new List<ResponsiveElement>(elements))
                if (e && applied.Add(e)) e.ApplyCurrent();

            Changed?.Invoke();
        }
    }
}

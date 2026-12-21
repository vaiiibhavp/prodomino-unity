using System;
using UnityEngine;
using UnityEngine.UI;

namespace ProDomino.Shared.Responsive
{
    /// <summary>
    /// Portrait only: replaces desktop sprites with their mobile versions on a set of Images (a
    /// button's background and its selection / hover overlays), including the state sprites a
    /// <see cref="CustomButtonUI"/> on the same object swaps in when it is selected, hovered or
    /// deselected, so the button keeps its selection logic and only its art changes.
    /// List it in the ResponsiveElement's portrait-only behaviours: enabling it switches to the
    /// portrait sprites, disabling it (landscape, or the object turned off) puts the desktop ones back.
    /// </summary>
    [ExecuteAlways]
    public class PortraitSpriteSwap : MonoBehaviour
    {
        [Serializable]
        public struct Pair
        {
            public Sprite desktop;
            public Sprite portrait;
        }

        [SerializeField] private Image[] images = Array.Empty<Image>();
        [SerializeField] private Pair[] sprites = Array.Empty<Pair>();
        [Tooltip("Image type to use in portrait (portrait sprites are usually 9-sliced).")]
        [SerializeField] private Image.Type portraitType = Image.Type.Sliced;

        [NonSerialized] private bool swapped;
        [NonSerialized] private Image.Type[] desktopTypes;

        public void Setup(Image[] targets, Pair[] pairs, Image.Type type)
        {
            images = targets ?? Array.Empty<Image>(); sprites = pairs ?? Array.Empty<Pair>(); portraitType = type;
        }

        private void OnEnable()
        {
            if (swapped) return;
            desktopTypes = new Image.Type[images.Length];
            for (int i = 0; i < images.Length; i++)
            {
                if (!images[i]) continue;
                desktopTypes[i] = images[i].type;
                if (IsMapped(images[i].sprite, toPortrait: true)) images[i].type = portraitType;
            }
            Swap(toPortrait: true);
            swapped = true;
        }

        private void OnDisable()
        {
            if (!swapped) return;
            Swap(toPortrait: false);
            for (int i = 0; i < images.Length; i++)
                if (images[i] && desktopTypes != null && i < desktopTypes.Length) images[i].type = desktopTypes[i];
            swapped = false;
        }

        private void Swap(bool toPortrait)
        {
            foreach (var image in images)
                if (image) image.sprite = Map(image.sprite, toPortrait);

            if (!TryGetComponent<CustomButtonUI>(out var button)) return;
            foreach (var state in button.imageStates)
            {
                if (state == null || Array.IndexOf(images, state.image) < 0) continue;
                state.selectedStateAsset = Map(state.selectedStateAsset, toPortrait);
                state.deselectedStateAsset = Map(state.deselectedStateAsset, toPortrait);
                state.hoverStateAsset = Map(state.hoverStateAsset, toPortrait);
                state.OriginalAsset = Map(state.OriginalAsset, toPortrait);
            }
        }

        private bool IsMapped(Sprite s, bool toPortrait) => s && Map(s, toPortrait) != s;

        private Sprite Map(Sprite s, bool toPortrait)
        {
            if (!s) return s;
            foreach (var p in sprites)
            {
                if (!p.desktop || !p.portrait) continue;
                if (toPortrait && s == p.desktop) return p.portrait;
                if (!toPortrait && s == p.portrait) return p.desktop;
            }
            return s;
        }
    }
}

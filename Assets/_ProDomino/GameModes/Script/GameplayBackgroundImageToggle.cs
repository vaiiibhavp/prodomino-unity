using UnityEngine;
using UnityEngine.UI;

namespace ProDomino.GameModes
{
    /// <summary>
    /// Disables the main canvas "Background" Image while a gameplay board exists and enables it again once the
    /// last one is gone. Only the Image component is touched: every screen lives under that same GameObject.
    /// </summary>
    public class GameplayBackgroundImageToggle : MonoBehaviour
    {
        [SerializeField] private Image backgroundImage;

        private void OnEnable()
        {
            AbstractGameMode.OnGameplayActiveChanged += ApplyGameplayState;

            // Sync with a match that may have started or ended while this component was disabled
            ApplyGameplayState(AbstractGameMode.IsAnyGameplayActive);
        }

        private void OnDisable()
        {
            AbstractGameMode.OnGameplayActiveChanged -= ApplyGameplayState;
        }

        private void ApplyGameplayState(bool isGameplayActive)
        {
            if (backgroundImage)
                backgroundImage.enabled = !isGameplayActive;
        }
    }
}

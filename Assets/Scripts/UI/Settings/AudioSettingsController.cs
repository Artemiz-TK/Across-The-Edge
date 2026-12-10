
using AcrossTheEdge.Managers;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Settings
{
    public class AudioSettingsController : MonoBehaviour
    {
        [Header("Music Settings")]
        [SerializeField]
        private Slider m_MusicVolumeSlider;

        [Header("SFX Settings")]
        [SerializeField]
        private Slider m_SfxVolumeSlider;

        private void Awake()
        {
            ConfigureSliders();
        }

        private void OnEnable()
        {
            SubscribeToEvents();
            RefreshSliders();
        }

        private void Start()
        {
            // Garante a sincronização depois da inicialização
            // dos gerenciadores da cena.
            RefreshSliders();
        }

        private void OnDisable()
        {
            UnsubscribeFromEvents();
        }

        // ==================================================
        // INITIALIZATION
        // ==================================================

        private void ConfigureSliders()
        {
            ConfigureSlider(m_MusicVolumeSlider);
            ConfigureSlider(m_SfxVolumeSlider);
        }

        private void ConfigureSlider(Slider slider)
        {
            if (slider == null)
                return;

            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
        }

        // ==================================================
        // EVENT SUBSCRIPTION
        // ==================================================

        private void SubscribeToEvents()
        {
            if (m_MusicVolumeSlider != null)
            {
                m_MusicVolumeSlider.onValueChanged.AddListener(
                    HandleMusicVolumeChanged
                );
            }

            if (m_SfxVolumeSlider != null)
            {
                m_SfxVolumeSlider.onValueChanged.AddListener(
                    HandleSfxVolumeChanged
                );
            }
        }

        private void UnsubscribeFromEvents()
        {
            if (m_MusicVolumeSlider != null)
            {
                m_MusicVolumeSlider.onValueChanged.RemoveListener(
                    HandleMusicVolumeChanged
                );
            }

            if (m_SfxVolumeSlider != null)
            {
                m_SfxVolumeSlider.onValueChanged.RemoveListener(
                    HandleSfxVolumeChanged
                );
            }
        }

        // ==================================================
        // VOLUME HANDLERS
        // ==================================================

        private void HandleMusicVolumeChanged(float value)
        {
            AudioManager.Singleton?.SetMasterMusicVolume(value);
        }

        private void HandleSfxVolumeChanged(float value)
        {
            AudioManager.Singleton?.SetMasterSfxVolume(value);
        }

        // ==================================================
        // SLIDER SYNCHRONIZATION
        // ==================================================

        public void RefreshSliders()
        {
            AudioManager audioManager = AudioManager.Singleton;

            if (audioManager == null)
                return;

            if (m_MusicVolumeSlider != null)
            {
                m_MusicVolumeSlider.SetValueWithoutNotify(
                    audioManager.MasterMusicVolume
                );
            }

            if (m_SfxVolumeSlider != null)
            {
                m_SfxVolumeSlider.SetValueWithoutNotify(
                    audioManager.MasterSfxVolume
                );
            }
        }
    }
}

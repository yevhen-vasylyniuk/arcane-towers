using UnityEngine;
using UnityEngine.UI;

namespace ArcaneTowers
{
    /// <summary>
    /// Два повзунки в меню: гучність музики та гучність ефектів.
    /// Пише значення в SoundSettings, а AudioManager одразу їх застосовує.
    /// </summary>
    public class VolumeSettingsUI : MonoBehaviour
    {
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Text musicValueText;
        [SerializeField] private Text sfxValueText;

        private const float PreviewInterval = 0.18f; // як часто грати пробний звук під час перетягування
        private float lastPreviewTime;

        private void Start()
        {
            // Спершу виставляємо збережені значення без сповіщень, потім підписуємось.
            if (musicSlider != null)
            {
                musicSlider.SetValueWithoutNotify(SoundSettings.MusicVolume);
                musicSlider.onValueChanged.AddListener(OnMusicChanged);
            }
            if (sfxSlider != null)
            {
                sfxSlider.SetValueWithoutNotify(SoundSettings.SfxVolume);
                sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            }
            RefreshLabels();
        }

        private void OnDestroy()
        {
            if (musicSlider != null) musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
        }

        private void OnMusicChanged(float value)
        {
            SoundSettings.MusicVolume = value;
            RefreshLabels();
        }

        /// <summary>Змінює гучність ефектів і грає клік, щоб було чутно нову гучність.</summary>
        private void OnSfxChanged(float value)
        {
            SoundSettings.SfxVolume = value;
            RefreshLabels();
            if (Time.unscaledTime - lastPreviewTime < PreviewInterval) return;
            lastPreviewTime = Time.unscaledTime;
            AudioManager.Play(SfxId.Click, 0f);
        }

        /// <summary>Показує гучність у відсотках поруч із повзунками.</summary>
        private void RefreshLabels()
        {
            if (musicValueText != null) musicValueText.text = Mathf.RoundToInt(SoundSettings.MusicVolume * 100f) + "%";
            if (sfxValueText != null) sfxValueText.text = Mathf.RoundToInt(SoundSettings.SfxVolume * 100f) + "%";
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace LastOrder
{
    public class SettingsPanel : MonoBehaviour
    {
        const float PreviewInterval = 0.15f;

        [SerializeField] Slider volume;
        [SerializeField] Slider brightness;
        [SerializeField] Slider sensitivity;
        [SerializeField] Slider quality;
        [SerializeField] Text qualityValue;
        [SerializeField] Text volumeValue;
        [SerializeField] Text brightnessValue;
        [SerializeField] Text sensitivityValue;
        [SerializeField] UISwitch retro;
        [SerializeField] UISwitch fullscreen;
        [SerializeField] AudioSource uiSource;

        float nextPreview;

        void Awake()
        {
            volume.onValueChanged.AddListener(SetVolume);
            brightness.onValueChanged.AddListener(SetBrightness);
            sensitivity.onValueChanged.AddListener(SetSensitivity);
            if (quality != null)
            {
                quality.minValue = 0f;
                quality.maxValue = GameSettings.QualityNames.Length - 1;
                quality.wholeNumbers = true;
                quality.onValueChanged.AddListener(SetQuality);
            }
            if (retro != null) retro.Changed += v => { GameSettings.RetroFilter = v; Click(); };
            if (fullscreen != null) fullscreen.Changed += v =>
            {
                Screen.fullScreenMode = v ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                Click();
            };
        }

        void OnEnable()
        {
            volume.SetValueWithoutNotify(GameSettings.MasterVolume);
            brightness.SetValueWithoutNotify(GameSettings.Brightness);
            sensitivity.SetValueWithoutNotify(GameSettings.Sensitivity);
            volumeValue.text = Percent(GameSettings.MasterVolume);
            brightnessValue.text = Percent(GameSettings.Brightness);
            sensitivityValue.text = Percent(GameSettings.Sensitivity);
            if (quality != null)
            {
                quality.SetValueWithoutNotify(GameSettings.Quality);
                qualityValue.text = GameSettings.QualityNames[GameSettings.Quality];
            }
            if (retro != null) retro.Set(GameSettings.RetroFilter, true);
            if (fullscreen != null) fullscreen.Set(Screen.fullScreenMode != FullScreenMode.Windowed, true);
        }

        void OnDisable() => PlayerPrefs.Save();

        void SetVolume(float value)
        {
            GameSettings.MasterVolume = value;
            volumeValue.text = Percent(value);
            if (Time.unscaledTime < nextPreview) return;
            nextPreview = Time.unscaledTime + PreviewInterval;
            Click();
        }

        void SetBrightness(float value)
        {
            GameSettings.Brightness = value;
            brightnessValue.text = Percent(value);
        }

        void SetSensitivity(float value)
        {
            GameSettings.Sensitivity = value;
            sensitivityValue.text = Percent(value);
        }

        void SetQuality(float value)
        {
            GameSettings.Quality = Mathf.RoundToInt(value);
            qualityValue.text = GameSettings.QualityNames[GameSettings.Quality];
            Click();
        }

        void Click()
        {
            if (uiSource != null) uiSource.PlayClip(AudioLibrary.UiClick);
        }

        static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";
    }
}

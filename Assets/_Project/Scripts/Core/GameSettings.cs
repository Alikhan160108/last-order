using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastOrder
{
    public static class GameSettings
    {
        public const float MoodExposure = 0.55f;

        const float ExposureRange = 1.5f;
        const string VolumeKey = "settings_volume";
        const string BrightnessKey = "settings_brightness";
        const string RetroKey = "settings_retro_v2";
        const string SensitivityKey = "settings_sensitivity";
        const string QualityKey = "settings_quality";

        public static readonly string[] QualityNames = { "Низкое", "Среднее", "Высокое" };

        static ColorAdjustments exposure;
        static float masterVolume = 1f;
        static float brightness = 0.5f;
        static bool retro;
        static float sensitivity = 0.5f;
        static int quality = 2;
        static UniversalRenderPipelineAsset pipeline;
        static ScriptableRendererFeature ssao;
        static float baseScale = 1f, baseShadow = 24f;
        static int baseMainShadow = 2048, baseExtraShadow = 2048;

        public static event System.Action Changed;

        public static float MasterVolume
        {
            get => masterVolume;
            set
            {
                masterVolume = Mathf.Clamp01(value);
                AudioListener.volume = masterVolume;
                PlayerPrefs.SetFloat(VolumeKey, masterVolume);
            }
        }

        public static float Brightness
        {
            get => brightness;
            set
            {
                brightness = Mathf.Clamp01(value);
                exposure.postExposure.Override(MoodExposure + (brightness * 2f - 1f) * ExposureRange);
                PlayerPrefs.SetFloat(BrightnessKey, brightness);
            }
        }

        public static bool RetroFilter
        {
            get => retro;
            set
            {
                retro = value;
                PlayerPrefs.SetInt(RetroKey, retro ? 1 : 0);
                Changed?.Invoke();
            }
        }

        public static float Sensitivity
        {
            get => sensitivity;
            set
            {
                sensitivity = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(SensitivityKey, sensitivity);
            }
        }

        public static int Quality
        {
            get => quality;
            set
            {
                quality = Mathf.Clamp(value, 0, QualityNames.Length - 1);
                PlayerPrefs.SetInt(QualityKey, quality);
                ApplyQuality();
                Changed?.Invoke();
            }
        }

        public static float RenderScaleFor(int level) => level <= 0 ? 0.7f : level == 1 ? 0.85f : baseScale;
        public static float ShadowDistanceFor(int level) => level <= 0 ? 10f : level == 1 ? 16f : baseShadow;
        public static float RenderScale => RenderScaleFor(quality);
        public static bool SsaoEnabled => ssao != null && ssao.isActive;

        static void ApplyQuality()
        {
            if (pipeline == null) return;
            if (!retro) pipeline.renderScale = RenderScale;
            pipeline.shadowDistance = ShadowDistanceFor(quality);
            pipeline.mainLightShadowmapResolution = quality == 0 ? 1024 : baseMainShadow;
            pipeline.additionalLightsShadowmapResolution = quality == 0 ? 1024 : quality == 1 ? Mathf.Min(2048, baseExtraShadow) : baseExtraShadow;
            if (ssao != null) ssao.SetActive(quality > 0);
        }

        static void CapturePipeline()
        {
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) return;
            baseScale = pipeline.renderScale;
            baseShadow = pipeline.shadowDistance;
            baseMainShadow = pipeline.mainLightShadowmapResolution;
            baseExtraShadow = pipeline.additionalLightsShadowmapResolution;
            var field = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (field?.GetValue(pipeline) is ScriptableRendererData[] list)
                foreach (var data in list)
                    if (data != null)
                        foreach (var f in data.rendererFeatures)
                            if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") ssao = f;
#if UNITY_EDITOR
            Application.quitting += RestorePipeline;
#endif
        }

        static void RestorePipeline()
        {
            if (pipeline == null) return;
            pipeline.renderScale = baseScale;
            pipeline.shadowDistance = baseShadow;
            pipeline.mainLightShadowmapResolution = baseMainShadow;
            pipeline.additionalLightsShadowmapResolution = baseExtraShadow;
            if (ssao != null) ssao.SetActive(true);
        }

        public static float MouseScale => Mathf.Lerp(0.03f, 0.25f, sensitivity);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            exposure = profile.Add<ColorAdjustments>();

            var go = new GameObject("BrightnessVolume");
            Object.DontDestroyOnLoad(go);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.sharedProfile = profile;

            MasterVolume = PlayerPrefs.GetFloat(VolumeKey, 1f);
            Brightness = PlayerPrefs.GetFloat(BrightnessKey, 0.5f);
            retro = PlayerPrefs.GetInt(RetroKey, 0) == 1;
            sensitivity = PlayerPrefs.GetFloat(SensitivityKey, 0.5f);
            CapturePipeline();
            quality = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, 2), 0, QualityNames.Length - 1);
            ApplyQuality();

            QualitySettings.vSyncCount = 1;
            Application.targetFrameRate = -1;
        }
    }
}

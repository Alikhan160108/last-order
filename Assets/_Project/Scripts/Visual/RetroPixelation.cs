using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastOrder
{
    public class RetroPixelation : MonoBehaviour
    {
        static readonly int StrengthId = Shader.PropertyToID("_RetroStrength");

        [SerializeField] int targetLines = 270;

        UniversalRenderPipelineAsset urp;
        UpscalingFilterSelection originalFilter;

        void OnEnable()
        {
            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null) originalFilter = urp.upscalingFilter;
            GameSettings.Changed += Apply;
            Apply();
        }

        void Apply()
        {
            bool on = GameSettings.RetroFilter;
            Shader.SetGlobalFloat(StrengthId, on ? 1f : 0f);
            if (urp == null) return;
            urp.upscalingFilter = on ? UpscalingFilterSelection.Point : UpscalingFilterSelection.Auto;
            if (!on) urp.renderScale = GameSettings.RenderScale;
        }

        void Update()
        {
            if (urp == null || Screen.height <= 0 || !GameSettings.RetroFilter) return;
            float scale = Mathf.Clamp(targetLines / (float)Screen.height, 0.1f, 1f);
            if (!Mathf.Approximately(urp.renderScale, scale)) urp.renderScale = scale;
        }

        void OnDisable()
        {
            GameSettings.Changed -= Apply;
            if (urp == null) return;
            urp.renderScale = GameSettings.RenderScale;
            urp.upscalingFilter = originalFilter;
        }
    }
}

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastOrder
{
    public class RetroPixelation : MonoBehaviour
    {
        [SerializeField] int targetLines = 240;

        UniversalRenderPipelineAsset urp;
        float originalScale;
        UpscalingFilterSelection originalFilter;

        void OnEnable()
        {
            urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null) return;
            originalScale = urp.renderScale;
            originalFilter = urp.upscalingFilter;
            urp.upscalingFilter = UpscalingFilterSelection.Point;
        }

        void Update()
        {
            if (urp == null || Screen.height <= 0) return;
            urp.renderScale = Mathf.Clamp(targetLines / (float)Screen.height, 0.1f, 1f);
        }

        void OnDisable()
        {
            if (urp == null) return;
            urp.renderScale = originalScale;
            urp.upscalingFilter = originalFilter;
        }
    }
}

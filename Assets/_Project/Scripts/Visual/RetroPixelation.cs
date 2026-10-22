using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastOrder
{
    /// <summary>
    /// Эффект PS1: картинка рендерится в низком разрешении (~240 строк) и растягивается
    /// без сглаживания (Point). Интерфейс при этом остаётся чётким.
    /// Меняет Render Scale в URP Asset и возвращает исходное значение при выходе.
    /// </summary>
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

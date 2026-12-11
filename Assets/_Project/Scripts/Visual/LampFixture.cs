using UnityEngine;

namespace LastOrder
{
    public class LampFixture : MonoBehaviour
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] Light lamp;
        [SerializeField] Renderer[] glow;
        [SerializeField] Color glowColor = new Color(1f, 0.8f, 0.55f) * 3f;
        [SerializeField] Renderer cone;

        MaterialPropertyBlock block;
        float baseIntensity;
        float last = -1f;
        Color coneColor;

        public Light Lamp => lamp;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            baseIntensity = lamp != null && lamp.intensity > 0f ? lamp.intensity : 1f;
            if (cone != null) coneColor = cone.sharedMaterial.GetColor(ColorId);
        }

        void LateUpdate()
        {
            float k = lamp != null && lamp.enabled && lamp.gameObject.activeInHierarchy ? lamp.intensity / baseIntensity : 0f;
            if (Mathf.Abs(k - last) < 0.01f) return;
            last = k;

            if (glow != null)
            {
                block.Clear();
                block.SetColor(EmissionId, glowColor * Mathf.Clamp01(k));
                foreach (var r in glow) if (r != null) r.SetPropertyBlock(block);
            }

            if (cone != null)
            {
                cone.enabled = k > 0.05f;
                if (cone.enabled)
                {
                    block.Clear();
                    block.SetColor(ColorId, coneColor * Mathf.Clamp(k, 0f, 1.5f));
                    cone.SetPropertyBlock(block);
                }
            }
        }
    }
}

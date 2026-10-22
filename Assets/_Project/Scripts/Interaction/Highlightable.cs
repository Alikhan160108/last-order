using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Янтарная подсветка под кофеином (от 30). Единственный тёплый цвет в игре.
    /// hiddenWithoutCaffeine = true — предмет вообще не видно и нельзя взять без кофеина.
    /// </summary>
    public class Highlightable : MonoBehaviour
    {
        [SerializeField] Material glowMaterial;
        [SerializeField] bool hiddenWithoutCaffeine;

        Renderer[] renderers;
        Material[][] originalMaterials;
        bool? glowing;

        /// <summary>Видит ли игрок предмет сейчас.</summary>
        public bool IsRevealed => !hiddenWithoutCaffeine || CaffeineSystem.GlobalSensesActive;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            originalMaterials = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) originalMaterials[i] = renderers[i].sharedMaterials;
        }

        void Update()
        {
            bool glow = CaffeineSystem.GlobalSensesActive;
            if (glowing == glow) return; // меняем материалы только при переключении
            glowing = glow;

            for (int i = 0; i < renderers.Length; i++)
            {
                if (glow && glowMaterial != null)
                {
                    var mats = new Material[originalMaterials[i].Length];
                    for (int m = 0; m < mats.Length; m++) mats[m] = glowMaterial;
                    renderers[i].sharedMaterials = mats;
                }
                else
                {
                    renderers[i].sharedMaterials = originalMaterials[i];
                }
                renderers[i].enabled = glow || !hiddenWithoutCaffeine;
            }
        }
    }
}

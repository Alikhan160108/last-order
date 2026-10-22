using UnityEngine;
using UnityEngine.Rendering;

namespace LastOrder
{
    /// <summary>
    /// Как кофеин меняет картинку:
    ///  - от 30 глаза привыкают к темноте (поднимается ambient, редеет туман) — важно в подвале;
    ///  - чем выше уровень, тем сильнее «кофеиновый» пост-эффект (хроматическая аберрация);
    ///  - при передозировке включается красный пульсирующий эффект.
    /// </summary>
    public class CaffeineVision : MonoBehaviour
    {
        [SerializeField] Volume caffeineVolume;
        [SerializeField] Volume overdoseVolume;
        [SerializeField] Color sensesAmbientBoost = new Color(0.11f, 0.1f, 0.09f); // в подвале сильнее
        [SerializeField, Range(0f, 1f)] float sensesFogReduction = 0.5f;

        float senses;
        float baseFogDensity;

        void Start() => baseFogDensity = RenderSettings.fogDensity;

        void Update()
        {
            var director = LevelDirector.Instance;
            if (director == null) return;

            float caffeine = GameSession.Caffeine;
            senses = Mathf.MoveTowards(senses, caffeine >= CaffeineSystem.SensesThreshold ? 1f : 0f, Time.deltaTime * 1.5f);
            Ambient.Apply(director.BaseAmbient + sensesAmbientBoost * senses);
            RenderSettings.fogDensity = baseFogDensity * (1f - sensesFogReduction * senses);

            if (caffeineVolume != null)
                caffeineVolume.weight = Mathf.Clamp01((caffeine - CaffeineSystem.SensesThreshold) / 70f);

            if (overdoseVolume != null)
            {
                var player = director.Player;
                bool overdosed = player != null && player.Caffeine != null && player.Caffeine.Overdosed;
                float pulse = 0.7f + 0.3f * Mathf.Sin(Time.time * 8f);
                overdoseVolume.weight = Mathf.MoveTowards(overdoseVolume.weight, overdosed ? pulse : 0f, Time.deltaTime * 3f);
            }
        }
    }
}

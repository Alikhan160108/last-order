using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Скрипт музыки. В меню уютный джаз звучит чисто, в игре он «плывёт» и глохнет:
    /// чем ближе монстр и чем выше кофеин, тем ниже тон, сильнее «плавание» и фильтр.
    /// Нужны AudioSource и AudioLowPassFilter на том же объекте.
    /// </summary>
    [RequireComponent(typeof(AudioSource), typeof(AudioLowPassFilter))]
    public class MusicDirector : MonoBehaviour
    {
        [SerializeField] bool distortInGame = true;
        [SerializeField] float baseVolume = 0.45f;
        [SerializeField] float monsterDistance = 14f;

        AudioSource source;
        AudioLowPassFilter lowPass;
        float tension;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            lowPass = GetComponent<AudioLowPassFilter>();
            source.playOnAwake = false;
            source.clip = AudioLibrary.JazzMusic;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = baseVolume;
            source.Play();
        }

        void Update()
        {
            if (!distortInGame) return;

            float target = 0f;
            if (GameSession.Stage != GameStage.Prologue) target = 0.35f; // после превращения всегда тревожно
            if (LevelDirector.Instance != null && LevelDirector.Instance.IsBasement) target = 0.55f;

            var monster = MonsterAI.Active;
            var player = LevelDirector.Instance != null ? LevelDirector.Instance.Player : null;
            if (monster != null && player != null)
            {
                float d = Vector3.Distance(monster.transform.position, player.transform.position);
                target = Mathf.Max(target, 1f - d / monsterDistance);
            }
            target = Mathf.Max(target, GameSession.Caffeine / 100f * 0.7f);
            tension = Mathf.MoveTowards(tension, Mathf.Clamp01(target), Time.deltaTime * 0.5f);

            // Плавающая высота тона, как у зажёванной кассеты.
            float wobble = Mathf.Sin(Time.time * 0.7f) * 0.6f + Mathf.Sin(Time.time * 2.3f) * 0.4f;
            source.pitch = 1f - tension * 0.12f + wobble * tension * 0.05f;
            lowPass.cutoffFrequency = Mathf.Lerp(20000f, 700f, tension);
            source.volume = baseVolume * Mathf.Lerp(1f, 0.6f, tension);
        }
    }
}

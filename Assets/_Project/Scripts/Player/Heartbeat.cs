using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Сердцебиение — главный звук игры. Темп растёт от кофеина и от близости монстра.
    /// При кофеине от 60 каждый удар сердца — это шум, который слышит Завсегдатай.
    /// </summary>
    public class Heartbeat : MonoBehaviour
    {
        [SerializeField] AudioSource source;
        [SerializeField] float restBpm = 65f;
        [SerializeField] float maxBpm = 170f;
        [SerializeField] float fearDistance = 10f;     // ближе этого монстр «пугает» и ускоряет сердце
        [SerializeField] float audibleNoiseRadius = 7f;
        [SerializeField] float overdoseNoiseRadius = 11f;

        CaffeineSystem caffeine;
        float timer;

        public float Bpm { get; private set; }
        /// <summary>1 в момент удара, затем затухает — HUD пульсирует иконкой.</summary>
        public float Pulse { get; private set; }
        public bool AudibleToMonster => caffeine != null && caffeine.HeartbeatAudible;

        void Awake() => caffeine = GetComponent<CaffeineSystem>();

        void Update()
        {
            float fear = 0f;
            var monster = MonsterAI.Active;
            if (monster != null)
            {
                float d = Vector3.Distance(monster.transform.position, transform.position);
                fear = Mathf.Clamp01(1f - d / fearDistance);
            }

            float caffeine01 = caffeine != null ? caffeine.Normalized : 0f;
            Bpm = Mathf.Lerp(restBpm, maxBpm, Mathf.Clamp01(caffeine01 * 0.8f + fear * 0.5f));

            Pulse = Mathf.MoveTowards(Pulse, 0f, Time.deltaTime * 4f);
            timer += Time.deltaTime;
            if (timer >= 60f / Bpm)
            {
                timer = 0f;
                Beat(caffeine01, fear);
            }
        }

        void Beat(float caffeine01, float fear)
        {
            Pulse = 1f;
            if (source != null)
            {
                source.volume = Mathf.Clamp01(0.12f + caffeine01 * 0.7f + fear * 0.4f);
                source.PlayOneShot(AudioLibrary.Heartbeat);
            }

            if (AudibleToMonster)
            {
                float radius = caffeine.Overdosed ? overdoseNoiseRadius : audibleNoiseRadius;
                NoiseSystem.Emit(transform.position, radius, true, NoiseKind.Heartbeat);
            }
        }
    }
}

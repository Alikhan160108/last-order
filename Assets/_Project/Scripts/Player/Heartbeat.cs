using UnityEngine;

namespace LastOrder
{
    public class Heartbeat : MonoBehaviour
    {
        [SerializeField] AudioSource source;
        [SerializeField] float restBpm = 65f;
        [SerializeField] float maxBpm = 170f;
        [SerializeField] float fearDistance = 10f;
        [SerializeField] float audibleNoiseRadius = 7f;
        [SerializeField] float overdoseNoiseRadius = 11f;

        CaffeineSystem caffeine;
        PlayerController controller;
        float timer;

        public float Bpm { get; private set; }
        public float Pulse { get; private set; }
        public bool AudibleToMonster => caffeine != null && caffeine.HeartbeatAudible;

        void Awake()
        {
            caffeine = GetComponent<CaffeineSystem>();
            controller = GetComponent<PlayerController>();
        }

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
                source.PlayClip(AudioLibrary.Heartbeat);
            }

            if (AudibleToMonster)
            {
                float radius = caffeine.Overdosed ? overdoseNoiseRadius : audibleNoiseRadius;
                if (controller != null) controller.ReportNoise(radius);
                NoiseSystem.Emit(transform.position, radius, true, NoiseKind.Heartbeat);
            }
        }
    }
}

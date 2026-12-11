using UnityEngine;

namespace LastOrder
{
    [RequireComponent(typeof(AudioSource), typeof(AudioLowPassFilter))]
    public class MusicDirector : MonoBehaviour
    {
        [SerializeField] bool distortInGame = true;
        [SerializeField] float baseVolume = 0.45f;
        [SerializeField] float monsterDistance = 14f;
        [SerializeField] float chaseVolume = 0.55f;
        [SerializeField] float chaseDistance = 16f;
        [SerializeField] float stalkDistance = 7f;

        public static MusicDirector Instance { get; private set; }

        AudioSource source;
        AudioSource chase;
        AudioLowPassFilter lowPass;
        float tension;
        float chaseLevel;
        float silence;

        public float ChaseLevel => chaseLevel;
        public float Silence => silence;

        void Awake()
        {
            Instance = this;
            source = GetComponent<AudioSource>();
            lowPass = GetComponent<AudioLowPassFilter>();
            source.spatialBlend = 0f;
            source.bypassReverbZones = true;
            source.volume = baseVolume;
            source.PlayLoop(AudioLibrary.JazzMusic);

            if (!distortInGame) return;
            var clip = Resources.Load<AudioClip>("Ambient/Chase");
            if (clip == null) return;
            var go = new GameObject("ChaseLayer");
            go.transform.SetParent(transform, false);
            chase = go.AddComponent<AudioSource>();
            chase.playOnAwake = false;
            chase.spatialBlend = 0f;
            chase.bypassReverbZones = true;
            chase.volume = 0f;
            chase.PlayLoop(clip);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static float ChaseTarget(bool chasing, float distance, float range) =>
            chasing ? Mathf.Clamp01(1.25f - distance / range) : 0f;

        public static float SilenceTarget(bool chasing, bool quietMonster, float distance, float range) =>
            !chasing && quietMonster ? Mathf.Clamp01(1.4f - distance / range) : 0f;

        void Update()
        {
            if (!distortInGame) return;

            float target = 0f;
            if (GameSession.Stage != GameStage.Prologue) target = 0.35f;
            if (LevelDirector.Instance != null && LevelDirector.Instance.IsBasement) target = 0.55f;

            float chaseWanted = 0f, silenceWanted = 0f;
            var monster = MonsterAI.Active;
            var player = LevelDirector.Instance != null ? LevelDirector.Instance.Player : null;
            if (monster != null && player != null && monster.CurrentState != MonsterAI.State.Served)
            {
                float d = Vector3.Distance(monster.transform.position, player.transform.position);
                target = Mathf.Max(target, 1f - d / monsterDistance);
                bool quiet = monster.Listening || monster.CurrentState == MonsterAI.State.Search || player.IsHidden;
                chaseWanted = ChaseTarget(monster.Chasing, d, chaseDistance);
                silenceWanted = SilenceTarget(monster.Chasing, quiet, d, stalkDistance);
            }
            target = Mathf.Max(target, GameSession.Caffeine / 100f * 0.7f);
            tension = Mathf.MoveTowards(tension, Mathf.Clamp01(target), Time.deltaTime * 0.5f);
            chaseLevel = Mathf.MoveTowards(chaseLevel, chaseWanted, Time.deltaTime * (chaseWanted > chaseLevel ? 1.6f : 0.3f));
            silence = Mathf.MoveTowards(silence, silenceWanted, Time.deltaTime * (silenceWanted > silence ? 1.2f : 0.4f));

            float wobble = Mathf.Sin(Time.time * 0.7f) * 0.6f + Mathf.Sin(Time.time * 2.3f) * 0.4f;
            source.pitch = 1f - tension * 0.12f + wobble * tension * 0.05f;
            lowPass.cutoffFrequency = Mathf.Lerp(20000f, 700f, tension);
            float duck = Mathf.Max(chaseLevel * 0.85f, silence * 0.9f);
            source.volume = baseVolume * Mathf.Lerp(1f, 0.6f, tension) * (1f - duck);
            if (chase != null) chase.volume = chaseVolume * chaseLevel * (1f - silence);
        }
    }
}

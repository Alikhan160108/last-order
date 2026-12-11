using UnityEngine;
using UnityEngine.AI;

namespace LastOrder
{
    public class MonsterAudio : MonoBehaviour
    {
        [SerializeField] NavMeshAgent agent;
        [SerializeField] AudioSource stepSource;
        [SerializeField] AudioSource voiceSource;
        [SerializeField] AudioSource breathSource;
        [SerializeField] float stepLength = 0.9f;

        float distance;
        float lastGrowl = -100f;
        bool holding;
        bool calm;
        float breathVolume = 1f;

        public bool Holding => holding;

        void Start()
        {
            breathSource.PlayLoop(AudioLibrary.MonsterBreath);
            if (breathSource != null) breathVolume = breathSource.volume;
        }

        void Update()
        {
            if (breathSource != null && !calm)
            {
                float target = holding ? 0f : breathVolume;
                breathSource.volume = Mathf.MoveTowards(breathSource.volume, target, Time.deltaTime * (holding ? 3f : 1.2f));
            }
            if (agent == null || stepSource == null) return;
            distance += agent.velocity.magnitude * Time.deltaTime;
            if (distance >= stepLength)
            {
                distance = 0f;
                stepSource.pitch = Random.Range(0.8f, 0.95f);
                stepSource.PlayClip(AudioLibrary.MonsterStep);
            }
        }

        public void Growl()
        {
            if (Time.time - lastGrowl < 4f || voiceSource == null) return;
            lastGrowl = Time.time;
            voiceSource.PlayClip(AudioLibrary.MonsterGrowl);
        }

        public void Attack()
        {
            if (voiceSource != null) voiceSource.PlayClip(AudioLibrary.MonsterAttack);
        }

        public void HoldBreath(bool hold)
        {
            if (holding == hold) return;
            holding = hold;
            if (!hold && voiceSource != null && !calm && AudioLibrary.MonsterBreath != null)
            {
                voiceSource.pitch = Random.Range(0.75f, 0.9f);
                voiceSource.PlayOneShot(AudioLibrary.MonsterBreath, 0.8f);
            }
        }

        public void Calm()
        {
            calm = true;
            if (breathSource != null) breathSource.Stop();
        }
    }
}

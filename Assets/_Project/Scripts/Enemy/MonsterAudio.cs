using UnityEngine;
using UnityEngine.AI;

namespace LastOrder
{
    /// <summary>
    /// Звуки Завсегдатая. Глазами его не видно, поэтому игрок ориентируется на слух:
    /// тяжёлые шаги, хриплое дыхание (3D-звук), рык, когда он что-то услышал.
    /// </summary>
    public class MonsterAudio : MonoBehaviour
    {
        [SerializeField] NavMeshAgent agent;
        [SerializeField] AudioSource stepSource;
        [SerializeField] AudioSource voiceSource;
        [SerializeField] AudioSource breathSource; // зацикленное дыхание
        [SerializeField] float stepLength = 0.9f;

        float distance;
        float lastGrowl = -100f;

        void Start()
        {
            if (breathSource != null)
            {
                breathSource.clip = AudioLibrary.MonsterBreath;
                breathSource.loop = true;
                breathSource.Play();
            }
        }

        void Update()
        {
            if (agent == null || stepSource == null) return;
            distance += agent.velocity.magnitude * Time.deltaTime;
            if (distance >= stepLength)
            {
                distance = 0f;
                stepSource.pitch = Random.Range(0.8f, 0.95f);
                stepSource.PlayOneShot(AudioLibrary.MonsterStep);
            }
        }

        public void Growl()
        {
            if (Time.time - lastGrowl < 4f || voiceSource == null) return;
            lastGrowl = Time.time;
            voiceSource.PlayOneShot(AudioLibrary.MonsterGrowl);
        }

        public void Attack()
        {
            if (voiceSource != null) voiceSource.PlayOneShot(AudioLibrary.MonsterAttack);
        }

        public void Calm()
        {
            if (breathSource != null) breathSource.Stop();
        }
    }
}

using UnityEngine;
using UnityEngine.AI;

namespace LastOrder
{
    public class Hallucinations : MonoBehaviour
    {
        static readonly string[] Words = { "ПЕЙ", "ЕЩЁ", "КАК ОБЫЧНО", "СЕРДЦЕ", "ЧЕТВЁРТЫЙ СТОЛИК", "ТВОЯ ОЧЕРЕДЬ" };

        [SerializeField] GameObject shadow;
        [SerializeField] float threshold = 55f;
        [SerializeField] float chancePerSecond = 0.12f;
        [SerializeField] float cooldown = 9f;
        [SerializeField] float lifetime = 2.6f;

        float readyAt;
        float hideAt;
        float nextWord;

        void Start()
        {
            if (shadow != null) shadow.SetActive(false);
            readyAt = Time.time + 20f;
        }

        void Update()
        {
            var director = LevelDirector.Instance;
            if (director == null || director.GameOver || director.Player == null) return;
            float caffeine = GameSession.Caffeine;

            if (shadow != null && shadow.activeSelf)
            {
                var cam = Camera.main;
                Vector3 head = shadow.transform.position + Vector3.up * 1.6f;
                bool looked = cam != null && Vector3.Dot(cam.transform.forward, (head - cam.transform.position).normalized) > 0.96f;
                if (looked || Time.time > hideAt)
                {
                    shadow.SetActive(false);
                    if (looked) Sfx.Play2D(ProceduralAudio.Get(AmbientKind.Sting), 0.35f, 1.3f);
                }
                return;
            }

            if (caffeine >= threshold + 15f && Time.time > nextWord)
            {
                nextWord = Time.time + Random.Range(6f, 14f);
                Hud.Instance?.Flash(Words[Random.Range(0, Words.Length)], 0.12f);
            }

            if (caffeine < threshold || Time.time < readyAt || SecurityTablet.IsOpen || DialogueBox.IsOpen) return;
            if (Random.value > chancePerSecond * Time.deltaTime) return;
            TrySpawn(director.Player);
        }

        void TrySpawn(PlayerController player)
        {
            if (shadow == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                Vector3 dir = Quaternion.Euler(0f, side * Random.Range(32f, 48f), 0f) * Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                Vector3 guess = player.transform.position + dir * Random.Range(5f, 9f);
                if (!NavMesh.SamplePosition(guess, out var hit, 1.5f, NavMesh.AllAreas)) continue;
                Vector3 eye = cam.transform.position;
                if (Physics.Linecast(eye, hit.position + Vector3.up * 1.5f, ~(1 << 9 | 1 << 6), QueryTriggerInteraction.Ignore)) continue;

                shadow.transform.position = hit.position;
                Vector3 look = player.transform.position - hit.position;
                look.y = 0f;
                shadow.transform.rotation = Quaternion.LookRotation(look);
                shadow.SetActive(true);
                hideAt = Time.time + lifetime;
                readyAt = Time.time + cooldown + Random.Range(0f, 8f);
                Sfx.PlayAt(ProceduralAudio.Get(AmbientKind.Whisper), hit.position, 0.6f, 0.7f);
                return;
            }
        }
    }
}

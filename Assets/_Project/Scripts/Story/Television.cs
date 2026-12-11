using System.Collections;
using UnityEngine;

namespace LastOrder
{
    public class Television : Interactable
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Renderer screen;
        [SerializeField] Light screenLight;
        [SerializeField] AudioSource source;
        [SerializeField] string flag = "tape_watched";
        [SerializeField] string journalTitle = "Видеокассета, 2015";
        [SerializeField] DialogueLine[] tape;
        [SerializeField] float noiseRadius = 6f;

        MaterialPropertyBlock block;
        bool on;
        bool playing;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            SetScreen(0f);
            if (screenLight != null) screenLight.enabled = false;
        }

        public void TurnOnStatic()
        {
            if (on) return;
            on = true;
            if (source != null)
            {
                source.clip = ProceduralAudio.Get(AmbientKind.TvStatic);
                source.loop = true;
                source.volume = 0.35f;
                source.Play();
            }
            if (screenLight != null) screenLight.enabled = true;
            NoiseSystem.Emit(transform.position, noiseRadius, false, NoiseKind.Object);
        }

        void Update()
        {
            if (!on) return;
            float flicker = playing ? 0.8f + Mathf.PerlinNoise(Time.time * 6f, 0f) * 0.4f : 0.4f + Random.value * 0.6f;
            SetScreen(flicker);
            if (screenLight != null) screenLight.intensity = flicker * 1.6f;
        }

        void SetScreen(float k)
        {
            if (screen == null) return;
            block.Clear();
            block.SetColor(EmissionId, new Color(0.55f, 0.65f, 0.8f) * (k * 2.5f));
            screen.SetPropertyBlock(block);
        }

        public override bool CanInteract(PlayerInteractor player) => !playing;

        public override string GetPrompt(PlayerInteractor player)
        {
            if (GameSession.Has(flag)) return "Пересмотреть кассету";
            return on ? "Посмотреть запись (кассета в видеомагнитофоне)" : "Включить старый телевизор";
        }

        public override void Interact(PlayerInteractor player) => StartCoroutine(Play());

        IEnumerator Play()
        {
            TurnOnStatic();
            playing = true;
            if (source != null) source.volume = 0.08f;
            yield return DialogueBox.Instance != null ? DialogueBox.Instance.PlayAndWait(tape) : null;
            if (source != null) source.volume = 0.35f;
            playing = false;

            if (!GameSession.Has(flag))
            {
                GameSession.Collected.Add(flag);
                var text = new System.Text.StringBuilder();
                foreach (var line in tape) text.Append(line.speaker).Append(": ").Append(line.text).Append("\n\n");
                if (GameSession.AddJournal(flag, journalTitle, text.ToString().TrimEnd()))
                    Hud.Instance?.ShowMessage("Запись добавлена в дневник (J)", 3f);
            }
        }
    }
}

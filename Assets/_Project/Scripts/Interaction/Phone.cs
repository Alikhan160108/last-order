using UnityEngine;

namespace LastOrder
{
    public class Phone : Interactable
    {
        enum State { Silent, Ringing, Missed, Done }

        [SerializeField] string flag = "phone_owner";
        [SerializeField] GameStage ringStage = GameStage.Act1;
        [SerializeField] string ringMessage = "На баре звонит телефон.\nОн тоже слышит звонок...";
        [SerializeField] float ringDelay = 20f;
        [SerializeField] float ringSeconds = 30f;
        [SerializeField] float noiseRadius = 12f;
        [SerializeField] AudioSource ringSource;
        [SerializeField] Light ledLight;
        [SerializeField] DialogueLine[] callLines;
        [SerializeField] DialogueLine[] voicemailLines;

        State state;
        float timer;
        float nextNoise;

        void Start()
        {
            state = GameSession.Has(flag) ? State.Done : State.Silent;
            if (ledLight != null) ledLight.enabled = false;
        }

        void Update()
        {
            if (state == State.Silent && GameSession.Stage == ringStage)
            {
                timer += Time.deltaTime;
                if (timer >= ringDelay) StartRinging();
            }
            else if (state == State.Ringing)
            {
                timer += Time.deltaTime;
                nextNoise -= Time.deltaTime;
                if (nextNoise <= 0f)
                {
                    nextNoise = 2f;
                    NoiseSystem.Emit(transform.position, noiseRadius, false, NoiseKind.Object);
                }
                if (ledLight != null) ledLight.enabled = (int)(Time.time * 3f) % 2 == 0;
                if (timer >= ringSeconds) StopRinging(State.Missed);
            }
        }

        void StartRinging()
        {
            state = State.Ringing;
            timer = 0f;
            nextNoise = 0f;
            if (ringSource != null) ringSource.PlayLoop(AudioLibrary.PhoneRing);
            Hud.Instance?.ShowMessage(ringMessage, 4f);
        }

        void StopRinging(State next)
        {
            state = next;
            if (ringSource != null) ringSource.Stop();
            if (ledLight != null) ledLight.enabled = next == State.Missed;
            if (next == State.Missed)
                Hud.Instance?.ShowMessage("Пропущенный звонок. На автоответчике новое сообщение.", 3f);
        }

        public override bool CanInteract(PlayerInteractor player) => state == State.Ringing || state == State.Missed;

        public override string GetPrompt(PlayerInteractor player) =>
            state == State.Ringing ? "Ответить на звонок" : "Прослушать автоответчик";

        public override void Interact(PlayerInteractor player)
        {
            var lines = state == State.Ringing ? callLines : voicemailLines;
            StopRinging(State.Done);
            GameSession.Collected.Add(flag);
            DialogueBox.Instance?.Play(lines);
        }
    }
}

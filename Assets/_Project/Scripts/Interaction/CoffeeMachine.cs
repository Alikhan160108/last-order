using System.Collections;
using UnityEngine;

namespace LastOrder
{
    public class CoffeeMachine : Interactable
    {
        enum State { Idle, Brewing, Ready }

        [SerializeField] float brewSeconds = 5f;
        [SerializeField] float brewNoiseRadius = 15f;
        [SerializeField] AudioSource machineSource;
        [SerializeField] GameObject cupInMachine;

        State state;
        float progress;

        void Start()
        {
            if (cupInMachine != null) cupInMachine.SetActive(false);
        }

        public override bool CanInteract(PlayerInteractor player) => state != State.Brewing && !GameSession.HasDrink;

        public override string GetPrompt(PlayerInteractor player)
        {
            if (state == State.Ready) return "Забрать «Последний заказ»";
            if (GameSession.Stage == GameStage.Night2)
                return NightTwo.PowerOn ? "Кофемашина. Сначала собери ингредиенты" : "Кофемашина. Нет электричества";
            if (GameSession.Stage != GameStage.Finale || GameSession.Pages < GameSession.TotalPages)
                return $"Кофемашина. Нужен полный рецепт ({GameSession.Pages}/{GameSession.TotalPages})";
            return "Сварить «Последний заказ» (громко!)";
        }

        public override void Interact(PlayerInteractor player)
        {
            if (state == State.Ready)
            {
                state = State.Idle;
                GameSession.HasDrink = true;
                if (cupInMachine != null) cupInMachine.SetActive(false);
                Hud.Instance?.ShowMessage("«Последний заказ» готов. Подай его Завсегдатаю.", 3f);
                return;
            }
            if (GameSession.Stage == GameStage.Finale && GameSession.Pages >= GameSession.TotalPages)
                StartCoroutine(Brew());
        }

        IEnumerator Brew()
        {
            state = State.Brewing;
            machineSource.PlayLoop(AudioLibrary.CoffeeMachine);

            progress = 0f;
            float nextNoise = 0f;
            while (progress < brewSeconds)
            {
                progress += Time.deltaTime;
                nextNoise -= Time.deltaTime;
                if (nextNoise <= 0f)
                {
                    nextNoise = 1f;
                    NoiseSystem.Emit(transform.position, brewNoiseRadius, false, NoiseKind.Object);
                }
                Hud.Instance?.ShowMessage($"Варится... {Mathf.RoundToInt(progress / brewSeconds * 100f)}%", 0.2f);
                yield return null;
            }

            if (machineSource != null) machineSource.Stop();
            Sfx.PlayAt(AudioLibrary.Pickup, transform.position, 1f);
            if (cupInMachine != null) cupInMachine.SetActive(true);
            state = State.Ready;
        }
    }
}

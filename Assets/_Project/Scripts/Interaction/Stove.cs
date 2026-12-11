using System.Collections;
using UnityEngine;

namespace LastOrder
{
    public class Stove : Interactable
    {
        [SerializeField] float cookSeconds = 6f;
        [SerializeField] float noiseRadius = 10f;
        [SerializeField] AudioSource source;
        [SerializeField] Light burner;
        [SerializeField] GameObject pan;

        bool cooking;

        public bool Cooking => cooking;

        void Start()
        {
            if (burner != null) burner.enabled = false;
            if (pan != null) pan.SetActive(GameSession.Has(NightTwo.Syrup));
        }

        public override bool CanInteract(PlayerInteractor player) =>
            GameSession.Stage == GameStage.Night2 && !cooking && !GameSession.Has(NightTwo.Syrup);

        public override string GetPrompt(PlayerInteractor player)
        {
            if (!NightTwo.PowerOn) return "Электроплита. Нет электричества";
            if (!GameSession.Has(NightTwo.Sugar)) return "Электроплита. Нужен сахар";
            return "Сварить сироп из жжёного сахара (шумно)";
        }

        public override void Interact(PlayerInteractor player)
        {
            if (!NightTwo.PowerOn)
            {
                Hud.Instance?.ShowMessage("Плита не греет. Сначала дай свет — щиток у входа.", 2.5f);
                return;
            }
            if (!GameSession.Has(NightTwo.Sugar))
            {
                Hud.Instance?.ShowMessage("Нужен сахар. Поищи на кухне.", 2f);
                return;
            }
            StartCoroutine(Cook());
        }

        IEnumerator Cook()
        {
            cooking = true;
            if (pan != null) pan.SetActive(true);
            if (burner != null) burner.enabled = true;
            if (source != null) source.PlayLoop(AudioLibrary.Water);
            float t = 0f;
            float nextNoise = 0f;
            while (t < cookSeconds)
            {
                t += Time.deltaTime;
                nextNoise -= Time.deltaTime;
                if (nextNoise <= 0f)
                {
                    nextNoise = 1.2f;
                    NoiseSystem.Emit(transform.position, noiseRadius, false, NoiseKind.Object);
                }
                if (burner != null) burner.intensity = 1.6f + Mathf.PerlinNoise(Time.time * 6f, 0f) * 0.8f;
                Hud.Instance?.ShowMessage($"Сахар темнеет... {Mathf.RoundToInt(t / cookSeconds * 100f)}%", 0.2f);
                yield return null;
            }
            if (source != null) source.Stop();
            if (burner != null) burner.enabled = false;
            Sfx.PlayAt(AudioLibrary.Pickup, transform.position, 0.8f);
            GameSession.Collected.Add(NightTwo.Syrup);
            cooking = false;
            Hud.Instance?.ShowMessage("Сироп из жжёного сахара готов. Пахнет горько — и почему-то домом.", 3f);
            LevelDirector.Instance?.OnNightTwoProgress();
        }
    }
}

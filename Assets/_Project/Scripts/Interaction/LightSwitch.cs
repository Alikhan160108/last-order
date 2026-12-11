using UnityEngine;

namespace LastOrder
{
    public class LightSwitch : Interactable
    {
        [SerializeField] Transform lever;

        static bool NightTwoMode => GameSession.Stage == GameStage.Night2;

        void Start()
        {
            if (lever != null && (GameSession.LightsOff && !NightTwo.PowerOn)) lever.localRotation = Quaternion.Euler(40f, 0f, 0f);
        }

        public override bool CanInteract(PlayerInteractor player) => NightTwoMode ? !NightTwo.PowerOn : !GameSession.LightsOff;

        public override string GetPrompt(PlayerInteractor player)
        {
            if (NightTwoMode)
                return GameSession.Fuses >= NightTwo.TotalFuses
                    ? "Вставить предохранители и дать свет (громко!)"
                    : $"Щиток. Гнёзда пустые: {GameSession.Fuses}/{NightTwo.TotalFuses}";
            return GameSession.RegisterClosed ? "Выключить свет" : "Щиток. Сначала закрой кассу";
        }

        public override void Interact(PlayerInteractor player)
        {
            if (NightTwoMode)
            {
                if (GameSession.Fuses < NightTwo.TotalFuses)
                {
                    Sfx.PlayAt(AudioLibrary.LightSwitch, transform.position, 0.6f);
                    Hud.Instance?.ShowMessage($"Не хватает предохранителей: {GameSession.Fuses}/{NightTwo.TotalFuses}.", 2.5f);
                    return;
                }
                if (lever != null) lever.localRotation = Quaternion.identity;
                Sfx.PlayAt(AudioLibrary.LightSwitch, transform.position, 1f);
                LevelDirector.Instance?.RestorePower(transform.position);
                return;
            }
            if (!GameSession.RegisterClosed)
            {
                Hud.Instance?.ShowMessage("Сначала закрой кассу на баре.", 2f);
                return;
            }
            GameSession.LightsOff = true;
            if (lever != null) lever.localRotation = Quaternion.Euler(40f, 0f, 0f);
            Sfx.PlayAt(AudioLibrary.LightSwitch, transform.position, 1f);
            LevelDirector.Instance?.OnPrologueStep();
        }
    }
}

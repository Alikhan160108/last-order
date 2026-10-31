using UnityEngine;

namespace LastOrder
{
    public class LightSwitch : Interactable
    {
        [SerializeField] Transform lever;

        public override bool CanInteract(PlayerInteractor player) => !GameSession.LightsOff;

        public override string GetPrompt(PlayerInteractor player) =>
            GameSession.RegisterClosed ? "Выключить свет" : "Щиток. Сначала закрой кассу";

        public override void Interact(PlayerInteractor player)
        {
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

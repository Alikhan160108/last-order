using UnityEngine;

namespace LastOrder
{
    /// <summary>Пролог, шаг 1: закрыть кассу. Ящик кассы задвигается.</summary>
    public class CashRegister : Interactable
    {
        [SerializeField] Transform drawer;
        [SerializeField] Vector3 closedOffset = new Vector3(0f, 0f, -0.18f);

        void Start()
        {
            if (GameSession.RegisterClosed) CloseDrawer();
        }

        public override bool CanInteract(PlayerInteractor player) =>
            GameSession.Stage == GameStage.Prologue && !GameSession.RegisterClosed;

        public override string GetPrompt(PlayerInteractor player) => "E — закрыть кассу";

        public override void Interact(PlayerInteractor player)
        {
            GameSession.RegisterClosed = true;
            CloseDrawer();
            Sfx.PlayAt(AudioLibrary.Register, transform.position, 0.9f);
            Hud.Instance?.ShowMessage("Касса закрыта. Осталось выключить свет.", 3f);
            LevelDirector.Instance?.OnPrologueStep();
        }

        void CloseDrawer()
        {
            if (drawer == null) return;
            drawer.localPosition += closedOffset;
            drawer = null; // чтобы не задвинуть дважды
        }
    }
}

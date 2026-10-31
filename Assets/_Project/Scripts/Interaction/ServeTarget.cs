namespace LastOrder
{
    public class ServeTarget : Interactable
    {
        public override bool CanInteract(PlayerInteractor player) =>
            GameSession.Stage == GameStage.Finale && GameSession.HasDrink;

        public override string GetPrompt(PlayerInteractor player) => "Подать «Последний заказ»";

        public override void Interact(PlayerInteractor player)
        {
            GameSession.HasDrink = false;
            LevelDirector.Instance?.Win();
        }
    }
}

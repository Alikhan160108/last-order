namespace LastOrder
{
    /// <summary>
    /// Висит на Завсегдатае. В финале, если у игрока есть напиток, по E его можно подать — это победа.
    /// Монстра не видно глазами, поэтому подсказка появляется, когда смотришь туда, где он стоит.
    /// </summary>
    public class ServeTarget : Interactable
    {
        public override bool CanInteract(PlayerInteractor player) =>
            GameSession.Stage == GameStage.Finale && GameSession.HasDrink;

        public override string GetPrompt(PlayerInteractor player) => "E — подать «Последний заказ»";

        public override void Interact(PlayerInteractor player)
        {
            GameSession.HasDrink = false;
            LevelDirector.Instance?.Win();
        }
    }
}

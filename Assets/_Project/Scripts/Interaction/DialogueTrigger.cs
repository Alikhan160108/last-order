using UnityEngine;

namespace LastOrder
{
    public class DialogueTrigger : Interactable
    {
        [SerializeField] string prompt = "Поговорить";
        [SerializeField] GameStage activeStage = GameStage.Prologue;
        [SerializeField] string flag;
        [SerializeField] DialogueLine[] lines;
        [SerializeField] DialogueLine[] repeatLines;

        public override bool CanInteract(PlayerInteractor player) =>
            GameSession.Stage == activeStage && (!GameSession.Has(flag) || repeatLines.Length > 0);

        public override string GetPrompt(PlayerInteractor player) => prompt;

        public override void Interact(PlayerInteractor player)
        {
            if (GameSession.Has(flag))
            {
                DialogueBox.Instance?.Play(repeatLines);
                return;
            }
            DialogueBox.Instance?.Play(lines, () =>
            {
                GameSession.Collected.Add(flag);
                LevelDirector.Instance?.OnStoryFlag(flag);
            });
        }
    }
}

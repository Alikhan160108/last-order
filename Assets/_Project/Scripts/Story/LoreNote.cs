using UnityEngine;

namespace LastOrder
{
    public class LoreNote : Interactable
    {
        [SerializeField] string id;
        [SerializeField] string prompt = "Прочитать";
        [SerializeField] string title;
        [TextArea(3, 10)]
        [SerializeField] string text;
        [SerializeField] GameStage minStage = GameStage.Prologue;

        public override bool CanInteract(PlayerInteractor player) => GameSession.Stage >= minStage;

        public override string GetPrompt(PlayerInteractor player) => prompt;

        public override void Interact(PlayerInteractor player)
        {
            Sfx.PlayAt(AudioLibrary.Page, transform.position, 0.7f);
            Hud.Instance?.ShowNote($"<b>{title}</b>\n\n{text}");
            if (GameSession.AddJournal(id, title, text))
                Hud.Instance?.ShowMessage("Запись добавлена в дневник (J)", 2.5f);
        }
    }
}

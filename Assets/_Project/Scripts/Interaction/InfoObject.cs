using UnityEngine;

namespace LastOrder
{
    public class InfoObject : Interactable
    {
        [SerializeField] string prompt = "Осмотреть";
        [TextArea(2, 4)]
        [SerializeField] string message = "...";
        [SerializeField] bool lockedDoorSound;

        public override string GetPrompt(PlayerInteractor player) => prompt;

        public override void Interact(PlayerInteractor player)
        {
            if (lockedDoorSound) Sfx.PlayAt(AudioLibrary.DoorLocked, transform.position, 1f);
            Hud.Instance?.ShowMessage(message, 3f);
        }
    }
}

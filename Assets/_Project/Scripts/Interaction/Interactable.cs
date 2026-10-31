using UnityEngine;

namespace LastOrder
{
    public abstract class Interactable : MonoBehaviour
    {
        public virtual bool CanInteract(PlayerInteractor player) => true;

        public abstract string GetPrompt(PlayerInteractor player);

        public abstract void Interact(PlayerInteractor player);
    }
}

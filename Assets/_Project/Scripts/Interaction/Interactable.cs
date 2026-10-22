using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Базовый класс для всего, с чем можно взаимодействовать по E:
    /// предметы, касса, выключатель, кофемашина, кофемолка, шкаф, двери.
    /// </summary>
    public abstract class Interactable : MonoBehaviour
    {
        /// <summary>Можно ли сейчас взаимодействовать (иначе подсказка не показывается).</summary>
        public virtual bool CanInteract(PlayerInteractor player) => true;

        /// <summary>Текст подсказки внизу экрана, например «E — закрыть кассу».</summary>
        public abstract string GetPrompt(PlayerInteractor player);

        public abstract void Interact(PlayerInteractor player);
    }
}

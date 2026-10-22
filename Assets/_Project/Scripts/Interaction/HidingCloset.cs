using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Шкаф-укрытие: E — залезть / вылезти. Внутри монстр не найдёт игрока,
    /// если только сердце не стучит слишком громко (кофеин от 60).
    /// Из шкафа можно смотреть камеры (Tab).
    /// </summary>
    public class HidingCloset : Interactable
    {
        [SerializeField] Transform insidePoint;  // позиция игрока внутри (смотрит наружу)
        [SerializeField] Transform exitPoint;    // куда выйти
        [SerializeField] AudioSource doorSource;
        [SerializeField] float doorNoiseRadius = 3f;

        PlayerInteractor occupant;

        public override string GetPrompt(PlayerInteractor player) =>
            occupant != null ? "E — вылезти из шкафа" : "E — спрятаться в шкаф";

        public override void Interact(PlayerInteractor player)
        {
            if (occupant == null) Enter(player);
            else Exit();
        }

        void Enter(PlayerInteractor player)
        {
            occupant = player;
            var controller = player.Controller;
            controller.Teleport(insidePoint.position, insidePoint.rotation);
            controller.SetLook(insidePoint.eulerAngles.y, 10f);
            controller.AddLock(this);
            controller.IsHidden = true;
            player.ForcedTarget = this;
            PlayDoor();
            Hud.Instance?.SetHidden(true);
        }

        void Exit()
        {
            var controller = occupant.Controller;
            controller.Teleport(exitPoint.position, exitPoint.rotation);
            controller.RemoveLock(this);
            controller.IsHidden = false;
            occupant.ForcedTarget = null;
            occupant = null;
            PlayDoor();
            Hud.Instance?.SetHidden(false);
        }

        void PlayDoor()
        {
            if (doorSource != null) doorSource.PlayOneShot(AudioLibrary.ClosetDoor);
            NoiseSystem.Emit(transform.position, doorNoiseRadius, true, NoiseKind.Object);
        }
    }
}

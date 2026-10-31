using UnityEngine;

namespace LastOrder
{
    public class HidingCloset : Interactable
    {
        [SerializeField] Transform insidePoint;
        [SerializeField] Transform exitPoint;
        [SerializeField] AudioSource doorSource;
        [SerializeField] float doorNoiseRadius = 3f;

        PlayerInteractor occupant;

        public override string GetPrompt(PlayerInteractor player) =>
            occupant != null ? "Вылезти из шкафа" : "Спрятаться в шкаф";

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
            if (doorSource != null) doorSource.PlayClip(AudioLibrary.ClosetDoor);
            NoiseSystem.Emit(transform.position, doorNoiseRadius, true, NoiseKind.Object);
        }
    }
}

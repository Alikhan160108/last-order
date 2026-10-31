using UnityEngine;
using UnityEngine.InputSystem;

namespace LastOrder
{
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] Camera playerCamera;
        [SerializeField] float range = 2.4f;
        [SerializeField] LayerMask mask = ~0;
        [SerializeField] float serveDistance = 2f;

        Interactable current;

        public PlayerController Controller { get; private set; }
        public Interactable ForcedTarget { get; set; }

        void Awake() => Controller = GetComponent<PlayerController>();

        void Update()
        {
            current = FindTarget();
            Hud.Instance?.SetPrompt(current != null ? current.GetPrompt(this) : null);

            if (current != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame && Time.frameCount != DialogueBox.ClosedFrame)
                current.Interact(this);
        }

        Interactable FindTarget()
        {
            if (PauseMenu.IsPaused || SecurityTablet.IsOpen || Controller.Health.IsDead) return null;
            if (ForcedTarget != null) return ForcedTarget;
            if (Controller.IsLocked) return null;

            var monster = MonsterAI.Active;
            if (GameSession.HasDrink && monster != null && Vector3.Distance(monster.transform.position, transform.position) < serveDistance)
            {
                var serve = monster.GetComponent<ServeTarget>();
                if (serve != null && serve.CanInteract(this)) return serve;
            }

            var ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, range, mask, QueryTriggerInteraction.Collide)) return null;

            var target = hit.collider.GetComponentInParent<Interactable>();
            return target != null && target.isActiveAndEnabled && target.CanInteract(this) ? target : null;
        }
    }
}

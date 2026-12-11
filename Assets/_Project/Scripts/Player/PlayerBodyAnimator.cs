using UnityEngine;

namespace LastOrder
{
    public class PlayerBodyAnimator : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int CrouchId = Animator.StringToHash("Crouch");

        [SerializeField] Animator animator;
        [SerializeField] PlayerController controller;
        [SerializeField] float damping = 0.1f;

        void Update()
        {
            if (animator == null || controller == null) return;
            animator.SetFloat(SpeedId, controller.PlanarSpeed, damping, Time.deltaTime);
            animator.SetBool(CrouchId, controller.IsCrouching);
        }
    }
}

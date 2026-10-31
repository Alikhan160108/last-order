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
        [SerializeField] Transform body;
        [SerializeField] float crouchHeight = 0.7f;

        Vector3 standScale;

        void Awake()
        {
            if (body != null) standScale = body.localScale;
        }

        void Update()
        {
            if (animator == null || controller == null) return;
            animator.SetFloat(SpeedId, controller.PlanarSpeed, damping, Time.deltaTime);
            animator.SetBool(CrouchId, controller.IsCrouching);
            if (body == null) return;
            var target = standScale;
            if (controller.IsCrouching) target.y *= crouchHeight;
            body.localScale = Vector3.MoveTowards(body.localScale, target, Time.deltaTime);
        }
    }
}

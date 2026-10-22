using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Скрипт 3D-анимаций Саши: передаёт в Animator скорость и присед.
    /// Тело игрок не видит от первого лица (слой PlayerBody), но оно видно на камерах наблюдения.
    /// Параметры Animator Controller: Speed (float, м/с), Crouch (bool).
    /// </summary>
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

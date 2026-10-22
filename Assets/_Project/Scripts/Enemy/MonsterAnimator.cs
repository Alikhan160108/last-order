using UnityEngine;
using UnityEngine.AI;

namespace LastOrder
{
    /// <summary>
    /// Скрипт 3D-анимаций Завсегдатая: ходьба (blend по скорости агента) и атака (триггер).
    /// Параметры Animator Controller: Speed (float, м/с), Attack (trigger).
    /// </summary>
    public class MonsterAnimator : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");

        [SerializeField] Animator animator;
        [SerializeField] NavMeshAgent agent;

        void Update()
        {
            if (animator == null || agent == null) return;
            animator.SetFloat(SpeedId, agent.velocity.magnitude, 0.1f, Time.deltaTime);
        }

        public void PlayAttack()
        {
            if (animator != null) animator.SetTrigger(AttackId);
        }

        public void Freeze()
        {
            if (animator != null) animator.SetFloat(SpeedId, 0f);
        }
    }
}

using UnityEngine;
using UnityEngine.AI;

namespace LastOrder
{
    public class MonsterAnimator : MonoBehaviour
    {
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int AttackId = Animator.StringToHash("Attack");
        static readonly int ServedId = Animator.StringToHash("Served");

        [SerializeField] Animator animator;
        [SerializeField] NavMeshAgent agent;

        bool frozen;

        void Update()
        {
            if (animator == null || agent == null || frozen) return;
            animator.SetFloat(SpeedId, agent.velocity.magnitude, 0.1f, Time.deltaTime);
        }

        public void PlayAttack()
        {
            if (animator != null) animator.SetTrigger(AttackId);
        }

        public void Freeze()
        {
            frozen = true;
            if (animator == null) return;
            animator.SetFloat(SpeedId, 0f);
            animator.SetTrigger(ServedId);
        }
    }
}

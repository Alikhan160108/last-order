using System.Collections;
using UnityEngine;

namespace LastOrder
{
    public class GuestActor : MonoBehaviour
    {
        [SerializeField] Animator animator;
        [SerializeField] Transform head;
        [SerializeField] float lookRange = 4.5f;
        [SerializeField] float maxYaw = 70f;

        float look;
        bool standing;
        Quaternion lookRotation = Quaternion.identity;

        Vector3 standPosition;
        bool hasStand;

        void Awake()
        {
            standPosition = transform.position;
            hasStand = true;
        }

        void OnEnable()
        {
            standing = false;
            if (!hasStand) Awake();
            transform.position = standPosition + SeatFit.For(this, transform.rotation);
            if (animator != null) animator.Play("Sit", 0, 1f);
        }

        public IEnumerator StandUp()
        {
            standing = true;
            if (animator != null) animator.CrossFade("StandUp", 0.15f, 0, 0f);
            StartCoroutine(SeatFit.Slide(transform, standPosition - transform.position, 1.2f));
            yield return new WaitForSeconds(1.4f);
        }

        void LateUpdate()
        {
            if (head == null || standing) return;
            var director = LevelDirector.Instance;
            var player = director != null ? director.Player : null;
            if (player == null) return;

            Vector3 eye = player.CameraPivot.position;
            Vector3 to = eye - head.position;
            float distance = to.magnitude;
            Vector3 local = transform.InverseTransformDirection(to.normalized);
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            bool wants = distance < lookRange && Mathf.Abs(yaw) < 120f;
            look = Mathf.MoveTowards(look, wants ? 1f : 0f, Time.deltaTime * 0.8f);

            float pitch = -Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg;
            var target = Quaternion.Euler(Mathf.Clamp(pitch, -20f, 25f), Mathf.Clamp(yaw, -maxYaw, maxYaw), 0f);
            lookRotation = Quaternion.Slerp(lookRotation, target, Time.deltaTime * 2.5f);

            Vector3 worldDir = transform.TransformDirection(lookRotation * Vector3.forward);
            var delta = Quaternion.FromToRotation(transform.forward, worldDir);
            head.rotation = Quaternion.Slerp(Quaternion.identity, delta, look) * head.rotation;
        }
    }
}

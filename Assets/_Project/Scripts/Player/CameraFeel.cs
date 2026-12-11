using UnityEngine;

namespace LastOrder
{
    public class CameraFeel : MonoBehaviour
    {
        [SerializeField] PlayerController controller;
        [SerializeField] PlayerHealth health;
        [SerializeField] float walkBob = 0.03f;
        [SerializeField] float runBob = 0.06f;
        [SerializeField] float crouchBob = 0.015f;

        Vector3 basePosition;
        float phase;
        float weight;
        float deathTime;
        float landKick;
        float roll;

        void Awake() => basePosition = transform.localPosition;

        void LateUpdate()
        {
            if (controller == null) return;
            float dt = Time.deltaTime;

            if (health != null && health.IsDead)
            {
                deathTime += dt;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(deathTime / 0.9f));
                float bounce = Mathf.Sin(Mathf.Clamp01((deathTime - 0.9f) / 0.25f) * Mathf.PI) * 0.06f;
                transform.localPosition = basePosition + new Vector3(0.15f * k, -1.3f * k + bounce, 0.25f * k);
                transform.localRotation = Quaternion.Euler(-15f * k, 10f * k, 78f * k);
                return;
            }

            bool moving = controller.PlanarSpeed > 0.25f && !controller.IsLocked;
            weight = Mathf.MoveTowards(weight, moving ? 1f : 0f, dt * 5f);
            float freq = controller.IsRunning ? 12f : controller.IsCrouching ? 5.5f : 8f;
            float amp = controller.IsRunning ? runBob : controller.IsCrouching ? crouchBob : walkBob;
            if (moving) phase += dt * freq;

            Vector3 bob = new Vector3(Mathf.Cos(phase * 0.5f) * amp * 0.6f, -Mathf.Abs(Mathf.Sin(phase * 0.5f)) * amp, 0f) * weight;

            float sinceHit = health != null ? Time.time - health.LastDamageTime : 99f;
            float hit = Mathf.Clamp01(1f - sinceHit / 0.45f);
            float fear = 0f;
            var monster = MonsterAI.Active;
            if (monster != null)
            {
                float d = Vector3.Distance(monster.transform.position, controller.transform.position);
                fear = Mathf.Clamp01(1f - d / 5f);
            }
            float caffeine = Mathf.Clamp01((GameSession.Caffeine - CaffeineSystem.HeartbeatThreshold) / 40f);

            float t = Time.time;
            Vector3 shake = new Vector3(Mathf.PerlinNoise(t * 25f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 25f) - 0.5f, 0f) * (hit * 0.12f + fear * 0.015f);
            float shakeRoll = (Mathf.PerlinNoise(t * 18f, 3f) - 0.5f) * (hit * 14f + fear * 2f);

            float strafe = 0f;
            if (!controller.IsLocked && UnityEngine.InputSystem.Keyboard.current != null)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb.aKey.isPressed) strafe += 1f;
                if (kb.dKey.isPressed) strafe -= 1f;
            }
            roll = Mathf.Lerp(roll, strafe * 1.6f + Mathf.Sin(t * 0.9f) * caffeine * 4f, dt * 6f);

            landKick = Mathf.MoveTowards(landKick, 0f, dt * 0.6f);
            transform.localPosition = basePosition + bob + shake + Vector3.down * landKick;
            transform.localRotation = Quaternion.Euler(shake.y * 40f, shake.x * 40f, roll + shakeRoll);
        }
    }
}

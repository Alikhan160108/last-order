using System.Collections.Generic;
using UnityEngine;

namespace LastOrder
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Скорость, м/с")]
        [SerializeField] float walkSpeed = 2.6f;
        [SerializeField] float runSpeed = 4.6f;
        [SerializeField] float caffeineRunSpeed = 6.2f;
        [SerializeField] float crouchSpeed = 1.3f;
        [SerializeField] float gravity = -20f;

        [Header("Рост и камера")]
        [SerializeField] Transform cameraPivot;
        [SerializeField] float standHeight = 1.75f;
        [SerializeField] float crouchHeight = 1.0f;
        [SerializeField] float mouseSensitivity = 0.1f;

        [Header("Шум шагов: радиус, на котором монстр слышит (м)")]
        [SerializeField] float walkNoise = 5f;
        [SerializeField] float runNoise = 12f;
        [SerializeField] float crouchNoise = 0f;
        [SerializeField] float stepLength = 0.75f;

        [Header("Звук шагов")]
        [SerializeField] AudioSource footstepSource;

        [Header("Выносливость: секунды бега и восстановления")]
        [SerializeField] float sprintSeconds = 6f;
        [SerializeField] float recoverSeconds = 5f;
        [SerializeField] float recoverDelay = 1.1f;

        CharacterController controller;
        float pitch;
        float verticalVelocity;
        float stepDistance;
        float noiseLevel;
        float stamina = 1f;
        float lastSprint = -10f;
        bool winded;
        float nextPantNoise;
        AudioSource breath;
        readonly HashSet<object> locks = new HashSet<object>();

        public bool IsCrouching { get; private set; }
        public bool IsRunning { get; private set; }
        public float Stamina01 => stamina;
        public bool IsWinded => winded;
        public Flashlight Flashlight { get; private set; }
        public bool IsHidden { get; set; }
        public float PlanarSpeed { get; private set; }
        public float NoiseLevel01 => Mathf.Clamp01(noiseLevel / runNoise);
        public bool IsLocked => locks.Count > 0 || PauseMenu.IsPaused;
        public Transform CameraPivot => cameraPivot;
        public CaffeineSystem Caffeine { get; private set; }
        public PlayerHealth Health { get; private set; }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            Caffeine = GetComponent<CaffeineSystem>();
            Health = GetComponent<PlayerHealth>();
            Flashlight = GetComponent<Flashlight>();
            if (Flashlight == null) Flashlight = gameObject.AddComponent<Flashlight>();
            breath = gameObject.AddComponent<AudioSource>();
            breath.clip = SynthClips.Panting;
            breath.loop = true;
            breath.spatialBlend = 0f;
            breath.volume = 0f;
            breath.playOnAwake = false;
        }

        public void ReportNoise(float radius) => noiseLevel = Mathf.Max(noiseLevel, radius);

        public void AddLock(object owner) => locks.Add(owner);
        public void RemoveLock(object owner) => locks.Remove(owner);

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            controller.enabled = true;
            pitch = 0f;
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.identity;
        }

        public void SetLook(float yaw, float newPitch)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            pitch = newPitch;
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Update()
        {
            noiseLevel = Mathf.MoveTowards(noiseLevel, 0f, runNoise * Time.deltaTime);
            UpdateBreath();
            if (IsLocked || !Controls.HasInput)
            {
                PlanarSpeed = 0f;
                IsRunning = false;
                RecoverStamina();
                return;
            }

            Look();
            Move();
            UpdateCameraHeight();
        }

        void Look()
        {
            Vector2 delta = Controls.Look * mouseSensitivity * (GameSettings.MouseScale / 0.1f);
            transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -80f, 80f);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Move()
        {
            Vector2 input = Controls.Move;

            if (Controls.CrouchPressed) IsCrouching = !IsCrouching;

            IsRunning = Controls.Run && input.y > 0.1f && !winded;
            if (IsRunning) IsCrouching = false;
            if (IsRunning) DrainStamina();
            else RecoverStamina();

            float speed = walkSpeed;
            if (IsCrouching) speed = crouchSpeed;
            else if (IsRunning) speed = Caffeine != null && Caffeine.SensesActive ? caffeineRunSpeed : runSpeed;

            Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;

            if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;
            move.y = verticalVelocity;

            Vector3 before = transform.position;
            controller.Move(move * Time.deltaTime);
            Vector3 delta = transform.position - before;
            delta.y = 0f;
            PlanarSpeed = delta.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);

            stepDistance += delta.magnitude;
            float currentStep = IsRunning ? stepLength * 1.4f : stepLength;
            if (stepDistance >= currentStep)
            {
                stepDistance = 0f;
                Footstep();
            }
        }

        public static float Drain(float stamina, float seconds, float dt, float scale) =>
            Mathf.Clamp01(stamina - dt * scale / Mathf.Max(seconds, 0.01f));

        void DrainStamina()
        {
            float scale = GameSettings.StaminaScale * (Caffeine != null && Caffeine.SensesActive ? 0.5f : 1f);
            stamina = Drain(stamina, sprintSeconds, Time.deltaTime, scale);
            lastSprint = Time.time;
            if (stamina <= 0f) winded = true;
        }

        void RecoverStamina()
        {
            if (Time.time - lastSprint < recoverDelay) return;
            stamina = Mathf.Clamp01(stamina + Time.deltaTime / Mathf.Max(recoverSeconds, 0.01f));
            if (winded && stamina >= 0.4f) winded = false;
        }

        void UpdateBreath()
        {
            if (breath == null || breath.clip == null) return;
            float target = winded ? 0.55f : stamina < 0.35f ? (0.35f - stamina) * 1.2f : 0f;
            breath.volume = Mathf.MoveTowards(breath.volume, PauseMenu.IsPaused ? 0f : target, Time.unscaledDeltaTime * 0.8f);
            if (breath.volume > 0.01f && !breath.isPlaying) breath.Play();
            else if (breath.volume <= 0.01f && breath.isPlaying) breath.Stop();
            if (winded && Time.time >= nextPantNoise)
            {
                nextPantNoise = Time.time + 1.5f;
                NoiseSystem.Emit(transform.position, 3f, true, NoiseKind.Footsteps);
            }
        }

        void Footstep()
        {
            float radius = IsCrouching ? crouchNoise : IsRunning ? runNoise : walkNoise;
            ReportNoise(radius);
            NoiseSystem.Emit(transform.position, radius, true, NoiseKind.Footsteps);

            if (footstepSource != null)
            {
                footstepSource.pitch = Random.Range(0.9f, 1.1f);
                float volume = IsCrouching ? 0.15f : IsRunning ? 0.9f : 0.45f;
                footstepSource.PlayClip(AudioLibrary.Footstep, volume);
            }
        }

        void UpdateCameraHeight()
        {
            float target = IsCrouching ? crouchHeight : standHeight;
            controller.height = Mathf.MoveTowards(controller.height, target, 4f * Time.deltaTime);
            controller.center = new Vector3(0f, controller.height / 2f, 0f);
            Vector3 p = cameraPivot.localPosition;
            p.y = controller.height - 0.12f;
            cameraPivot.localPosition = p;
        }
    }
}

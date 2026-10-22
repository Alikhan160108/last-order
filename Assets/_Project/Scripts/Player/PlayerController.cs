using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastOrder
{
    /// <summary>
    /// Бариста Саша: ходьба (WASD), бег (Shift, громко), присед (C, тихо), обзор мышью.
    /// Каждый шаг отправляет шум в NoiseSystem — так монстр узнаёт, где игрок.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Скорость, м/с")]
        [SerializeField] float walkSpeed = 2.6f;
        [SerializeField] float runSpeed = 4.6f;
        [SerializeField] float caffeineRunSpeed = 6.2f; // бег под кофеином (от 30)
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

        CharacterController controller;
        float pitch;
        float verticalVelocity;
        float stepDistance;
        float noiseLevel;
        readonly HashSet<object> locks = new HashSet<object>();

        public bool IsCrouching { get; private set; }
        public bool IsRunning { get; private set; }
        public bool IsHidden { get; set; }          // выставляет шкаф-укрытие
        public float PlanarSpeed { get; private set; }
        /// <summary>Текущая громкость игрока 0..1 — для индикатора шума в HUD.</summary>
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
        }

        /// <summary>Любая система (планшет, шкаф, смерть) может «заблокировать» управление.</summary>
        public void AddLock(object owner) => locks.Add(owner);
        public void RemoveLock(object owner) => locks.Remove(owner);

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            controller.enabled = false; // CharacterController нельзя двигать через transform, пока он включён
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            controller.enabled = true;
            pitch = 0f;
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.identity;
        }

        /// <summary>Повернуть взгляд (нужно шкафу, чтобы смотреть наружу).</summary>
        public void SetLook(float yaw, float newPitch)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            pitch = newPitch;
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Update()
        {
            noiseLevel = Mathf.MoveTowards(noiseLevel, 0f, runNoise * Time.deltaTime);
            if (IsLocked || Keyboard.current == null)
            {
                PlanarSpeed = 0f;
                IsRunning = false;
                return;
            }

            Look();
            Move();
            UpdateCameraHeight();
        }

        void Look()
        {
            if (Mouse.current == null) return;
            Vector2 delta = Mouse.current.delta.ReadValue() * mouseSensitivity;
            transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -80f, 80f);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void Move()
        {
            var kb = Keyboard.current;
            Vector2 input = Vector2.zero;
            if (kb.wKey.isPressed) input.y += 1f;
            if (kb.sKey.isPressed) input.y -= 1f;
            if (kb.dKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed) input.x -= 1f;
            input = Vector2.ClampMagnitude(input, 1f);

            if (kb.cKey.wasPressedThisFrame) IsCrouching = !IsCrouching;

            IsRunning = kb.leftShiftKey.isPressed && input.y > 0.1f;
            if (IsRunning) IsCrouching = false; // бег поднимает из приседа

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

        void Footstep()
        {
            float radius = IsCrouching ? crouchNoise : IsRunning ? runNoise : walkNoise;
            noiseLevel = Mathf.Max(noiseLevel, radius);
            NoiseSystem.Emit(transform.position, radius, true, NoiseKind.Footsteps);

            if (footstepSource != null)
            {
                footstepSource.pitch = Random.Range(0.9f, 1.1f);
                float volume = IsCrouching ? 0.15f : IsRunning ? 0.9f : 0.45f;
                footstepSource.PlayOneShot(AudioLibrary.Footstep, volume);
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

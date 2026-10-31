using UnityEngine;
using UnityEngine.InputSystem;

namespace LastOrder
{
    public class CaffeineSystem : MonoBehaviour
    {
        public const float SensesThreshold = 30f;
        public const float HeartbeatThreshold = 60f;
        public const float OverdoseLevel = 100f;

        [SerializeField] float perHandful = 35f;
        [SerializeField] float decayPerSecond = 1.2f;
        [SerializeField] float overdoseRecoverBelow = 85f;
        [SerializeField] float overdoseDamagePerSecond = 5f;
        [SerializeField] float eatNoiseRadius = 2f;
        [SerializeField] AudioSource mouthSource;

        PlayerController controller;
        PlayerHealth health;

        public float Level => GameSession.Caffeine;
        public float Normalized => GameSession.Caffeine / OverdoseLevel;
        public bool SensesActive => GameSession.Caffeine >= SensesThreshold;
        public bool HeartbeatAudible => GameSession.Caffeine >= HeartbeatThreshold;
        public bool Overdosed { get; private set; }

        public static bool GlobalSensesActive => GameSession.Caffeine >= SensesThreshold;

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            health = GetComponent<PlayerHealth>();
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame && !controller.IsLocked)
                EatBeans();

            GameSession.Caffeine = Mathf.Max(0f, GameSession.Caffeine - decayPerSecond * Time.deltaTime);

            if (GameSession.Caffeine >= OverdoseLevel - 0.01f) Overdosed = true;
            else if (GameSession.Caffeine < overdoseRecoverBelow) Overdosed = false;

            if (Overdosed && health != null)
                health.Damage(overdoseDamagePerSecond * Time.deltaTime, false);
        }

        public void EatBeans()
        {
            if (GameSession.Beans <= 0)
            {
                Hud.Instance?.ShowMessage("Зёрен нет. Ищи пакеты «Чёрной арабики».", 2f);
                return;
            }
            GameSession.Beans--;
            GameSession.BeansEaten++;
            GameSession.Caffeine = Mathf.Min(OverdoseLevel, GameSession.Caffeine + perHandful);
            if (mouthSource != null) mouthSource.PlayClip(AudioLibrary.EatBeans);
            NoiseSystem.Emit(transform.position, eatNoiseRadius, true, NoiseKind.Object);

            if (GameSession.Caffeine >= OverdoseLevel - 0.01f)
                Hud.Instance?.ShowMessage("ПЕРЕДОЗИРОВКА! Сердце сейчас выпрыгнет.", 3f);
            else if (GameSession.BeansEaten == GameSession.AddictionLevel - 3)
                Hud.Instance?.ShowMessage("Руки дрожат. Хочется ещё горсть.", 3f);
            else if (GameSession.BeansEaten == GameSession.AddictionLevel - 1)
                Hud.Instance?.ShowMessage("Ты уже не помнишь вкус обычного кофе.", 3f);
            else if (GameSession.BeansEaten >= GameSession.AddictionLevel)
                Hud.Instance?.ShowMessage("Четвёртый столик ждёт тебя.", 3f);
            else if (HeartbeatAudible)
                Hud.Instance?.ShowMessage("Сердце колотится... Его слышно.", 2.5f);
        }
    }
}

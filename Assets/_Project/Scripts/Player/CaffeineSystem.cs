using UnityEngine;
using UnityEngine.InputSystem;

namespace LastOrder
{
    /// <summary>
    /// Дополнительная механика — кофеин (шкала 0..100).
    /// Q — съесть горсть зёрен (+35).
    ///  от 30  — подсветка скрытых предметов и быстрый бег;
    ///  от 60  — сердце стучит так громко, что монстр его слышит (см. Heartbeat);
    ///  100    — передозировка: −5 здоровья в секунду, пока уровень не упадёт ниже 85.
    /// </summary>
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

        /// <summary>Для объектов без ссылки на игрока (подсветка предметов, зрение в темноте).</summary>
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
            GameSession.Caffeine = Mathf.Min(OverdoseLevel, GameSession.Caffeine + perHandful);
            if (mouthSource != null) mouthSource.PlayOneShot(AudioLibrary.EatBeans);
            NoiseSystem.Emit(transform.position, eatNoiseRadius, true, NoiseKind.Object);

            if (GameSession.Caffeine >= OverdoseLevel - 0.01f)
                Hud.Instance?.ShowMessage("ПЕРЕДОЗИРОВКА! Сердце сейчас выпрыгнет.", 3f);
            else if (HeartbeatAudible)
                Hud.Instance?.ShowMessage("Сердце колотится... Его слышно.", 2.5f);
        }
    }
}

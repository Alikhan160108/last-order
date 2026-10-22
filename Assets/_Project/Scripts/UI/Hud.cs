using UnityEngine;
using UnityEngine.UI;

namespace LastOrder
{
    /// <summary>
    /// Игровой интерфейс: здоровье, шкала кофеина (отметки 30/60/100), шум, страницы,
    /// зёрна, ключ, задание, подсказка взаимодействия, сообщения и записки.
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        [Header("Шкалы (ширину задаёт anchorMax.x)")]
        [SerializeField] RectTransform healthFill;
        [SerializeField] RectTransform caffeineFill;
        [SerializeField] Image caffeineFillImage;
        [SerializeField] RectTransform noiseFill;

        [Header("Тексты")]
        [SerializeField] Text objectiveText;
        [SerializeField] Text promptText;
        [SerializeField] Text messageText;
        [SerializeField] Text pagesText;
        [SerializeField] Text beansText;
        [SerializeField] Text keyText;
        [SerializeField] Text heartText;

        [Header("Панели")]
        [SerializeField] GameObject hudRoot;
        [SerializeField] GameObject crosshair;
        [SerializeField] GameObject notePanel;
        [SerializeField] Text noteText;
        [SerializeField] Image damageFlash;
        [SerializeField] GameObject hiddenOverlay;

        static readonly Color Amber = new Color(1f, 0.62f, 0.15f);
        static readonly Color Danger = new Color(0.9f, 0.15f, 0.1f);

        float messageUntil;
        float noteUntil;

        void Awake()
        {
            Instance = this;
            notePanel.SetActive(false);
            hiddenOverlay.SetActive(false);
            messageText.text = "";
            promptText.text = "";
        }

        public void ShowMessage(string text, float seconds)
        {
            messageText.text = text;
            messageUntil = Time.time + seconds;
        }

        public void ShowNote(string text)
        {
            noteText.text = text;
            notePanel.SetActive(true);
            noteUntil = Time.time + 6f;
        }

        public void SetPrompt(string text) => promptText.text = text ?? "";

        public void SetHidden(bool hidden) => hiddenOverlay.SetActive(hidden);

        void Update()
        {
            var director = LevelDirector.Instance;
            var player = director != null ? director.Player : null;

            hudRoot.SetActive(!SecurityTablet.IsOpen && !EndScreen.IsShown);
            crosshair.SetActive(!SecurityTablet.IsOpen);

            if (Time.time > messageUntil) messageText.text = "";
            if (notePanel.activeSelf && Time.time > noteUntil) notePanel.SetActive(false);
            if (director != null) objectiveText.text = director.CurrentObjective();

            SetFill(healthFill, GameSession.Health / GameSession.MaxHealth);
            float caffeine01 = GameSession.Caffeine / CaffeineSystem.OverdoseLevel;
            SetFill(caffeineFill, caffeine01);
            caffeineFillImage.color = GameSession.Caffeine >= CaffeineSystem.HeartbeatThreshold ? Danger : Amber;

            pagesText.text = $"Страницы: {GameSession.Pages}/{GameSession.TotalPages}";
            beansText.text = $"Зёрна: {GameSession.Beans}  [Q]";
            keyText.text = GameSession.HasBasementKey ? "Ключ от подвала" : "";
            if (GameSession.HasDrink) keyText.text = "«Последний заказ» в руках";

            if (player == null) return;
            SetFill(noiseFill, player.NoiseLevel01);

            // Пульсирующая надпись, когда монстр слышит сердце.
            var heart = player.GetComponent<Heartbeat>();
            bool audible = heart != null && heart.AudibleToMonster;
            heartText.enabled = audible;
            if (audible)
            {
                heartText.text = player.Caffeine.Overdosed ? "ПЕРЕДОЗИРОВКА" : "СЕРДЦЕ СЛЫШНО";
                heartText.transform.localScale = Vector3.one * (1f + heart.Pulse * 0.15f);
            }

            float sinceHit = Time.time - player.Health.LastDamageTime;
            float lowHealth = GameSession.Health < 35f ? 0.15f + 0.1f * Mathf.Sin(Time.time * 4f) : 0f;
            damageFlash.color = new Color(0.6f, 0f, 0f, Mathf.Max(Mathf.Clamp01(0.6f - sinceHit), lowHealth));
        }

        static void SetFill(RectTransform fill, float value)
        {
            if (fill == null) return;
            Vector2 max = fill.anchorMax;
            max.x = Mathf.Clamp01(value);
            fill.anchorMax = max;
        }
    }
}

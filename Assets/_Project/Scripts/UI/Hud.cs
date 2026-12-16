using UnityEngine;
using UnityEngine.UI;

namespace LastOrder
{
    public class Hud : MonoBehaviour
    {
        public static Hud Instance { get; private set; }

        [Header("Шкалы (ширину задаёт anchorMax.x)")]
        [SerializeField] RectTransform healthFill;
        [SerializeField] RectTransform caffeineFill;
        [SerializeField] Image caffeineFillImage;
        [SerializeField] RectTransform noiseFill;
        [SerializeField] RectTransform staminaFill;
        [SerializeField] Image staminaFillImage;

        [Header("Тексты")]
        [SerializeField] Text objectiveText;
        [SerializeField] Text promptText;
        [SerializeField] Text messageText;
        [SerializeField] Text pagesText;
        [SerializeField] Text beansText;
        [SerializeField] Text keyText;
        [SerializeField] Text heartText;
        [SerializeField] Text batteryText;

        [Header("Панели")]
        [SerializeField] GameObject hudRoot;
        [SerializeField] GameObject crosshair;
        [SerializeField] GameObject notePanel;
        [SerializeField] Text noteText;
        [SerializeField] Image damageFlash;
        [SerializeField] GameObject hiddenOverlay;
        [SerializeField] Text flashText;
        [SerializeField] Text journalHint;

        static readonly Color Amber = new Color(1f, 0.62f, 0.15f);
        static readonly Color Danger = new Color(0.9f, 0.15f, 0.1f);

        float messageUntil;
        float noteUntil;
        float flashUntil;
        Heartbeat heart;

        void Awake()
        {
            Instance = this;
            notePanel.SetActive(false);
            hiddenOverlay.SetActive(false);
            messageText.text = "";
            promptText.text = "";
            if (flashText != null) flashText.enabled = false;
        }

        public void Flash(string text, float seconds)
        {
            if (flashText == null) return;
            flashText.text = Loc.T(text);
            flashText.enabled = true;
            flashText.rectTransform.anchoredPosition = new Vector2(Random.Range(-500f, 500f), Random.Range(-250f, 250f));
            flashUntil = Time.unscaledTime + seconds;
        }

        public void ShowMessage(string text, float seconds)
        {
            messageText.text = Loc.T(text);
            messageUntil = Time.time + seconds;
        }

        public void ShowNote(string text)
        {
            text = Loc.T(text);
            noteText.text = text;
            notePanel.SetActive(true);
            FitNote();
            noteUntil = Time.time + 4f + text.Length / 30f;
        }

        public void HideNote()
        {
            notePanel.SetActive(false);
            noteUntil = 0f;
        }

        public bool NoteFits => noteText.preferredHeight + 30f <= ((RectTransform)notePanel.transform).sizeDelta.y;

        public static float NoteHeight(float textHeight) => Mathf.Clamp(textHeight + 80f, 440f, 960f);

        void FitNote()
        {
            var textRect = noteText.rectTransform;
            noteText.fontSize = 28;
            for (int i = 0; i < 6 && noteText.preferredHeight > 880f; i++) noteText.fontSize -= 2;
            float h = noteText.preferredHeight;
            textRect.sizeDelta = new Vector2(textRect.sizeDelta.x, h + 10f);
            var panel = (RectTransform)notePanel.transform;
            float panelHeight = NoteHeight(h);
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, panelHeight);
            panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, Mathf.Min(90f, 500f - panelHeight * 0.5f));
            var glow = panel.Find("Glow") as RectTransform;
            if (glow != null) glow.sizeDelta = panel.sizeDelta + new Vector2(40f, 40f);
        }

        public void SetPrompt(string text) =>
            promptText.text = string.IsNullOrEmpty(text) ? "" : $"<color=#ffb347>[{Controls.Hint("E", "A")}]</color>  {Loc.T(text)}";

        public void SetHidden(bool hidden) => hiddenOverlay.SetActive(hidden);

        void Update()
        {
            var director = LevelDirector.Instance;
            var player = director != null ? director.Player : null;

            hudRoot.SetActive(!PauseMenu.IsPaused && !SecurityTablet.IsOpen && !EndScreen.IsShown && !EndingCinematic.IsPlaying && !DialogueBox.IsOpen && !JournalUI.IsOpen);
            crosshair.SetActive(!SecurityTablet.IsOpen);
            if (flashText != null && flashText.enabled && Time.unscaledTime > flashUntil) flashText.enabled = false;
            if (journalHint != null)
            {
                string key = Controls.Hint("J", "↑");
                journalHint.text = GameSession.UnreadJournal > 0 ? Loc.T($"{key} — дневник (+{GameSession.UnreadJournal})") : GameSession.Journal.Count > 0 ? Loc.T($"{key} — дневник") : "";
            }

            if (Time.time > messageUntil) messageText.text = "";
            if (notePanel.activeSelf && Time.time > noteUntil) notePanel.SetActive(false);
            if (director != null) objectiveText.text = Loc.T(director.CurrentObjective());

            SetFill(healthFill, GameSession.Health / GameSession.MaxHealth);
            float caffeine01 = GameSession.Caffeine / CaffeineSystem.OverdoseLevel;
            SetFill(caffeineFill, caffeine01);
            caffeineFillImage.color = GameSession.Caffeine >= CaffeineSystem.HeartbeatThreshold ? Danger : Amber;

            pagesText.text = Loc.T($"Страницы: {GameSession.Pages}/{GameSession.TotalPages}   Этикетки: {GameSession.Labels}/{GameSession.TotalLabels}");
            beansText.text = Loc.T($"Зёрна: {GameSession.Beans}");
            keyText.text = GameSession.HasDrink ? Loc.T("«Последний заказ» в руках") : GameSession.HasBasementKey ? Loc.T("Ключ от подвала") : "";

            if (player == null) return;
            SetFill(noiseFill, player.NoiseLevel01);
            SetFill(staminaFill, player.Stamina01);
            if (staminaFillImage != null) staminaFillImage.color = player.IsWinded ? Danger : new Color(0.62f, 0.78f, 0.9f);
            if (batteryText != null)
            {
                var light = player.Flashlight;
                string state = light != null && light.IsOn ? " · " + Loc.T("вкл") : "";
                batteryText.text = Flashlight.Owned
                    ? $"{Controls.Hint("F", "X")} — {Loc.T("фонарик")} {Mathf.RoundToInt(Flashlight.Battery * 100f)}%{state}"
                    : "";
                batteryText.color = Flashlight.Battery < Flashlight.LowBattery ? Danger : new Color(0.75f, 0.72f, 0.66f);
            }

            if (heart == null) heart = player.GetComponent<Heartbeat>();
            bool audible = heart != null && heart.AudibleToMonster;
            heartText.enabled = audible;
            if (audible)
            {
                heartText.text = Loc.T(player.Caffeine.Overdosed ? "ПЕРЕДОЗИРОВКА" : "СЕРДЦЕ СЛЫШНО");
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

using UnityEngine;
using UnityEngine.UI;

namespace LastOrder
{
    /// <summary>Экраны победы и поражения. При победе показывает промокод на настоящий напиток.</summary>
    public class EndScreen : MonoBehaviour
    {
        public static EndScreen Instance { get; private set; }
        public static bool IsShown { get; private set; }

        [SerializeField] GameObject root;
        [SerializeField] Image background;
        [SerializeField] Text title;
        [SerializeField] Text body;
        [SerializeField] GameObject retryButton;

        void Awake()
        {
            Instance = this;
            IsShown = false;
            root.SetActive(false);
        }

        void OnDestroy() => IsShown = false;

        public void ShowWin(string promoCode)
        {
            Show(new Color(0.08f, 0.06f, 0.04f, 0.95f), "ПОСЛЕДНИЙ ЗАКАЗ ПОДАН",
                "Завсегдатай допил свой напиток и уснул за любимым столиком.\n" +
                "Двери кофейни открылись. Смена закончена.\n\n" +
                $"Твой промокод на настоящий напиток:\n<b><size=56>{promoCode}</size></b>\n\nПокажи его бариста.",
                false);
        }

        public void ShowLose(string reason)
        {
            Show(new Color(0.12f, 0f, 0f, 0.92f), "СМЕНА ОКОНЧЕНА",
                reason + "\n\nЗдоровье упало до нуля.", true);
        }

        void Show(Color color, string header, string text, bool canRetry)
        {
            IsShown = true;
            root.SetActive(true);
            background.color = color;
            title.text = header;
            body.text = text;
            retryButton.SetActive(canRetry);
            if (SecurityTablet.IsOpen) SecurityTablet.Instance.Close();
        }

        public void Retry() => LevelDirector.Instance.Retry();
        public void ToMainMenu() => LevelDirector.Instance.ToMainMenu();
    }
}

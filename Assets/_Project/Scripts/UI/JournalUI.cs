using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastOrder
{
    public class JournalUI : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public static JournalUI Instance { get; private set; }
        public static int ClosedFrame { get; private set; } = -1;

        [SerializeField] GameObject root;
        [SerializeField] Text titleText;
        [SerializeField] Text bodyText;
        [SerializeField] Text counterText;
        [SerializeField] AudioSource uiSource;

        int index;

        void Awake()
        {
            Instance = this;
            IsOpen = false;
            root.SetActive(false);
        }

        void OnDestroy() => IsOpen = false;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (!IsOpen)
            {
                if (kb.jKey.wasPressedThisFrame && CanOpen()) Open();
                return;
            }

            if (kb.jKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Turn(1);
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Turn(-1);
        }

        static bool CanOpen()
        {
            var director = LevelDirector.Instance;
            return director != null && !director.GameOver && !PauseMenu.IsPaused && !DialogueBox.IsOpen && !SecurityTablet.IsOpen && !KeypadUI.IsOpen && !IntroScreen.IsPlaying;
        }

        public void Open()
        {
            IsOpen = true;
            root.SetActive(true);
            Time.timeScale = 0f;
            LevelDirector.Instance?.Player?.AddLock(this);
            index = Mathf.Max(0, GameSession.Journal.Count - 1);
            GameSession.UnreadJournal = 0;
            Show();
            if (uiSource != null) uiSource.PlayClip(AudioLibrary.Page, 0.6f);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ClosedFrame = Time.frameCount;
            root.SetActive(false);
            Time.timeScale = 1f;
            LevelDirector.Instance?.Player?.RemoveLock(this);
        }

        public void Next() => Turn(1);
        public void Previous() => Turn(-1);

        void Turn(int step)
        {
            int count = GameSession.Journal.Count;
            if (count == 0) return;
            index = (index + step + count) % count;
            Show();
            if (uiSource != null) uiSource.PlayClip(AudioLibrary.Page, 0.4f);
        }

        void Show()
        {
            var entries = GameSession.Journal;
            if (entries.Count == 0)
            {
                titleText.text = "Дневник пуст";
                bodyText.text = "Сюда попадают страницы рецепта, этикетки, записки и всё, что ты найдёшь этой ночью.";
                counterText.text = "";
                return;
            }
            var e = entries[index];
            titleText.text = e.title;
            bodyText.text = e.text;
            counterText.text = $"{index + 1} / {entries.Count}     A / D — листать     J — закрыть";
        }
    }
}

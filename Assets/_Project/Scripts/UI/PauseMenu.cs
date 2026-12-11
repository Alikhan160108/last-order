using UnityEngine;
using UnityEngine.InputSystem;

namespace LastOrder
{
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }

        [SerializeField] GameObject pauseRoot;
        [SerializeField] GameObject mainPanel;
        [SerializeField] GameObject settingsPanel;
        [SerializeField] GameObject controlsPanel;
        [SerializeField] AudioSource uiSource;

        void Awake()
        {
            IsPaused = false;
            pauseRoot.SetActive(false);
            uiSource.ignoreListenerPause = true;
        }

        public void OpenJournal()
        {
            Resume();
            JournalUI.Instance?.Open();
        }

        void OnDestroy()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
            if (EndScreen.IsShown || EndingCinematic.IsPlaying || JournalUI.IsOpen || JournalUI.ClosedFrame == Time.frameCount) return;
            if (KeypadUI.IsOpen || KeypadUI.ClosedFrame == Time.frameCount || IntroScreen.IsPlaying) return;

            if (SecurityTablet.IsOpen) { SecurityTablet.Instance.Close(); return; }
            if (IsPaused && !mainPanel.activeSelf) ShowMain();
            else if (IsPaused) Resume();
            else Pause();
        }

        public void Pause()
        {
            IsPaused = true;
            pauseRoot.SetActive(true);
            ShowMain();
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        public void Resume()
        {
            IsPaused = false;
            pauseRoot.SetActive(false);
            Time.timeScale = DialogueBox.IsOpen ? 0f : 1f;
            AudioListener.pause = false;
        }

        public void ShowMain() => ShowPanel(mainPanel);

        public void ShowSettings() => ShowPanel(settingsPanel);

        public void ShowControls() => ShowPanel(controlsPanel);

        void ShowPanel(GameObject panel)
        {
            uiSource.PlayClip(AudioLibrary.UiClick);
            mainPanel.SetActive(panel == mainPanel);
            settingsPanel.SetActive(panel == settingsPanel);
            controlsPanel.SetActive(panel == controlsPanel);
        }

        public void ToMainMenu()
        {
            Resume();
            LevelDirector.Instance.ToMainMenu();
        }

        public void Quit()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }
}

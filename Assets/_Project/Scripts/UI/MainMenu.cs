using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastOrder
{
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] GameObject mainPanel;
        [SerializeField] GameObject creditsPanel;
        [SerializeField] GameObject settingsPanel;
        [SerializeField] Text creditsText;
        [SerializeField] TextAsset creditsFile;
        [SerializeField] Text endingsText;
        [SerializeField] AudioSource uiSource;
        [SerializeField] IntroScreen intro;
        [SerializeField] GameObject continueButton;

        bool starting;

        void Start()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (creditsFile != null) creditsText.text = creditsFile.text;
            if (endingsText != null) endingsText.text = EndingsSummary();
            if (continueButton != null) continueButton.SetActive(GameSession.HasSave);
            ShowMain();
        }

        static string EndingsSummary()
        {
            int found = 0;
            foreach (Ending e in System.Enum.GetValues(typeof(Ending)))
                if (PlayerPrefs.GetInt("ending_" + (int)e, 0) == 1) found++;
            return $"Открыто концовок: {found}/3";
        }

        public void StartGame()
        {
            if (starting) return;
            starting = true;
            Click();
            GameSession.NewGame();
            mainPanel.SetActive(false);
            if (intro != null) intro.Play(() => SceneManager.LoadScene(Scenes.Cafe));
            else SceneManager.LoadScene(Scenes.Cafe);
        }

        public void ContinueGame()
        {
            if (starting) return;
            if (!GameSession.LoadSaved(out string scene))
            {
                StartGame();
                return;
            }
            starting = true;
            Click();
            SceneManager.LoadScene(scene);
        }

        public void ShowCredits()
        {
            Click();
            mainPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            creditsPanel.SetActive(true);
        }

        public void ShowSettings()
        {
            Click();
            mainPanel.SetActive(false);
            settingsPanel.SetActive(true);
        }

        public void ShowMain()
        {
            mainPanel.SetActive(true);
            creditsPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }

        public void BackToMain()
        {
            Click();
            ShowMain();
        }

        public void Quit()
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        void Click()
        {
            if (uiSource != null) uiSource.PlayClip(AudioLibrary.UiClick);
        }
    }
}

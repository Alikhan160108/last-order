using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastOrder
{
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] GameObject mainPanel;
        [SerializeField] GameObject creditsPanel;
        [SerializeField] Text creditsText;
        [SerializeField] TextAsset creditsFile;
        [SerializeField] Text endingsText;
        [SerializeField] AudioSource uiSource;

        void Start()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (creditsFile != null) creditsText.text = creditsFile.text;
            if (endingsText != null) endingsText.text = EndingsSummary();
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
            Click();
            GameSession.NewGame();
            SceneManager.LoadScene(Scenes.Cafe);
        }

        public void ShowCredits()
        {
            Click();
            mainPanel.SetActive(false);
            creditsPanel.SetActive(true);
        }

        public void ShowMain()
        {
            mainPanel.SetActive(true);
            creditsPanel.SetActive(false);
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

using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LastOrder
{
    /// <summary>Главное меню: Начать / Титры / Выход. Текст титров берётся из Credits.txt.</summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] GameObject mainPanel;
        [SerializeField] GameObject creditsPanel;
        [SerializeField] Text creditsText;
        [SerializeField] TextAsset creditsFile;
        [SerializeField] AudioSource uiSource;

        void Start()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (creditsFile != null) creditsText.text = creditsFile.text;
            ShowMain();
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
            if (uiSource != null) uiSource.PlayOneShot(AudioLibrary.UiClick);
        }
    }
}

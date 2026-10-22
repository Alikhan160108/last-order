using UnityEngine;
using UnityEngine.InputSystem;

namespace LastOrder
{
    /// <summary>Меню паузы (Esc): Продолжить / Главное меню / Выход. Останавливает время и звук.</summary>
    public class PauseMenu : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }

        [SerializeField] GameObject pauseRoot;

        void Awake()
        {
            IsPaused = false;
            pauseRoot.SetActive(false);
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
            if (EndScreen.IsShown) return;

            if (SecurityTablet.IsOpen) { SecurityTablet.Instance.Close(); return; } // Esc сначала закрывает планшет
            if (IsPaused) Resume();
            else Pause();
        }

        public void Pause()
        {
            IsPaused = true;
            pauseRoot.SetActive(true);
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        public void Resume()
        {
            IsPaused = false;
            pauseRoot.SetActive(false);
            Time.timeScale = 1f;
            AudioListener.pause = false;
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

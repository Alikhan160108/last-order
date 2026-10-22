using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastOrder
{
    /// <summary>
    /// Планшет с камерами наблюдения (Tab). Только на нём виден монстр.
    /// Пока планшет открыт, Саша не может двигаться — он беззащитен.
    /// Камеры 1–6 висят в зале, 7–9 в подвале; камеры другой сцены показывают «НЕТ СИГНАЛА».
    /// </summary>
    public class SecurityTablet : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public static SecurityTablet Instance { get; private set; }

        [SerializeField] GameObject tabletRoot;
        [SerializeField] RawImage feed;
        [SerializeField] GameObject noSignal;
        [SerializeField] Text cameraLabel;
        [SerializeField] Text timeLabel;
        [SerializeField] Text recLabel;
        [SerializeField] Image[] cameraButtons = new Image[9];
        [SerializeField] AudioSource uiSource;

        static int lastSelected = 1;
        RenderTexture feedTexture;
        SecurityCamera liveCamera;
        int selected;

        void Awake()
        {
            Instance = this;
            IsOpen = false;
            tabletRoot.SetActive(false);
            // Размер под высоту экрана: Render Scale (эффект PS1) уменьшит его сам, а пиксели 320×240 рисует шейдер.
            int height = Mathf.Max(480, Screen.height);
            feedTexture = new RenderTexture(height * 4 / 3, height, 16) { filterMode = FilterMode.Point, name = "CCTV Feed" };
            feed.texture = feedTexture;
        }

        void OnDestroy()
        {
            IsOpen = false;
            if (feedTexture != null) feedTexture.Release();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.tabKey.wasPressedThisFrame) Toggle();
            if (!IsOpen) return;

            // Esc обрабатывает PauseMenu: сначала закрывает планшет, потом ставит паузу.
            for (int i = 0; i < 9; i++)
                if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame)
                    SelectCamera(i + 1);
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) SelectCamera(selected % 9 + 1);
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) SelectCamera((selected + 7) % 9 + 1);

            timeLabel.text = GameSession.ClockText();
            recLabel.enabled = (int)(Time.unscaledTime * 2f) % 2 == 0;
        }

        void Toggle()
        {
            if (IsOpen) { Close(); return; }
            var director = LevelDirector.Instance;
            if (PauseMenu.IsPaused || director == null || director.GameOver) return;
            Open();
        }

        public void Open()
        {
            IsOpen = true;
            tabletRoot.SetActive(true);
            LevelDirector.Instance.Player.AddLock(this);
            if (uiSource != null) uiSource.PlayOneShot(AudioLibrary.TabletOpen);
            SelectCamera(FindCamera(lastSelected) != null ? lastSelected : FirstCameraInScene());
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            tabletRoot.SetActive(false);
            if (liveCamera != null) liveCamera.SetLive(null, false);
            liveCamera = null;
            var director = LevelDirector.Instance;
            if (director != null) director.Player.RemoveLock(this);
        }

        /// <summary>Вызывается клавишами 1–9 и кнопками на планшете.</summary>
        public void SelectCamera(int number)
        {
            if (!IsOpen) return;
            if (liveCamera != null) liveCamera.SetLive(null, false);

            selected = number;
            lastSelected = number;
            liveCamera = FindCamera(number);
            if (liveCamera != null) liveCamera.SetLive(feedTexture, true);

            noSignal.SetActive(liveCamera == null);
            feed.enabled = liveCamera != null;
            cameraLabel.text = $"CAM {number:00} · {SecurityCamera.RoomName(number)}";
            if (uiSource != null) uiSource.PlayOneShot(AudioLibrary.TabletSwitch, 0.6f);

            for (int i = 0; i < cameraButtons.Length; i++)
            {
                if (cameraButtons[i] == null) continue;
                bool here = FindCamera(i + 1) != null;
                cameraButtons[i].color = i + 1 == number ? new Color(0.55f, 0.75f, 0.5f)
                    : here ? new Color(0.2f, 0.28f, 0.2f) : new Color(0.12f, 0.12f, 0.12f);
            }
        }

        static SecurityCamera FindCamera(int number)
        {
            foreach (var cam in SecurityCamera.All)
                if (cam.Number == number) return cam;
            return null;
        }

        static int FirstCameraInScene()
        {
            int best = 1;
            int min = int.MaxValue;
            foreach (var cam in SecurityCamera.All)
                if (cam.Number < min) { min = cam.Number; best = cam.Number; }
            return best;
        }
    }
}

using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastOrder
{
    public class KeypadUI : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public static KeypadUI Instance { get; private set; }
        public static int ClosedFrame { get; private set; } = -1;

        [SerializeField] GameObject root;
        [SerializeField] Text display;
        [SerializeField] Text status;
        [SerializeField] AudioSource uiSource;

        static readonly Color Idle = new Color(0.55f, 1f, 0.6f);
        static readonly Color Wrong = new Color(1f, 0.3f, 0.25f);

        CodeSafe safe;
        string entered = "";
        bool busy;

        public string Entered => entered;

        void Awake()
        {
            Instance = this;
            IsOpen = false;
            root.SetActive(false);
        }

        void OnDestroy() => IsOpen = false;

        public static string Append(string current, int digit, int length) =>
            current.Length >= length || digit < 0 || digit > 9 ? current : current + digit;

        public static string Format(string current, int length)
        {
            var chars = new char[length * 2 - 1];
            for (int i = 0; i < length; i++)
            {
                chars[i * 2] = i < current.Length ? current[i] : '_';
                if (i < length - 1) chars[i * 2 + 1] = ' ';
            }
            return new string(chars);
        }

        public void Open(CodeSafe target)
        {
            if (IsOpen || target == null) return;
            safe = target;
            IsOpen = true;
            entered = "";
            busy = false;
            root.SetActive(true);
            status.text = "Код из четырёх цифр · Enter — открыть · Esc — отойти";
            Refresh(Idle);
            LevelDirector.Instance?.Player?.AddLock(this);
            Click();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            ClosedFrame = Time.frameCount;
            StopAllCoroutines();
            root.SetActive(false);
            LevelDirector.Instance?.Player?.RemoveLock(this);
        }

        public void Press(int digit)
        {
            if (!IsOpen || busy) return;
            entered = Append(entered, digit, safe.CodeLength);
            Refresh(Idle);
            Click();
        }

        public void Clear()
        {
            if (!IsOpen || busy) return;
            entered = "";
            Refresh(Idle);
            Click();
        }

        public void Backspace()
        {
            if (!IsOpen || busy || entered.Length == 0) return;
            entered = entered.Substring(0, entered.Length - 1);
            Refresh(Idle);
        }

        public void Submit()
        {
            if (!IsOpen || busy) return;
            if (entered.Length < safe.CodeLength)
            {
                status.text = "Не хватает цифр";
                return;
            }
            StartCoroutine(safe.TryCode(entered) ? Accept() : Reject());
        }

        IEnumerator Accept()
        {
            busy = true;
            display.text = "ОТКРЫТО";
            display.color = Idle;
            status.text = "Щелчок. Дверца поддалась.";
            Click();
            yield return new WaitForSeconds(0.9f);
            Close();
        }

        IEnumerator Reject()
        {
            busy = true;
            display.text = "НЕВЕРНО";
            display.color = Wrong;
            status.text = "Замок громко пищит. Его могли услышать.";
            yield return new WaitForSeconds(0.8f);
            entered = "";
            busy = false;
            Refresh(Idle);
        }

        void Update()
        {
            if (!IsOpen) return;
            if (LevelDirector.Instance != null && (LevelDirector.Instance.GameOver || LevelDirector.Instance.Player.Health.IsDead))
            {
                Close();
                return;
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            for (int i = 0; i <= 9; i++)
                if (kb[Key.Digit0 + i].wasPressedThisFrame || kb[Key.Numpad0 + i].wasPressedThisFrame)
                    Press(i);
            if (kb.backspaceKey.wasPressedThisFrame) Backspace();
            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Submit();
        }

        void Refresh(Color color)
        {
            display.text = Format(entered, safe != null ? safe.CodeLength : 4);
            display.color = color;
        }

        void Click()
        {
            if (uiSource != null) uiSource.PlayClip(AudioLibrary.UiClick, 0.7f);
        }
    }
}

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastOrder
{
    [Serializable]
    public struct DialogueLine
    {
        public string speaker;
        [TextArea(2, 4)] public string text;

        public DialogueLine(string speaker, string text)
        {
            this.speaker = speaker;
            this.text = text;
        }
    }

    public class DialogueBox : MonoBehaviour
    {
        public static DialogueBox Instance { get; private set; }
        public static bool IsOpen { get; private set; }
        public static int ClosedFrame { get; private set; } = -1;

        [SerializeField] GameObject root;
        [SerializeField] Text speakerText;
        [SerializeField] Text bodyText;
        [SerializeField] GameObject continueHint;
        [SerializeField] float charsPerSecond = 45f;

        DialogueLine[] lines;
        Action onDone;
        int index;
        float shownChars;
        int openedFrame;

        void Awake()
        {
            Instance = this;
            IsOpen = false;
            root.SetActive(false);
        }

        void OnDestroy() => IsOpen = false;

        public void Play(DialogueLine[] dialogue, Action whenDone = null)
        {
            if (dialogue == null || dialogue.Length == 0) { whenDone?.Invoke(); return; }
            if (SecurityTablet.IsOpen) SecurityTablet.Instance.Close();
            lines = dialogue;
            onDone = whenDone;
            index = 0;
            shownChars = 0f;
            openedFrame = Time.frameCount;
            IsOpen = true;
            Time.timeScale = 0f;
            root.SetActive(true);
            LevelDirector.Instance?.Player?.AddLock(this);
            Show();
        }

        public IEnumerator PlayAndWait(DialogueLine[] dialogue)
        {
            bool done = false;
            Play(dialogue, () => done = true);
            while (!done) yield return null;
        }

        void Update()
        {
            if (!IsOpen || PauseMenu.IsPaused) return;

            var line = lines[index];
            shownChars = Mathf.Min(line.text.Length, shownChars + charsPerSecond * Time.unscaledDeltaTime);
            bodyText.text = line.text.Substring(0, (int)shownChars);
            continueHint.SetActive(shownChars >= line.text.Length);

            if (Time.frameCount != openedFrame && PressedNext()) Advance();
        }

        static bool PressedNext()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            return (kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
                   || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }

        public void Advance()
        {
            if (!IsOpen) return;
            if (shownChars < lines[index].text.Length)
            {
                shownChars = lines[index].text.Length;
                return;
            }
            index++;
            if (index < lines.Length) { Show(); return; }
            Close();
        }

        void Show()
        {
            shownChars = 0f;
            speakerText.text = lines[index].speaker;
            bodyText.text = "";
        }

        void Close()
        {
            IsOpen = false;
            ClosedFrame = Time.frameCount;
            Time.timeScale = 1f;
            root.SetActive(false);
            LevelDirector.Instance?.Player?.RemoveLock(this);
            var callback = onDone;
            onDone = null;
            callback?.Invoke();
        }
    }
}

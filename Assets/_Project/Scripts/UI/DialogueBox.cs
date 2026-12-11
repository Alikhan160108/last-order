using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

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
        AudioSource voice;
        string voiceKey;
        int lettersSinceVoice;
        float voiceReady;
        int lastClip = -1;

        void Awake()
        {
            Instance = this;
            IsOpen = false;
            root.SetActive(false);
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            voice.loop = false;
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
            int before = (int)shownChars;
            shownChars = Mathf.Min(line.text.Length, shownChars + charsPerSecond * Time.unscaledDeltaTime);
            for (int i = before; i < (int)shownChars; i++) Voice(line, i);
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
            voiceKey = Voices.KeyFor(lines[index].speaker);
            lettersSinceVoice = int.MaxValue / 2;
            voiceReady = 0f;
        }

        void Voice(DialogueLine line, int i)
        {
            if (voiceKey == null || voice == null) return;
            char c = line.text[i];
            float pause = Voices.PauseAfter(c);
            if (pause > 0f)
            {
                voiceReady = Time.unscaledTime + pause;
                lettersSinceVoice = int.MaxValue / 2;
                return;
            }
            if (!char.IsLetter(c)) return;
            lettersSinceVoice++;
            if (lettersSinceVoice < Voices.CharsPerSyllable(voiceKey) || Time.unscaledTime < voiceReady) return;
            var clips = Voices.Clips(voiceKey);
            if (clips.Length == 0) return;
            int pick = Random.Range(0, clips.Length);
            if (pick == lastClip && clips.Length > 1) pick = (pick + 1) % clips.Length;
            lastClip = pick;
            voice.pitch = Random.Range(0.96f, 1.05f);
            voice.PlayOneShot(clips[pick], Voices.Volume(voiceKey));
            lettersSinceVoice = 0;
            Voices.Raise(line.speaker, clips[pick].length);
        }

        void Close()
        {
            IsOpen = false;
            ClosedFrame = Time.frameCount;
            Time.timeScale = 1f;
            root.SetActive(false);
            if (voice != null) voice.Stop();
            LevelDirector.Instance?.Player?.RemoveLock(this);
            var callback = onDone;
            onDone = null;
            callback?.Invoke();
        }
    }
}

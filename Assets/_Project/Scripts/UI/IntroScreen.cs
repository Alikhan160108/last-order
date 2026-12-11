using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LastOrder
{
    public class IntroScreen : MonoBehaviour
    {
        [SerializeField] GameObject root;
        [SerializeField] CanvasGroup group;
        [SerializeField] Text body;
        [SerializeField] Text hint;
        [SerializeField] float charsPerSecond = 38f;

        bool skipAll;

        void Awake() => root.SetActive(false);

        public static bool IsPlaying { get; private set; }

        public void Play(Action done) => Play(Story.Intro, done);

        public void Play(string[] cards, Action done) => StartCoroutine(Run(cards, done));

        void OnDestroy() => IsPlaying = false;

        public void Skip() => skipAll = true;

        IEnumerator Run(string[] cards, Action done)
        {
            root.SetActive(true);
            IsPlaying = true;
            skipAll = false;
            if (group != null) group.alpha = 0f;
            foreach (var card in cards)
            {
                yield return Fade(0f, 1f, 0.5f);
                body.text = "";
                hint.text = "";
                float shown = 0f;
                while (shown < card.Length && !skipAll)
                {
                    if (Pressed()) { shown = card.Length; break; }
                    shown += charsPerSecond * Time.unscaledDeltaTime;
                    body.text = card.Substring(0, Mathf.Min(card.Length, (int)shown));
                    yield return null;
                }
                body.text = card;
                if (skipAll) break;
                hint.text = "Пробел — дальше · Esc — пропустить";
                yield return null;
                while (!Pressed() && !skipAll) yield return null;
                if (skipAll) break;
            }
            yield return Fade(1f, 0f, 0.4f);
            root.SetActive(false);
            IsPlaying = false;
            done?.Invoke();
        }

        bool Pressed()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { skipAll = true; return true; }
            return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
                   || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }

        IEnumerator Fade(float from, float to, float seconds)
        {
            if (group == null) yield break;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            group.alpha = to;
        }
    }
}

using UnityEngine;
using UnityEngine.UI;

namespace LastOrder
{
    public class CinemaOverlay : MonoBehaviour
    {
        public static CinemaOverlay Instance { get; private set; }

        [SerializeField] GameObject root;
        [SerializeField] RectTransform topBar;
        [SerializeField] RectTransform bottomBar;
        [SerializeField] Image fade;
        [SerializeField] Text caption;
        [SerializeField] CanvasGroup captionGroup;
        [SerializeField] GameObject skipHint;
        [SerializeField] float barHeight = 130f;

        float bars, barsTarget;
        float fadeAlpha, fadeTarget, fadeSpeed = 1f;
        float captionAlpha, captionTarget;

        public float FadeAlpha => fadeAlpha;

        void Awake()
        {
            Instance = this;
            root.SetActive(false);
        }

        public void Begin()
        {
            root.SetActive(true);
            bars = barsTarget = 0f;
            captionAlpha = captionTarget = 0f;
            caption.text = "";
            Apply();
        }

        public void End()
        {
            barsTarget = 0f;
            captionTarget = 0f;
            if (skipHint != null) skipHint.SetActive(false);
        }

        public void Bars(bool on) => barsTarget = on ? 1f : 0f;

        public void ShowSkip(bool on)
        {
            if (skipHint != null) skipHint.SetActive(on);
        }

        public void FadeTo(float alpha, float seconds, Color color)
        {
            fade.color = new Color(color.r, color.g, color.b, fadeAlpha);
            fadeTarget = alpha;
            fadeSpeed = seconds <= 0f ? 1000f : Mathf.Abs(alpha - fadeAlpha) / seconds;
            if (seconds <= 0f) fadeAlpha = alpha;
        }

        public void FadeTo(float alpha, float seconds) => FadeTo(alpha, seconds, fade.color);

        public void Caption(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                captionTarget = 0f;
                return;
            }
            caption.text = text;
            captionAlpha = 0f;
            captionTarget = 1f;
        }

        void Update()
        {
            if (!root.activeSelf) return;
            float dt = Time.unscaledDeltaTime;
            bars = Mathf.MoveTowards(bars, barsTarget, dt * 0.8f);
            fadeAlpha = Mathf.MoveTowards(fadeAlpha, fadeTarget, dt * fadeSpeed);
            captionAlpha = Mathf.MoveTowards(captionAlpha, captionTarget, dt * 1.2f);
            Apply();
        }

        void Apply()
        {
            float h = barHeight * Mathf.SmoothStep(0f, 1f, bars);
            topBar.sizeDelta = new Vector2(0f, h);
            bottomBar.sizeDelta = new Vector2(0f, h);
            var c = fade.color;
            c.a = fadeAlpha;
            fade.color = c;
            fade.enabled = fadeAlpha > 0.001f;
            captionGroup.alpha = captionAlpha;
        }
    }
}

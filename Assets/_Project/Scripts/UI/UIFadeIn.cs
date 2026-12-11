using UnityEngine;

namespace LastOrder
{
    [RequireComponent(typeof(CanvasGroup))]
    public class UIFadeIn : MonoBehaviour
    {
        [SerializeField] float seconds = 0.35f;
        [SerializeField] Vector2 offset = new Vector2(0f, -24f);

        CanvasGroup group;
        RectTransform rect;
        Vector2 basePos;
        float t;
        bool ready;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            rect = (RectTransform)transform;
            basePos = rect.anchoredPosition;
            ready = true;
        }

        void OnEnable()
        {
            if (!ready) Awake();
            t = 0f;
            Apply();
        }

        void OnDisable()
        {
            if (ready) rect.anchoredPosition = basePos;
        }

        void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / seconds);
            Apply();
        }

        void Apply()
        {
            float k = 1f - Mathf.Pow(1f - t, 3f);
            group.alpha = k;
            rect.anchoredPosition = basePos + offset * (1f - k);
        }
    }
}

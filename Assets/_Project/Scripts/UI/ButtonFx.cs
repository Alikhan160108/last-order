using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastOrder
{
    public class ButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] Image background;
        [SerializeField] Text label;
        [SerializeField] RectTransform accent;
        [SerializeField] Color normalFill = new Color(0.09f, 0.075f, 0.065f, 0.78f);
        [SerializeField] Color hoverFill = new Color(0.26f, 0.15f, 0.07f, 0.95f);
        [SerializeField] Color normalText = new Color(0.88f, 0.85f, 0.79f);
        [SerializeField] Color hoverText = new Color(1f, 0.78f, 0.45f);
        [SerializeField] float shift = 10f;

        float hover, target, press;
        Vector2 labelBase;
        Vector3 baseScale;

        void Awake()
        {
            if (label != null) labelBase = label.rectTransform.anchoredPosition;
            baseScale = transform.localScale;
            Apply();
        }

        void OnDisable()
        {
            hover = target = press = 0f;
            Apply();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            target = 1f;
            Sfx.Play2D(AudioLibrary.UiClick, 0.08f, 1.8f);
        }

        public void OnPointerExit(PointerEventData e) { target = 0f; press = 0f; }
        public void OnPointerDown(PointerEventData e) => press = 1f;
        public void OnPointerUp(PointerEventData e) => press = 0f;

        void Update()
        {
            hover = Mathf.MoveTowards(hover, target, Time.unscaledDeltaTime * 6f);
            Apply();
        }

        void Apply()
        {
            float k = Mathf.SmoothStep(0f, 1f, hover);
            if (background != null) background.color = Color.Lerp(normalFill, hoverFill, k);
            if (label != null)
            {
                label.color = Color.Lerp(normalText, hoverText, k);
                label.rectTransform.anchoredPosition = labelBase + new Vector2(shift * k, 0f);
            }
            if (accent != null) accent.localScale = new Vector3(1f, k, 1f);
            transform.localScale = baseScale * (1f - press * 0.03f);
        }
    }
}

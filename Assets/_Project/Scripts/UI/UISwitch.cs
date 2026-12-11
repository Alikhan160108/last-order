using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastOrder
{
    public class UISwitch : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] Image track;
        [SerializeField] RectTransform knob;
        [SerializeField] Text valueText;
        [SerializeField] Color offColor = new Color(0.2f, 0.18f, 0.17f, 1f);
        [SerializeField] Color onColor = new Color(0.85f, 0.5f, 0.14f, 1f);
        [SerializeField] float travel = 26f;

        public event Action<bool> Changed;
        public bool Value { get; private set; }

        float shown;

        public void Set(bool value, bool instant)
        {
            Value = value;
            if (instant) shown = value ? 1f : 0f;
            Apply();
        }

        public void OnPointerClick(PointerEventData e)
        {
            Value = !Value;
            Changed?.Invoke(Value);
        }

        void Update()
        {
            float target = Value ? 1f : 0f;
            if (Mathf.Approximately(shown, target)) return;
            shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 7f);
            Apply();
        }

        void Apply()
        {
            float k = Mathf.SmoothStep(0f, 1f, shown);
            if (track != null) track.color = Color.Lerp(offColor, onColor, k);
            if (knob != null) knob.anchoredPosition = new Vector2(Mathf.Lerp(-travel, travel, k), 0f);
            if (valueText != null) valueText.text = Value ? "вкл" : "выкл";
        }
    }
}

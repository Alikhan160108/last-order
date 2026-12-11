using System.Collections;
using UnityEngine;

namespace LastOrder
{
    public class SeatFit : MonoBehaviour
    {
        public const float MarkAhead = 0.1f;

        [SerializeField] float forward;
        [SerializeField] float up;

        public float Forward => forward;
        public float Up => up;

        public Vector3 Offset(Quaternion facing, float ahead = MarkAhead) => facing * new Vector3(0f, up, forward - ahead);

        public static Vector3 For(Component c, Quaternion facing, float ahead = MarkAhead)
        {
            var fit = c != null ? c.GetComponentInParent<SeatFit>() : null;
            return fit != null ? fit.Offset(facing, ahead) : Vector3.zero;
        }

        public static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));

        public static IEnumerator Slide(Transform t, Vector3 delta, float seconds, System.Func<bool> skip = null)
        {
            Vector3 start = t.position;
            for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / Mathf.Max(seconds, 0.01f))
            {
                if (t == null) yield break;
                if (skip != null && skip()) break;
                t.position = start + delta * Ease(k);
                yield return null;
            }
            if (t != null) t.position = start + delta;
        }
    }
}

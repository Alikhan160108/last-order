using UnityEngine;

namespace LastOrder
{
    [DefaultExecutionOrder(100)]
    public class FaceRig : MonoBehaviour
    {
        [SerializeField] Transform head;
        [SerializeField] Transform[] eyes = new Transform[0];
        [SerializeField] Transform[] lids = new Transform[0];
        [SerializeField] bool blind;
        [SerializeField] float openAngle = 64f;
        [SerializeField] float maxGaze = 26f;
        [SerializeField] float noticeAngle = 55f;
        [SerializeField] float noticeDistance = 7f;

        Quaternion[] eyeRest;
        Quaternion[] lidRest;
        Vector3[] gaze;
        Quaternion saccade = Quaternion.identity;
        Quaternion saccadeTarget = Quaternion.identity;
        float nextSaccade;
        float nextBlink;
        float blinkStart = -1f;
        bool blinkQueued;
        float nextSearch;
        Transform target;

        public float Closed { get; private set; }
        public bool HasTarget => target != null;
        public int EyeCount => eyes.Length;
        public int LidCount => lids.Length;

        void Awake()
        {
            eyeRest = new Quaternion[eyes.Length];
            gaze = new Vector3[eyes.Length];
            for (int i = 0; i < eyes.Length; i++) eyeRest[i] = eyes[i].localRotation;
            lidRest = new Quaternion[lids.Length];
            for (int i = 0; i < lids.Length; i++) lidRest[i] = lids[i].localRotation;
            nextBlink = Time.unscaledTime + Random.Range(0.5f, 3f);
        }

        void OnEnable()
        {
            if (gaze == null || head == null) return;
            for (int i = 0; i < eyes.Length; i++) gaze[i] = head.rotation * eyeRest[i] * Vector3.forward;
        }

        public void Blink()
        {
            if (blinkStart >= 0f) blinkQueued = true;
            else nextBlink = Time.unscaledTime;
        }

        public static float BlinkCurve(float phase)
        {
            if (phase <= 0f || phase >= 1f) return 0f;
            if (phase < 0.28f) return Mathf.SmoothStep(0f, 1f, phase / 0.28f);
            if (phase < 0.5f) return 1f;
            return Mathf.SmoothStep(1f, 0f, (phase - 0.5f) / 0.5f);
        }

        public static Vector3 ClampGaze(Vector3 forward, Vector3 wanted, float noticeAngle, float maxAngle)
        {
            if (wanted.sqrMagnitude < 1e-6f || Vector3.Angle(forward, wanted) > noticeAngle) return forward;
            return Vector3.RotateTowards(forward, wanted.normalized, maxAngle * Mathf.Deg2Rad, 0f);
        }

        void LateUpdate()
        {
            if (head == null) return;
            float now = Time.unscaledTime;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            if (lids.Length > 0)
            {
                if (blinkStart < 0f && now >= nextBlink) blinkStart = now;
                float close = 0f;
                if (blinkStart >= 0f)
                {
                    float phase = (now - blinkStart) / 0.24f;
                    close = BlinkCurve(phase);
                    if (phase >= 1f)
                    {
                        blinkStart = -1f;
                        nextBlink = blinkQueued ? now : now + (Random.value < 0.18f ? 0.22f : Random.Range(2.2f, 5.5f));
                        blinkQueued = false;
                    }
                }
                Closed = close;
                for (int i = 0; i < lids.Length; i++)
                    lids[i].localRotation = lidRest[i] * Quaternion.Euler(-openAngle * (1f - close), 0f, 0f);
            }

            if (now >= nextSearch)
            {
                nextSearch = now + 0.5f;
                target = blind ? null : FindViewer();
            }

            if (now >= nextSaccade)
            {
                float a = blind ? 9f : 2.5f;
                saccadeTarget = Quaternion.Euler(Random.Range(-a, a) * 0.6f, Random.Range(-a, a), 0f);
                nextSaccade = now + (blind ? Random.Range(0.05f, 0.5f) : Random.Range(0.4f, 1.8f));
            }
            saccade = Quaternion.Slerp(saccade, saccadeTarget, 1f - Mathf.Exp(-dt * 40f));

            float follow = 1f - Mathf.Exp(-dt * 22f);
            for (int i = 0; i < eyes.Length; i++)
            {
                var rest = head.rotation * eyeRest[i];
                Vector3 forward = rest * Vector3.forward;
                Vector3 wanted = forward;
                if (target != null)
                {
                    Vector3 to = target.position - eyes[i].position;
                    if (to.magnitude < noticeDistance) wanted = ClampGaze(forward, to, noticeAngle, maxGaze);
                }
                wanted = rest * saccade * Quaternion.Inverse(rest) * wanted;
                gaze[i] = gaze[i].sqrMagnitude < 0.5f ? wanted : Vector3.Slerp(gaze[i], wanted, follow);
                eyes[i].rotation = Quaternion.LookRotation(gaze[i], rest * Vector3.up);
            }
        }

        static Transform FindViewer()
        {
            Camera best = null;
            foreach (var c in Camera.allCameras)
                if (c.targetTexture == null && (best == null || c.depth > best.depth)) best = c;
            return best != null ? best.transform : null;
        }
    }
}

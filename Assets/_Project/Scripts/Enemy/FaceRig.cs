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
        [SerializeField] SkinnedMeshRenderer face;
        [SerializeField] string[] voices = new string[0];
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
        int blinkL = -1, blinkR = -1, jaw = -1, wide = -1, round = -1;
        float mouth, mouthTarget, wideAmount, wideTarget, roundAmount, roundTarget, syllableEnd;

        public float Closed { get; private set; }
        public bool HasTarget => target != null;
        public int EyeCount => eyes.Length;
        public int LidCount => lids.Length > 0 ? lids.Length : HasShape("BlinkL") ? 2 : 0;
        public float Mouth => mouth;
        public bool CanTalk => HasShape("JawOpen");

        bool HasShape(string name) => face != null && face.sharedMesh != null && face.sharedMesh.GetBlendShapeIndex(name) >= 0;

        void Awake()
        {
            eyeRest = new Quaternion[eyes.Length];
            gaze = new Vector3[eyes.Length];
            for (int i = 0; i < eyes.Length; i++) eyeRest[i] = eyes[i].localRotation;
            lidRest = new Quaternion[lids.Length];
            for (int i = 0; i < lids.Length; i++) lidRest[i] = lids[i].localRotation;
            nextBlink = Time.unscaledTime + Random.Range(0.5f, 3f);
            if (face != null && face.sharedMesh != null)
            {
                var mesh = face.sharedMesh;
                blinkL = mesh.GetBlendShapeIndex("BlinkL");
                blinkR = mesh.GetBlendShapeIndex("BlinkR");
                jaw = mesh.GetBlendShapeIndex("JawOpen");
                wide = mesh.GetBlendShapeIndex("Wide");
                round = mesh.GetBlendShapeIndex("Round");
            }
        }

        void OnDisable() => Voices.Syllable -= OnSyllable;

        void OnSyllable(string speaker, float strength)
        {
            string key = Voices.KeyFor(speaker);
            if (key == null || System.Array.IndexOf(voices, key) < 0) return;
            Say(strength);
        }

        public void Say(float strength)
        {
            if (jaw < 0) return;
            float now = Time.unscaledTime;
            mouthTarget = Random.Range(0.45f, 1f);
            float shape = Random.value;
            wideTarget = shape < 0.45f ? Random.Range(0.3f, 0.9f) : 0f;
            roundTarget = shape > 0.7f ? Random.Range(0.3f, 0.9f) : 0f;
            syllableEnd = now + Mathf.Clamp(0.07f + strength * 0.012f, 0.08f, 0.16f);
        }

        public static float Approach(float current, float target, float speed, float dt) => Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));

        void OnEnable()
        {
            Voices.Syllable -= OnSyllable;
            Voices.Syllable += OnSyllable;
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

            if (lids.Length > 0 || blinkL >= 0)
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
                if (blinkL >= 0) face.SetBlendShapeWeight(blinkL, close * 100f);
                if (blinkR >= 0) face.SetBlendShapeWeight(blinkR, close * 100f);
            }

            if (jaw >= 0)
            {
                if (now >= syllableEnd)
                {
                    mouthTarget = 0f;
                    wideTarget = 0f;
                    roundTarget = 0f;
                }
                mouth = Approach(mouth, mouthTarget, mouthTarget > mouth ? 30f : 16f, dt);
                wideAmount = Approach(wideAmount, wideTarget, 14f, dt);
                roundAmount = Approach(roundAmount, roundTarget, 14f, dt);
                face.SetBlendShapeWeight(jaw, mouth * 100f);
                if (wide >= 0) face.SetBlendShapeWeight(wide, wideAmount * 100f);
                if (round >= 0) face.SetBlendShapeWeight(round, roundAmount * 100f);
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

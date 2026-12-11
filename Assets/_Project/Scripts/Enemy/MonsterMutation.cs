using UnityEngine;

namespace LastOrder
{
    public class MonsterMutation : MonoBehaviour
    {
        [SerializeField] MonsterAI ai;
        [SerializeField] Animator animator;
        [SerializeField] Transform head;
        [SerializeField] Transform neck;
        [SerializeField] Transform torso;
        [SerializeField] Transform abdomen;
        [SerializeField] Transform[] upperArms = new Transform[0];
        [SerializeField] Transform[] lowerArms = new Transform[0];
        [SerializeField] Transform[] fists = new Transform[0];
        [SerializeField] float hunchAngle = 17f;
        [SerializeField] float twitchAngle = 24f;
        [SerializeField] float listenTilt = 30f;
        [SerializeField] float armSpread = 0.14f;
        [SerializeField] float armSwing = 0.55f;
        [SerializeField] float lunge = 0.28f;

        Quaternion twitch = Quaternion.identity;
        Quaternion twitchTarget = Quaternion.identity;
        Quaternion snap = Quaternion.identity;
        float nextTwitch;
        float listen;
        float hunch;
        float attack;
        float stutter = 1f;
        float stutterTarget = 1f;
        float nextStutter;
        Transform model;
        Vector3 modelRest;

        public float Stutter => stutter;
        public float Attack => attack;

        void Awake()
        {
            if (animator != null)
            {
                model = animator.transform;
                modelRest = model.localPosition;
            }
        }

        public static float NextStutter(float current, float roll, out float hold)
        {
            if (current < 0.5f)
            {
                hold = Mathf.Lerp(0.6f, 2.4f, roll);
                return Mathf.Lerp(0.95f, 1.25f, roll);
            }
            if (roll < 0.33f)
            {
                hold = Mathf.Lerp(0.12f, 0.35f, roll * 3f);
                return 0.05f;
            }
            hold = Mathf.Lerp(0.4f, 1.6f, roll);
            return Mathf.Lerp(0.85f, 1.2f, roll);
        }

        public static Vector3 ShapeArm(Vector3 local, float side, float spread, float swing)
        {
            float length = local.magnitude;
            if (length < 1e-5f) return local;
            Vector3 d = local / length;
            d.z = d.z * swing + 0.08f;
            if (d.y > -0.35f) d.y = -0.35f;
            float rest = Mathf.Sqrt(d.y * d.y + d.z * d.z);
            float maxOut = spread * rest / Mathf.Sqrt(1f - spread * spread);
            if (d.x * side > maxOut) d.x = side * maxOut;
            return d.normalized * length;
        }

        void Update()
        {
            bool served = ai != null && ai.CurrentState == MonsterAI.State.Served;
            bool attacking = ai != null && ai.CurrentState == MonsterAI.State.Attack;
            if (Time.time >= nextStutter)
            {
                stutterTarget = NextStutter(stutterTarget, Random.value, out float hold);
                nextStutter = Time.time + hold;
            }
            stutter = Mathf.MoveTowards(stutter, stutterTarget, Time.deltaTime * 14f);

            float scale = served || attacking ? 1f : stutter;
            if (ai != null)
            {
                bool chasing = ai.Chasing;
                ai.SpeedScale = chasing ? Mathf.Lerp(1.08f, scale, 0.35f) : scale;
            }
            if (animator != null) animator.speed = served ? 1f : Mathf.Lerp(0.15f, 1f, scale) * (attacking ? 1.15f : 1f);
        }

        void LateUpdate()
        {
            bool served = ai != null && ai.CurrentState == MonsterAI.State.Served;
            bool attacking = ai != null && ai.CurrentState == MonsterAI.State.Attack;
            bool searching = ai != null && (ai.CurrentState == MonsterAI.State.Search || ai.CurrentState == MonsterAI.State.Investigate || ai.Listening);
            float dt = Time.deltaTime;
            listen = Mathf.MoveTowards(listen, searching && !served ? 1f : 0f, dt * 2f);
            hunch = Mathf.MoveTowards(hunch, served ? 0.2f : 1f, dt);
            attack = Mathf.MoveTowards(attack, attacking ? 1f : 0f, dt * (attacking ? 7f : 3f));

            Vector3 right = transform.right;
            Vector3 forward = transform.forward;

            if (abdomen != null) abdomen.rotation = Quaternion.AngleAxis(hunchAngle * 0.4f * hunch + 8f * attack, right) * abdomen.rotation;
            if (torso != null)
            {
                float roll = Mathf.Sin(Time.time * 0.6f) * 3f + 5f;
                torso.rotation = Quaternion.AngleAxis(hunchAngle * 0.6f * hunch + 14f * attack, right)
                                 * Quaternion.AngleAxis(roll * hunch, forward) * torso.rotation;
            }

            for (int s = 0; !served && s < upperArms.Length && s < lowerArms.Length; s++)
            {
                var ua = upperArms[s];
                var la = lowerArms[s];
                var fist = s < fists.Length ? fists[s] : null;
                if (ua == null || la == null) continue;
                float side = Mathf.Sign(transform.InverseTransformPoint(ua.position).x);
                Vector3 reach = new Vector3(side * 0.18f, 0.32f, 1f);
                Bend(ua, la.position, side, reach);
                if (fist != null) Bend(la, fist.position, side, reach + Vector3.up * 0.1f);
            }

            if (neck != null) neck.rotation = Quaternion.AngleAxis(-hunchAngle * 0.35f * hunch, right) * neck.rotation;

            if (Time.time >= nextTwitch)
            {
                float a = served ? 2f : twitchAngle;
                twitchTarget = Quaternion.Euler(Random.Range(-a, a) * 0.5f, Random.Range(-a, a), Random.Range(-a, a));
                nextTwitch = Time.time + (Random.value < 0.3f ? Random.Range(0.04f, 0.12f) : Random.Range(0.5f, 2.2f));
            }
            twitch = Quaternion.Slerp(twitch, twitchTarget, 1f - Mathf.Exp(-dt * 35f));

            Quaternion snapTarget = Quaternion.identity;
            if (ai != null && !served && Time.time - ai.LastNoiseTime < 1.8f)
            {
                Vector3 to = ai.LastNoise - (head != null ? head.position : transform.position);
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f)
                {
                    float yaw = Vector3.SignedAngle(forward, to, Vector3.up);
                    snapTarget = Quaternion.AngleAxis(Mathf.Clamp(yaw, -75f, 75f), Vector3.up);
                }
            }
            snap = Quaternion.Slerp(snap, snapTarget, 1f - Mathf.Exp(-dt * (snapTarget == Quaternion.identity ? 3f : 18f)));

            if (head != null)
            {
                float sway = Mathf.Sin(Time.time * 1.7f) * 6f;
                head.rotation = snap * Quaternion.AngleAxis(listen * listenTilt, forward)
                                * Quaternion.AngleAxis(-hunchAngle * 0.5f * hunch - 10f * attack, right) * head.rotation;
                head.localRotation *= twitch * Quaternion.Euler(0f, sway * (1f - attack), 0f);
            }

            if (model != null) model.localPosition = modelRest + Vector3.forward * (lunge * attack) / Mathf.Max(transform.lossyScale.z, 0.01f);
        }

        void Bend(Transform bone, Vector3 childPos, float side, Vector3 reach)
        {
            Vector3 world = childPos - bone.position;
            Vector3 local = transform.InverseTransformDirection(world);
            Vector3 shaped = ShapeArm(local, side, armSpread, armSwing);
            if (attack > 0f) shaped = Vector3.Slerp(shaped, reach.normalized * local.magnitude, attack);
            Vector3 target = transform.TransformDirection(shaped);
            bone.rotation = Quaternion.FromToRotation(world, target) * bone.rotation;
        }
    }
}

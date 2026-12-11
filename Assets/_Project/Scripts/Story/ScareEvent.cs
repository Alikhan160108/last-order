using System.Collections;
using UnityEngine;

namespace LastOrder
{
    public enum ScareKind { FlickerLights, KnockObject, RatRun, Apparition, Whisper, Headlights, BulbBurst, TvOn, Thunder, Slam }

    public class ScareEvent : MonoBehaviour
    {
        [SerializeField] ScareKind kind;
        [SerializeField] string id;
        [SerializeField] GameStage minStage = GameStage.Act1;
        [SerializeField] GameStage maxStage = GameStage.Finale;
        [SerializeField] float delay;
        [SerializeField] float chance = 1f;
        [SerializeField] Transform target;
        [SerializeField] Transform[] path;
        [SerializeField] float duration = 1.5f;
        [SerializeField] float radius = 8f;
        [SerializeField] float speed = 3.5f;
        [SerializeField] string text;
        [SerializeField] float noiseRadius;

        bool fired;

        void Start()
        {
            if (!string.IsNullOrEmpty(id) && GameSession.Has(id)) fired = true;
            if (kind == ScareKind.Apparition && target != null) target.gameObject.SetActive(false);
            if (kind == ScareKind.KnockObject && target != null)
            {
                var body = target.GetComponent<Rigidbody>();
                if (body != null) body.isKinematic = true;
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (fired || other.GetComponent<PlayerController>() == null) return;
            if (GameSession.Stage < minStage || GameSession.Stage > maxStage) return;
            fired = true;
            if (Random.value > chance) return;
            if (!string.IsNullOrEmpty(id)) GameSession.Collected.Add(id);
            StartCoroutine(Run());
        }

        public void Fire()
        {
            if (fired) return;
            fired = true;
            if (!string.IsNullOrEmpty(id)) GameSession.Collected.Add(id);
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            Vector3 at = target != null ? target.position : transform.position;
            if (noiseRadius > 0f) NoiseSystem.Emit(at, noiseRadius, false, NoiseKind.Object);

            switch (kind)
            {
                case ScareKind.FlickerLights:
                    yield return Flicker(at);
                    break;
                case ScareKind.KnockObject:
                    if (target != null)
                    {
                        var body = target.GetComponent<Rigidbody>();
                        if (body != null)
                        {
                            body.isKinematic = false;
                            body.AddForce((target.forward * 1.4f + Vector3.up * 0.6f) * speed, ForceMode.VelocityChange);
                            body.AddTorque(Random.insideUnitSphere * 6f, ForceMode.VelocityChange);
                        }
                        yield return new WaitForSeconds(0.45f);
                        Sfx.PlayAt(AudioLibrary.Dishes, target.position, 1f);
                    }
                    break;
                case ScareKind.RatRun:
                    yield return RunPath();
                    break;
                case ScareKind.Apparition:
                    if (target != null)
                    {
                        target.gameObject.SetActive(true);
                        Sfx.PlayAt(ProceduralAudio.Get(AmbientKind.Whisper), target.position, 0.7f, 0.8f);
                        float until = Time.time + duration;
                        while (Time.time < until && !LookedAt(target.position + Vector3.up * 1.5f)) yield return null;
                        yield return new WaitForSeconds(0.12f);
                        target.gameObject.SetActive(false);
                    }
                    break;
                case ScareKind.Whisper:
                    Sfx.Play2D(ProceduralAudio.Get(AmbientKind.Whisper), 0.55f, Random.Range(0.75f, 0.95f));
                    if (!string.IsNullOrEmpty(text)) Hud.Instance?.Flash(text, 0.18f);
                    break;
                case ScareKind.Headlights:
                    yield return RunPath();
                    break;
                case ScareKind.BulbBurst:
                    if (target != null)
                    {
                        var light = target.GetComponentInChildren<Light>();
                        for (int i = 0; i < 4 && light != null; i++)
                        {
                            light.intensity *= 2.2f;
                            yield return new WaitForSeconds(0.05f);
                            light.intensity /= 2.2f;
                            yield return new WaitForSeconds(0.04f);
                        }
                        Sfx.PlayAt(AudioLibrary.Dishes, target.position, 1f, 1.6f);
                        if (light != null) light.enabled = false;
                    }
                    break;
                case ScareKind.TvOn:
                    if (target != null) target.GetComponent<Television>()?.TurnOnStatic();
                    break;
                case ScareKind.Thunder:
                    Sfx.Play2D(ProceduralAudio.Get(AmbientKind.Thunder), 0.9f, Random.Range(0.8f, 1f));
                    yield return Flicker(at);
                    break;
                case ScareKind.Slam:
                    Sfx.PlayAt(AudioLibrary.DoorOpen, at, 1f, 0.7f);
                    Sfx.PlayAt(ProceduralAudio.Get(AmbientKind.Sting), at, 0.8f);
                    break;
            }
        }

        IEnumerator Flicker(Vector3 center)
        {
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            var affected = new System.Collections.Generic.List<Light>();
            var states = new System.Collections.Generic.List<bool>();
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional || Vector3.Distance(l.transform.position, center) > radius) continue;
                if (l.GetComponentInParent<SecurityCamera>() != null) continue;
                affected.Add(l);
                states.Add(l.enabled);
            }
            float end = Time.time + duration;
            while (Time.time < end)
            {
                bool on = Random.value > 0.55f;
                for (int i = 0; i < affected.Count; i++) if (states[i]) affected[i].enabled = on;
                yield return new WaitForSeconds(Random.Range(0.03f, 0.14f));
            }
            for (int i = 0; i < affected.Count; i++) affected[i].enabled = states[i];
        }

        IEnumerator RunPath()
        {
            if (target == null || path == null || path.Length == 0) yield break;
            target.gameObject.SetActive(true);
            target.position = path[0].position;
            for (int i = 1; i < path.Length; i++)
            {
                Vector3 from = path[i - 1].position, to = path[i].position;
                float length = Vector3.Distance(from, to);
                Vector3 dir = (to - from).normalized;
                if (kind == ScareKind.RatRun && dir.sqrMagnitude > 0.001f)
                    target.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.z));
                for (float d = 0f; d < length; d += speed * Time.deltaTime)
                {
                    target.position = Vector3.Lerp(from, to, d / length);
                    if (kind == ScareKind.Headlights) target.rotation = Quaternion.LookRotation(path[path.Length - 1].position + Vector3.forward * 6f - target.position);
                    yield return null;
                }
            }
            target.gameObject.SetActive(false);
        }

        static bool LookedAt(Vector3 point)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            Vector3 to = (point - cam.transform.position).normalized;
            return Vector3.Dot(cam.transform.forward, to) > 0.97f;
        }
    }
}

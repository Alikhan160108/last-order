using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastOrder
{
    public class EndingCinematic : MonoBehaviour
    {
        public static EndingCinematic Instance { get; private set; }
        public static bool IsPlaying { get; private set; }

        [SerializeField] Camera cam;
        [SerializeField] AudioListener listener;
        [SerializeField] Animator sasha;
        [SerializeField] Animator arkady;
        [SerializeField] Animator regular;
        [SerializeField] GameObject newBarista;
        [SerializeField] Transform frontDoor;
        [SerializeField] GameObject van;
        [SerializeField] ParticleSystem ashBurst;
        [SerializeField] Transform marks;
        [SerializeField] Light[] warmLights;
        [SerializeField] Light[] coldLights;
        [SerializeField] Light[] streetLights;
        [SerializeField] Light dawnLight;

        static readonly Color Black = Color.black;
        static readonly Color White = new Color(1f, 0.97f, 0.92f);

        bool skip;
        CinemaOverlay overlay;
        readonly Dictionary<Animator, Vector3> lastPos = new Dictionary<Animator, Vector3>();

        void Awake()
        {
            Instance = this;
            IsPlaying = false;
            cam.enabled = false;
            listener.enabled = false;
            foreach (var a in new[] { sasha, arkady, regular }) a.gameObject.SetActive(false);
            if (newBarista != null) newBarista.SetActive(false);
            if (van != null) van.SetActive(false);
            if (dawnLight != null) dawnLight.enabled = false;
        }

        void OnDestroy() => IsPlaying = false;

        Transform M(string name) => marks.Find(name);

        public void Skip() => skip = true;

        public IEnumerator Play(Ending ending, DialogueLine[] dialogue)
        {
            IsPlaying = true;
            skip = false;
            overlay = CinemaOverlay.Instance;
            overlay.Begin();
            overlay.FadeTo(1f, 1.2f, Black);
            yield return Wait(1.3f, true);

            var director = LevelDirector.Instance;
            if (director.Monster != null) director.Monster.gameObject.SetActive(false);
            if (director.Player != null)
            {
                foreach (var l in director.Player.GetComponentsInChildren<AudioListener>()) l.enabled = false;
                director.Player.gameObject.SetActive(false);
            }
            GameSession.Caffeine = 0f;
            listener.enabled = true;
            cam.enabled = true;
            overlay.Bars(true);
            overlay.ShowSkip(true);

            var routine = ending switch
            {
                Ending.Ashes => Ashes(dialogue),
                Ending.NewRegular => NewRegular(dialogue),
                _ => LastOrderEnding(dialogue)
            };
            yield return Run(routine);

            overlay.ShowSkip(false);
            overlay.Caption("");
            overlay.FadeTo(1f, skip ? 0.3f : 1.5f);
            yield return new WaitForSecondsRealtime(skip ? 0.35f : 1.6f);
            overlay.End();
            IsPlaying = false;
        }

        IEnumerator Run(IEnumerator routine)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            while (stack.Count > 0)
            {
                if (!skip && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) skip = true;
                if (skip && DialogueBox.IsOpen) DialogueBox.Instance.Advance();

                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator nested) { stack.Push(nested); continue; }
                if (top.Current is CustomYieldInstruction custom) { while (custom.keepWaiting && !skip) yield return null; continue; }
                yield return null;
            }
        }

        IEnumerator Wait(float seconds, bool unskippable = false)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end && (unskippable || !skip)) yield return null;
        }

        IEnumerator Talk(DialogueLine[] lines, int from, int count)
        {
            if (skip || DialogueBox.Instance == null || lines == null) yield break;
            int n = Mathf.Min(count, lines.Length - from);
            if (n <= 0) yield break;
            var part = new DialogueLine[n];
            System.Array.Copy(lines, from, part, 0, n);
            overlay.Caption("");
            DialogueBox.Instance.Play(part);
            while (DialogueBox.IsOpen) yield return null;
        }

        readonly System.Collections.Generic.Dictionary<Animator, float> lifts = new System.Collections.Generic.Dictionary<Animator, float>();

        float Lift(Animator a)
        {
            if (!lifts.TryGetValue(a, out float lift))
            {
                lift = a.transform.parent != null ? a.transform.localPosition.y * a.transform.parent.lossyScale.y : 0f;
                lifts[a] = lift;
            }
            return lift;
        }

        void Place(Animator a, string mark, string state, float normalized = 0f)
        {
            var t = M(mark);
            a.gameObject.SetActive(true);
            var pos = t.position + Vector3.up * Lift(a);
            if (state == "SitDown") pos += SeatFit.For(a, t.rotation);
            a.transform.SetPositionAndRotation(pos, t.rotation);
            a.Play(state, 0, normalized);
            a.Update(0f);
        }

        static void Anim(Animator a, string state, float fade = 0.25f) => a.CrossFadeInFixedTime(state, fade, 0);

        void Shot(string mark, float fov = 50f)
        {
            var t = M(mark);
            cam.transform.SetPositionAndRotation(t.position, t.rotation);
            cam.fieldOfView = fov;
        }

        IEnumerator Dolly(string from, string to, float seconds, float fovFrom = 50f, float fovTo = 50f)
        {
            var a = M(from);
            var b = M(to);
            for (float t = 0f; t < 1f && !skip; t += Time.unscaledDeltaTime / seconds)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                cam.transform.SetPositionAndRotation(Vector3.Lerp(a.position, b.position, k), Quaternion.Slerp(a.rotation, b.rotation, k));
                cam.fieldOfView = Mathf.Lerp(fovFrom, fovTo, k);
                yield return null;
            }
            cam.transform.SetPositionAndRotation(b.position, b.rotation);
            cam.fieldOfView = fovTo;
        }

        IEnumerator Track(Transform target, float height, float seconds)
        {
            var current = cam.transform.rotation;
            for (float t = 0f; t < seconds && !skip; t += Time.unscaledDeltaTime)
            {
                var look = Quaternion.LookRotation(target.position + Vector3.up * height - cam.transform.position);
                current = Quaternion.Slerp(current, look, Time.unscaledDeltaTime * 3f);
                cam.transform.rotation = current;
                yield return null;
            }
        }

        IEnumerator Walk(Animator a, float speed, params string[] path)
        {
            Anim(a, "Walk", 0.2f);
            foreach (var name in path)
            {
                var target = M(name).position;
                while (!skip)
                {
                    var pos = a.transform.position;
                    var to = target - pos;
                    to.y = 0f;
                    if (to.magnitude < 0.05f) break;
                    var dir = to.normalized;
                    a.transform.rotation = Quaternion.Slerp(a.transform.rotation, Quaternion.LookRotation(dir), Time.unscaledDeltaTime * 6f);
                    a.transform.position = pos + dir * Mathf.Min(to.magnitude, speed * Time.unscaledDeltaTime);
                    yield return null;
                }
                if (skip) a.transform.position = target + Vector3.up * Lift(a);
            }
            Anim(a, "Idle", 0.3f);
        }

        IEnumerator Turn(Animator a, string mark, float seconds)
        {
            var from = a.transform.rotation;
            var to = M(mark).rotation;
            for (float t = 0f; t < 1f && !skip; t += Time.unscaledDeltaTime / seconds)
            {
                a.transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            a.transform.rotation = to;
        }

        IEnumerator FlickerOn(Light[] lights, float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end && !skip)
            {
                bool on = Random.value > 0.45f;
                foreach (var l in lights) if (l != null) l.enabled = on;
                yield return new WaitForSecondsRealtime(Random.Range(0.04f, 0.16f));
            }
            foreach (var l in lights) if (l != null) l.enabled = true;
        }

        static void SetLights(Light[] lights, bool on)
        {
            foreach (var l in lights) if (l != null) l.enabled = on;
        }

        IEnumerator Dawn(float seconds)
        {
            if (dawnLight != null) { dawnLight.enabled = true; dawnLight.intensity = 0f; }
            var colors = new Color[streetLights.Length];
            var intensities = new float[streetLights.Length];
            for (int i = 0; i < streetLights.Length; i++) { colors[i] = streetLights[i].color; intensities[i] = streetLights[i].intensity; }
            var ambientFrom = RenderSettings.ambientLight;
            var ambientTo = new Color(0.26f, 0.23f, 0.25f);
            var dawnColor = new Color(1f, 0.82f, 0.72f);
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / seconds)
            {
                float k = skip ? 1f : Mathf.SmoothStep(0f, 1f, t);
                for (int i = 0; i < streetLights.Length; i++)
                {
                    streetLights[i].color = Color.Lerp(colors[i], dawnColor, k);
                    streetLights[i].intensity = Mathf.Lerp(intensities[i], intensities[i] * 1.8f, k);
                }
                if (dawnLight != null) dawnLight.intensity = Mathf.Lerp(0f, 14f, k);
                Ambient.Apply(Color.Lerp(ambientFrom, ambientTo, k));
                if (skip) break;
                yield return null;
            }
        }

        IEnumerator OpenDoor(float seconds)
        {
            if (frontDoor == null) yield break;
            Sfx.PlayAt(AudioLibrary.DoorOpen, frontDoor.position, 1f, 0.85f);
            var from = frontDoor.position;
            var to = from + Vector3.right * 1.25f;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / seconds)
            {
                frontDoor.position = Vector3.Lerp(from, to, skip ? 1f : Mathf.SmoothStep(0f, 1f, t));
                if (skip) break;
                yield return null;
            }
            frontDoor.position = to;
        }

        IEnumerator Heartbeats(float seconds, float startInterval, float endInterval)
        {
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < seconds && !skip)
            {
                float k = (Time.unscaledTime - start) / seconds;
                Sfx.Play2D(AudioLibrary.Heartbeat, Mathf.Lerp(0.5f, 1f, k));
                yield return new WaitForSecondsRealtime(Mathf.Lerp(startInterval, endInterval, k));
            }
        }

        IEnumerator Ashes(DialogueLine[] lines)
        {
            SetLights(warmLights, true);
            SetLights(coldLights, false);
            Place(regular, "SeatSouth", "SitDown", 1f);
            Place(sasha, "StandBeside", "Idle");
            Shot("WideA");
            overlay.FadeTo(0f, 1.5f);
            overlay.Caption("Он делает последний глоток.");
            yield return Dolly("WideA", "WideB", 5f, 50f, 44f);

            SetLights(warmLights, false);
            SetLights(coldLights, true);
            yield return Wait(0.5f);
            Sfx.Play2D(ProceduralAudio.Get(AmbientKind.Sting), 0.6f, 0.7f);
            Sfx.PlayAt(AudioLibrary.FireRoar, regular.transform.position, 0.6f, 1.3f);
            if (ashBurst != null)
            {
                ashBurst.transform.position = regular.transform.position + Vector3.up * 1.1f;
                ashBurst.Play();
            }
            overlay.Caption("Пепел осыпается с плеч. Под ним — человек.");
            yield return Wait(0.8f);
            regular.gameObject.SetActive(false);
            Place(arkady, "SeatSouth", "SitDown", 1f);
            yield return FlickerOn(warmLights, 1.6f);
            SetLights(coldLights, false);
            Shot("CloseSouth", 38f);
            yield return Wait(1.5f);

            yield return Talk(lines, 0, lines.Length);

            Anim(arkady, "StandUp", 0.15f);
            StartCoroutine(SeatFit.Slide(arkady.transform, -SeatFit.For(arkady, M("SeatSouth").rotation), 1.2f, () => skip));
            overlay.Caption("Он встаёт. Впервые за одиннадцать лет — без звона в ушах.");
            yield return Dolly("CloseSouth", "WideB", 2.4f, 38f, 46f);
            arkady.transform.position = M("StandSouth").position + Vector3.up * Lift(arkady);
            Shot("HallTrack");
            StartCoroutine(Walk(sasha, 1.15f, "Door1b", "Door2b", "Door3b", "Door4b", "Outside2"));
            var walk = Walk(arkady, 1.1f, "Door0", "Door1", "Door2", "Door3", "Door4", "Outside");
            StartCoroutine(walk);
            yield return Track(arkady.transform, 1.2f, 4.2f);
            Shot("EntranceTrack");
            overlay.Caption("");
            StartCoroutine(OpenDoor(1.2f));
            StartCoroutine(Dawn(5f));
            yield return Track(arkady.transform, 1.2f, 4.5f);
            overlay.Caption("Утро. Подвал пахнет гарью, а не арабикой.");
            overlay.FadeTo(1f, 2.5f, White);
            yield return Wait(3f);
        }

        IEnumerator NewRegular(DialogueLine[] lines)
        {
            SetLights(warmLights, true);
            SetLights(coldLights, false);
            Place(regular, "SeatSouth", "SitDown", 1f);
            Place(sasha, "BarFront", "Idle");
            Shot("WideA");
            overlay.FadeTo(0f, 1.5f);
            overlay.Caption("Он допил. Двери открыты. Можно идти домой.");
            yield return Wait(2.5f);

            yield return Talk(lines, 0, lines.Length);

            overlay.Caption("Вместо этого ты садишься за четвёртый столик.");
            yield return Walk(sasha, 0.9f, "NorthApproach", "SeatNorth");
            yield return Turn(sasha, "SeatNorth", 0.6f);
            Anim(sasha, "SitDown", 0.2f);
            StartCoroutine(SeatFit.Slide(sasha.transform, SeatFit.For(sasha, M("SeatNorth").rotation), 1.1f, () => skip));
            StartCoroutine(Heartbeats(14f, 1.1f, 0.45f));
            SetLights(warmLights, false);
            SetLights(coldLights, true);
            yield return Dolly("WideA", "SideNorth", 3f, 50f, 40f);
            regular.gameObject.SetActive(false);
            if (ashBurst != null)
            {
                ashBurst.transform.position = M("SeatSouth").position + Vector3.up * 1f;
                ashBurst.Play();
            }
            foreach (var l in coldLights) if (l != null) l.color = new Color(1f, 0.15f, 0.1f);
            overlay.Caption("Ты не помнишь, как обычно.");
            yield return Wait(2.5f);
            if (newBarista != null) newBarista.SetActive(true);
            Shot("OverShoulder", 44f);
            overlay.Caption("— Вам как обычно?");
            yield return Dolly("OverShoulder", "BaristaClose", 5f, 44f, 36f);
            Shot("FaceNorth", 34f);
            overlay.Caption("Ты слышишь только, как громко стучит её сердце.");
            yield return Dolly("FaceNorth", "FaceNorthClose", 3.5f, 34f, 24f);
        }

        IEnumerator LastOrderEnding(DialogueLine[] lines)
        {
            SetLights(warmLights, true);
            SetLights(coldLights, false);
            Place(regular, "SeatSouth", "SitDown", 1f);
            Place(sasha, "StandBeside", "Idle");
            Shot("WideA");
            overlay.FadeTo(0f, 1.5f);
            overlay.Caption("Завсегдатай делает глоток.");
            yield return Dolly("WideA", "WideB", 4f, 50f, 44f);

            yield return Talk(lines, 0, lines.Length);

            overlay.Caption("Он уснул за четвёртым столиком. Под утро двери открылись сами.");
            StartCoroutine(Dawn(6f));
            SetLights(coldLights, false);
            yield return Dolly("WideB", "CloseSouth", 3f, 44f, 38f);
            yield return Wait(1f);
            Shot("HallTrack");
            overlay.Caption("Ты так и не узнаешь, кем он был на самом деле.");
            var walk = Walk(sasha, 1.15f, "Door1b", "Door2b", "Door3b");
            StartCoroutine(walk);
            yield return Track(sasha.transform, 1.3f, 4.5f);

            Shot("Window");
            overlay.Caption("В обед к чёрному ходу подъехал фургон без номеров.");
            if (van != null)
            {
                van.SetActive(true);
                var start = M("VanStart");
                var stop = M("VanStop").position;
                van.transform.SetPositionAndRotation(start.position, start.rotation);
                for (float t = 0f; t < 1f && !skip; t += Time.unscaledDeltaTime / 4.5f)
                {
                    van.transform.position = Vector3.Lerp(start.position, stop, 1f - (1f - t) * (1f - t));
                    yield return null;
                }
                van.transform.position = stop;
            }
            yield return Wait(1f);
            overlay.Caption("Сорок новых мешков. В графе «оплата» — твоё имя.");
            yield return Dolly("Window", "WindowClose", 4f, 50f, 36f);
        }
    }
}

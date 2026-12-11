using System.Collections;
using UnityEngine;

namespace LastOrder
{
    public class CodeSafe : Interactable
    {
        public const string OpenFlag = "safe_open";

        [SerializeField] string code = "2340";
        [SerializeField] Transform door;
        [SerializeField] float openAngle = -105f;
        [SerializeField] GameObject content;
        [SerializeField] AudioSource source;

        int failures;

        public bool IsOpen { get; private set; }
        public int Failures => failures;
        public int CodeLength => code.Length;

        void Start()
        {
            if (GameSession.Has(OpenFlag)) SetOpen(true, true);
        }

        public override bool CanInteract(PlayerInteractor player) => !IsOpen && !KeypadUI.IsOpen;

        public override string GetPrompt(PlayerInteractor player) => "Набрать код на сейфе";

        public override void Interact(PlayerInteractor player)
        {
            if (KeypadUI.Instance != null) KeypadUI.Instance.Open(this);
            else Hud.Instance?.ShowMessage("Кодовый замок не отвечает.", 2f);
        }

        public static bool Matches(string entered, string code) => !string.IsNullOrEmpty(code) && entered == code;

        public bool TryCode(string entered)
        {
            if (IsOpen) return true;
            if (Matches(entered, code))
            {
                GameSession.Collected.Add(OpenFlag);
                SetOpen(true, false);
                return true;
            }
            failures++;
            NoiseSystem.Emit(transform.position, 6f, true, NoiseKind.Footsteps);
            if (source != null) source.PlayClip(AudioLibrary.DoorLocked, 0.9f);
            if (failures == 3)
                Hud.Instance?.ShowMessage("Вера писала про старые часы в зале.\nМожет, код — это время на них?", 5f);
            return false;
        }

        void SetOpen(bool open, bool instant)
        {
            IsOpen = open;
            if (content != null) content.SetActive(open);
            var trigger = GetComponent<Collider>();
            if (trigger != null) trigger.enabled = !open;
            if (door == null) return;
            if (instant) door.localRotation = Quaternion.Euler(0f, openAngle, 0f);
            else StartCoroutine(Swing());
        }

        IEnumerator Swing()
        {
            if (source != null) source.PlayClip(AudioLibrary.DoorOpen, 0.8f);
            Quaternion from = door.localRotation, to = Quaternion.Euler(0f, openAngle, 0f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
            {
                door.localRotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            door.localRotation = to;
        }
    }
}

using UnityEngine;

namespace LastOrder
{
    public class Flashlight : MonoBehaviour
    {
        public const string PickupId = "cafe_flashlight";
        public const float LowBattery = 0.2f;

        [SerializeField] float burnSeconds = 100f;
        [SerializeField] float rechargeSeconds = 160f;
        [SerializeField] float intensity = 9f;
        [SerializeField] float range = 14f;

        Light beam;
        AudioSource click;
        PlayerController controller;
        float flicker = 1f;
        float nextFlicker;

        public static float Battery { get; set; } = 1f;
        public bool IsOn { get; private set; }
        public static bool Owned => GameSession.Has(PickupId);

        void Awake()
        {
            controller = GetComponent<PlayerController>();
            click = gameObject.AddComponent<AudioSource>();
            click.playOnAwake = false;
            click.spatialBlend = 0f;
        }

        void Start()
        {
            var pivot = controller != null && controller.CameraPivot != null ? controller.CameraPivot : transform;
            var go = new GameObject("FlashlightBeam");
            go.transform.SetParent(pivot, false);
            go.transform.localPosition = new Vector3(0.18f, -0.12f, 0.1f);
            go.transform.localRotation = Quaternion.Euler(1.5f, -2f, 0f);
            beam = go.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.spotAngle = 46f;
            beam.innerSpotAngle = 18f;
            beam.range = range;
            beam.color = new Color(1f, 0.93f, 0.8f);
            beam.shadows = LightShadows.Soft;
            beam.shadowStrength = 0.85f;
            beam.renderMode = LightRenderMode.ForcePixel;
            beam.enabled = false;
        }

        public static float Drain(float battery, float dt, float seconds) => Mathf.Clamp01(battery - dt / Mathf.Max(seconds, 0.01f));

        public static float Recharge(float battery, float dt, float seconds) => Mathf.Clamp01(battery + dt / Mathf.Max(seconds, 0.01f));

        public void Toggle()
        {
            if (!Owned) return;
            if (!IsOn && Battery <= 0.01f)
            {
                Hud.Instance?.ShowMessage("Батарейка села. Выключи фонарик, чтобы она подзарядилась.", 2.5f);
                return;
            }
            SetOn(!IsOn);
        }

        public void SetOn(bool on)
        {
            IsOn = on;
            click.pitch = on ? 1.1f : 0.9f;
            click.PlayOneShot(SynthClips.Click, 0.5f);
            NoiseSystem.Emit(transform.position, 1.5f, true, NoiseKind.Object);
        }

        void Update()
        {
            if (beam == null) return;
            bool blocked = controller == null || controller.IsLocked || controller.IsHidden;
            if (!blocked && Controls.FlashlightPressed) Toggle();

            if (IsOn)
            {
                Battery = Drain(Battery, Time.deltaTime, burnSeconds * GameSettings.BatteryScale);
                if (Battery <= 0f) SetOn(false);
            }
            else Battery = Recharge(Battery, Time.deltaTime, rechargeSeconds);

            if (Battery < LowBattery && IsOn)
            {
                if (Time.time >= nextFlicker)
                {
                    nextFlicker = Time.time + Random.Range(0.04f, 0.4f * Battery / LowBattery + 0.05f);
                    flicker = Random.value < 0.25f ? Random.Range(0f, 0.3f) : Random.Range(0.6f, 1f);
                }
            }
            else flicker = 1f;

            beam.enabled = IsOn && !(controller != null && controller.IsHidden);
            beam.intensity = intensity * flicker * Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(Battery / 0.5f));
        }
    }
}

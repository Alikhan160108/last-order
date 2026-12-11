using UnityEngine;

namespace LastOrder
{
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [SerializeField] float flickerChancePerSecond = 0.4f;
        [SerializeField] float noiseAmount = 0.15f;

        Light lamp;
        float baseIntensity;
        float offUntil;

        public float Scale { get; set; } = 1f;

        void Awake()
        {
            lamp = GetComponent<Light>();
            baseIntensity = lamp.intensity;
        }

        void Update()
        {
            if (Time.time < offUntil)
            {
                lamp.intensity = baseIntensity * Scale * 0.05f;
                return;
            }
            if (Random.value < flickerChancePerSecond * Time.deltaTime)
                offUntil = Time.time + Random.Range(0.05f, 0.25f);

            float n = Mathf.PerlinNoise(Time.time * 6f, transform.position.x) - 0.5f;
            lamp.intensity = baseIntensity * Scale * (1f + n * 2f * noiseAmount);
        }
    }
}

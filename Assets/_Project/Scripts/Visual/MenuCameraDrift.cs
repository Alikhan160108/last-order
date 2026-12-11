using UnityEngine;

namespace LastOrder
{
    public class MenuCameraDrift : MonoBehaviour
    {
        [SerializeField] float amplitude = 0.06f;
        [SerializeField] float angle = 1.2f;
        [SerializeField] float speed = 0.18f;

        Vector3 basePosition;
        Quaternion baseRotation;

        void Awake()
        {
            basePosition = transform.localPosition;
            baseRotation = transform.localRotation;
        }

        void Update()
        {
            float t = Time.time * speed;
            transform.localPosition = basePosition + new Vector3(Mathf.Sin(t) * amplitude, Mathf.Sin(t * 1.3f) * amplitude * 0.4f, Mathf.Cos(t * 0.7f) * amplitude * 0.5f);
            transform.localRotation = baseRotation * Quaternion.Euler(Mathf.Sin(t * 0.9f) * angle * 0.5f, Mathf.Sin(t * 0.6f) * angle, 0f);
        }
    }
}

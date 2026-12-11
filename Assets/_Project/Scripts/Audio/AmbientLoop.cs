using UnityEngine;

namespace LastOrder
{
    public class AmbientLoop : MonoBehaviour
    {
        [SerializeField] AmbientKind kind = AmbientKind.RoomTone;
        [SerializeField] float volume = 0.3f;
        [SerializeField] float spatial = 1f;
        [SerializeField] float minDistance = 1f;
        [SerializeField] float maxDistance = 12f;
        [SerializeField] float pitch = 1f;

        AudioSource source;

        public AudioSource Source => source;

        void Start()
        {
            source = GetComponent<AudioSource>();
            if (source == null) source = gameObject.AddComponent<AudioSource>();
            source.clip = ProceduralAudio.Get(kind);
            source.loop = true;
            source.volume = volume;
            source.pitch = pitch;
            source.spatialBlend = spatial;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            source.timeSamples = Random.Range(0, source.clip.samples);
            source.Play();
        }
    }
}

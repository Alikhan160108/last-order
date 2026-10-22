using UnityEngine;

namespace LastOrder
{
    /// <summary>Проиграть одиночный 3D-звук в точке мира (временный объект удалится сам).</summary>
    public static class Sfx
    {
        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
        {
            if (clip == null) return;
            var go = new GameObject("Sfx_" + clip.name);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            source.maxDistance = 25f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.Play();
            Object.Destroy(go, clip.length + 0.1f);
        }
    }
}

using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// Помощники для звука. Все методы спокойно пропускают пустой клип: пока звук
    /// не добавлен в AudioLibrary.asset, игра просто молчит в этом месте, без ошибок.
    /// </summary>
    public static class Sfx
    {
        /// <summary>Проиграть одиночный 3D-звук в точке мира (временный объект удалится сам).</summary>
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

        /// <summary>Короткий звук через источник: source.PlayClip(AudioLibrary.Heartbeat).</summary>
        public static void PlayClip(this AudioSource source, AudioClip clip, float volume = 1f)
        {
            if (source != null && clip != null) source.PlayOneShot(clip, volume);
        }

        /// <summary>Зацикленный звук (дыхание монстра, кофемашина, музыка).</summary>
        public static void PlayLoop(this AudioSource source, AudioClip clip)
        {
            if (source == null || clip == null) return;
            source.clip = clip;
            source.loop = true;
            source.Play();
        }
    }
}

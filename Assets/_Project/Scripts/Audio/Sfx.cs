using System.Collections.Generic;
using UnityEngine;

namespace LastOrder
{
    public static class Sfx
    {
        const int PoolSize = 16;
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static int next;

        static AudioSource Take()
        {
            pool.RemoveAll(s => s == null);
            if (pool.Count < PoolSize)
            {
                var go = new GameObject("Sfx");
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Linear;
                pool.Add(s);
                return s;
            }
            for (int i = 0; i < pool.Count; i++)
            {
                var s = pool[(next + i) % pool.Count];
                if (!s.isPlaying) { next = (next + i + 1) % pool.Count; return s; }
            }
            next = (next + 1) % pool.Count;
            return pool[next];
        }

        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float pitch = 1f, float maxDistance = 25f)
        {
            if (clip == null) return;
            var source = Take();
            source.transform.position = position;
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            source.maxDistance = maxDistance;
            source.loop = false;
            source.Play();
        }

        public static void Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            var source = Take();
            source.clip = clip;
            source.volume = volume;
            source.pitch = pitch;
            source.spatialBlend = 0f;
            source.loop = false;
            source.Play();
        }

        public static void PlayClip(this AudioSource source, AudioClip clip, float volume = 1f)
        {
            if (source != null && clip != null) source.PlayOneShot(clip, volume);
        }

        public static void PlayLoop(this AudioSource source, AudioClip clip)
        {
            if (source == null || clip == null) return;
            source.clip = clip;
            source.loop = true;
            source.Play();
        }
    }
}

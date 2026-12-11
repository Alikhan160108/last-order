using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastOrder
{
    public static class Voices
    {
        public static event Action<string, float> Syllable;

        static readonly Dictionary<string, AudioClip[]> cache = new Dictionary<string, AudioClip[]>();

        public static string KeyFor(string speaker)
        {
            switch (speaker)
            {
                case Story.Sasha: return "Sasha";
                case Story.Regular: return "Regular";
                case Story.Arkady: return "Arkady";
                case Story.ArkadyTape: return "ArkadyTape";
                case Story.Vera: return "Vera";
                case Story.Machine: return "Machine";
                case Story.Supplier: return "Supplier";
                default: return null;
            }
        }

        public static int CharsPerSyllable(string key) => key == "Regular" || key == "Supplier" ? 7 : key == "Machine" ? 4 : 5;

        public static float Volume(string key) => key == "Regular" ? 0.75f : key == "Vera" || key == "Machine" ? 0.5f : 0.6f;

        public static float PauseAfter(char c)
        {
            switch (c)
            {
                case '.': case '!': case '?': case '…': return 0.32f;
                case ',': case ';': case ':': case '—': return 0.16f;
                default: return 0f;
            }
        }

        public static AudioClip[] Clips(string key)
        {
            if (string.IsNullOrEmpty(key)) return Array.Empty<AudioClip>();
            if (cache.TryGetValue(key, out var clips) && clips.Length > 0 && clips[0] != null) return clips;
            var list = new List<AudioClip>();
            for (int i = 0; i < 32; i++)
            {
                var clip = Resources.Load<AudioClip>($"Voices/{key}_{i}");
                if (clip == null) break;
                list.Add(clip);
            }
            clips = list.ToArray();
            cache[key] = clips;
            return clips;
        }

        public static void Raise(string speaker, float strength) => Syllable?.Invoke(speaker, strength);
    }
}

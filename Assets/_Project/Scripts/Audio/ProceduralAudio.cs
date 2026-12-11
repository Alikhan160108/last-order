using System.Collections.Generic;
using UnityEngine;

namespace LastOrder
{
    public enum AmbientKind { FluorescentHum, FridgeHum, BasementDrone, Rain, TvStatic, BoilerRumble, RoomTone, Whisper, Thunder, Sting }

    public static class ProceduralAudio
    {
        const int Rate = 22050;
        static readonly Dictionary<AmbientKind, AudioClip> cache = new Dictionary<AmbientKind, AudioClip>();

        public static AudioClip Get(AmbientKind kind)
        {
            if (cache.TryGetValue(kind, out var clip) && clip != null) return clip;
            clip = Resources.Load<AudioClip>("Ambient/" + kind);
            if (clip == null) clip = Build(kind);
            cache[kind] = clip;
            return clip;
        }

        static AudioClip Build(AmbientKind kind)
        {
            var rng = new System.Random((int)kind * 7919 + 17);
            float seconds = kind == AmbientKind.Whisper ? 1.6f : kind == AmbientKind.Thunder ? 5f : kind == AmbientKind.Sting ? 2.5f : 6f;
            int n = (int)(Rate * seconds);
            var data = new float[n];
            float brown = 0f, pink0 = 0f, pink1 = 0f, pink2 = 0f, lp = 0f, lp2 = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                brown = Mathf.Clamp(brown + white * 0.02f, -1f, 1f) * 0.998f;
                pink0 = 0.99765f * pink0 + white * 0.0990460f;
                pink1 = 0.96300f * pink1 + white * 0.2965164f;
                pink2 = 0.57000f * pink2 + white * 1.0526913f;
                float pink = (pink0 + pink1 + pink2 + white * 0.1848f) * 0.2f;
                float s;

                switch (kind)
                {
                    case AmbientKind.FluorescentHum:
                        s = 0.22f * Mathf.Sin(2f * Mathf.PI * 100f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * 200f * t)
                            + 0.06f * Mathf.Sin(2f * Mathf.PI * 300f * t) + 0.05f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 100f * t)) + white * 0.015f;
                        break;
                    case AmbientKind.FridgeHum:
                        s = 0.25f * Mathf.Sin(2f * Mathf.PI * 50f * t) + 0.12f * Mathf.Sin(2f * Mathf.PI * 150f * t) * (0.8f + 0.2f * Mathf.Sin(t * 1.3f)) + brown * 0.3f;
                        break;
                    case AmbientKind.BasementDrone:
                        lp += (brown - lp) * 0.02f;
                        s = lp * 2.2f + 0.08f * Mathf.Sin(2f * Mathf.PI * 41.2f * t) * (0.6f + 0.4f * Mathf.Sin(t * 0.7f))
                            + 0.05f * Mathf.Sin(2f * Mathf.PI * 61.7f * t + Mathf.Sin(t * 0.33f) * 2f);
                        break;
                    case AmbientKind.Rain:
                        lp += (pink - lp) * 0.35f;
                        s = lp * 0.9f;
                        if (rng.NextDouble() < 0.0016) lp2 = (float)rng.NextDouble() * 0.5f;
                        lp2 *= 0.985f;
                        s += lp2 * white;
                        break;
                    case AmbientKind.TvStatic:
                        s = white * 0.35f + (rng.NextDouble() < 0.001 ? 0.6f : 0f) + 0.04f * Mathf.Sin(2f * Mathf.PI * 15734f * t);
                        break;
                    case AmbientKind.BoilerRumble:
                        lp += (brown - lp) * 0.05f;
                        lp2 += (pink - lp2) * 0.08f;
                        s = lp * 2.5f + lp2 * 0.6f * (0.7f + 0.3f * Mathf.Sin(t * 5.1f));
                        break;
                    case AmbientKind.RoomTone:
                        lp += (pink - lp) * 0.04f;
                        s = lp * 0.9f + 0.015f * Mathf.Sin(2f * Mathf.PI * 60f * t);
                        break;
                    case AmbientKind.Whisper:
                    {
                        float env = Mathf.Sin(Mathf.PI * t / seconds);
                        float syll = Mathf.Abs(Mathf.Sin(t * 9f)) * (0.6f + 0.4f * Mathf.Sin(t * 23f));
                        float hp = white - lp;
                        lp += (white - lp) * 0.2f;
                        s = hp * 0.5f * env * syll;
                        break;
                    }
                    case AmbientKind.Thunder:
                    {
                        float env = Mathf.Exp(-t * 0.9f) * (t < 0.08f ? t / 0.08f : 1f);
                        lp += (brown - lp) * 0.08f;
                        s = (lp * 3f + white * 0.08f * Mathf.Exp(-t * 6f)) * env;
                        break;
                    }
                    default:
                    {
                        float env = Mathf.Exp(-t * 1.4f) * Mathf.Clamp01(t * 30f);
                        float f = 70f + 30f * Mathf.Sin(t * 3f);
                        s = (0.4f * Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * f * 1.06f * t) + white * 0.25f) * env;
                        break;
                    }
                }
                data[i] = s;
            }

            if (kind != AmbientKind.Whisper && kind != AmbientKind.Thunder && kind != AmbientKind.Sting)
                data = Crossfade(data, Rate / 4);
            Normalize(data, 0.8f);

            var clip = AudioClip.Create("Proc_" + kind, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float[] Crossfade(float[] data, int length)
        {
            int n = data.Length - length;
            var result = new float[n];
            for (int i = 0; i < n; i++) result[i] = data[i];
            for (int i = 0; i < length; i++)
            {
                float k = i / (float)length;
                result[i] = data[i] * k + data[n + i] * (1f - k);
            }
            return result;
        }

        static void Normalize(float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (var v in data) max = Mathf.Max(max, Mathf.Abs(v));
            float k = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
        }
    }
}

using UnityEngine;

namespace LastOrder
{
    public static class SynthClips
    {
        const int Rate = 44100;

        static AudioClip panting;
        static AudioClip click;

        public static AudioClip Panting => panting != null ? panting : panting = MakePanting();
        public static AudioClip Click => click != null ? click : click = MakeClick();

        static AudioClip MakePanting()
        {
            const float cycle = 0.78f;
            int cycles = 4;
            int n = (int)(Rate * cycle * cycles);
            var data = new float[n];
            var rng = new System.Random(7);
            float low = 0f, band = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                int k = (int)(t / cycle);
                float phase = (t - k * cycle) / cycle;
                float jitter = 1f + 0.08f * Mathf.Sin(k * 2.3f);
                bool inhale = phase < 0.42f;
                float local = inhale ? phase / 0.42f : (phase - 0.42f) / 0.58f;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(local)) * (inhale ? 0.55f : 0.9f) * jitter;
                env *= env;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cutoff = inhale ? 0.18f : 0.1f;
                low += (white - low) * cutoff;
                band += (low - band) * 0.02f;
                float voiced = inhale ? 0f : 0.12f * Mathf.Sin(2f * Mathf.PI * 118f * t) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(local));
                data[i] = ((low - band) * 1.6f + voiced) * env;
            }
            int fade = Rate / 50;
            for (int i = 0; i < fade; i++)
            {
                float f = i / (float)fade;
                data[i] *= f;
                data[n - 1 - i] *= f;
            }
            var clip = AudioClip.Create("Panting", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip MakeClick()
        {
            int n = Rate / 20;
            var data = new float[n];
            var rng = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float snap = Mathf.Exp(-t * 900f) * (float)(rng.NextDouble() * 2.0 - 1.0);
                float body = Mathf.Exp(-t * 160f) * Mathf.Sin(2f * Mathf.PI * 1900f * t) * 0.4f;
                float second = t > 0.018f ? Mathf.Exp(-(t - 0.018f) * 1100f) * (float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f : 0f;
                data[i] = (snap + body + second) * 0.9f;
            }
            var clip = AudioClip.Create("FlashlightClick", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}

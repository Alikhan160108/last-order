using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastOrder
{
    /// <summary>
    /// ВРЕМЕННЫЕ звуки-заглушки, которые синтезируются кодом (синусы и шум), чтобы игра
    /// работала со звуком до появления настоящих записей. По ТЗ финальный звук нельзя
    /// делать ИИ — замени заглушки своими записями или лицензионными звуками в AudioLibrary.asset.
    /// </summary>
    public static class PlaceholderAudio
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        // Детерминированный «белый шум» без System.Random, чтобы звуки были одинаковыми при каждом запуске.
        static uint seed = 1;
        static float Noise()
        {
            seed = seed * 1664525u + 1013904223u;
            return (seed >> 8) / 8388608f - 1f;
        }

        static float Sin(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Saw(float hz, float t) => 2f * (hz * t - Mathf.Floor(hz * t + 0.5f));
        static float Tri(float hz, float t) => 2f * Mathf.Abs(Saw(hz, t)) - 1f;
        static float Midi(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);

        /// <summary>Создаёт клип, вычисляя каждый сэмпл функцией f(t, i).</summary>
        static AudioClip Make(string name, float seconds, Func<float, float> f)
        {
            if (cache.TryGetValue(name, out var cached) && cached != null) return cached;
            seed = (uint)name.GetHashCode();
            int count = Mathf.CeilToInt(seconds * Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create("PLACEHOLDER_" + name, count, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset; // иначе Unity выгрузит клип при смене сцены
            cache[name] = clip;
            return clip;
        }

        static float Env(float t, float decay) => Mathf.Exp(-t * decay);

        // --------- Игрок ---------

        public static AudioClip Heartbeat() => Make("Heartbeat", 0.6f, t =>
        {
            float lub = Sin(52f, t) * Env(t, 16f) + Sin(95f, t) * Env(t, 30f) * 0.4f;
            float t2 = t - 0.22f;
            float dub = t2 > 0 ? (Sin(60f, t2) * Env(t2, 20f) + Sin(110f, t2) * Env(t2, 35f) * 0.3f) * 0.75f : 0f;
            return (lub + dub) * 0.9f;
        });

        public static AudioClip Footstep()
        {
            float lp = 0f;
            return Make("Footstep", 0.2f, t =>
            {
                lp += 0.25f * (Noise() - lp);
                return lp * Env(t, 35f) * 1.4f + Sin(85f, t) * Env(t, 30f) * 0.5f;
            });
        }

        public static AudioClip Crunch()
        {
            float lp = 0f;
            return Make("Crunch", 0.45f, t =>
            {
                lp += 0.5f * (Noise() - lp);
                float burst = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 45f)), 8f); // серия «хрустов»
                return lp * burst * Env(t, 4f) * 0.8f;
            });
        }

        public static AudioClip Hit() => Make("Hit", 0.5f, t =>
            Noise() * Env(t, 14f) * 0.7f + Sin(58f, t) * Env(t, 7f) * 0.8f);

        // --------- Предметы ---------

        public static AudioClip Blip() => Make("Blip", 0.18f, t =>
            Sin(Mathf.Lerp(880f, 1320f, t / 0.18f), t) * Env(t, 18f) * 0.4f);

        public static AudioClip Paper()
        {
            float lp = 0f;
            return Make("Paper", 0.35f, t =>
            {
                float n = Noise();
                lp += 0.3f * (n - lp);
                return (n - lp) * Mathf.Sin(Mathf.PI * t / 0.35f) * 0.35f; // высокочастотный «шорох»
            });
        }

        public static AudioClip Jingle() => Make("Jingle", 0.7f, t =>
            (Sin(1568f, t) + Sin(2093f, t) * 0.6f + Sin(3136f, t) * 0.3f) * Env(t, 6f) * 0.2f);

        public static AudioClip Click() => Make("Click", 0.05f, t =>
            (Noise() * 0.5f + Sin(1200f, t)) * Env(t, 120f) * 0.6f);

        public static AudioClip Rattle()
        {
            float lp = 0f;
            return Make("Rattle", 0.45f, t =>
            {
                lp += 0.35f * (Noise() - lp);
                float local = t % 0.08f;
                return (lp * 1.5f + Sin(140f, local) * 0.4f) * Env(local, 60f) * Env(t, 3f);
            });
        }

        public static AudioClip Creak()
        {
            float lp = 0f;
            return Make("Creak", 0.9f, t =>
            {
                float hz = 170f + 50f * Mathf.Sin(t * 9f);
                lp += 0.2f * (Saw(hz, t) - lp);
                return lp * Mathf.Sin(Mathf.PI * t / 0.9f) * (0.6f + 0.4f * Mathf.Sin(t * 70f)) * 0.5f;
            });
        }

        public static AudioClip Grinder()
        {
            float lp = 0f;
            return Make("Grinder", 3f, t =>
            {
                lp += 0.4f * (Noise() - lp);
                float motor = Saw(118f, t) * 0.3f;
                float rattle = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 33f * t);
                float fade = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((3f - t) * 4f);
                return (lp * rattle + motor) * fade * 0.7f;
            });
        }

        public static AudioClip Hiss()
        {
            float lp = 0f;
            return Make("Hiss", 2f, t =>
            {
                float n = Noise();
                lp += 0.15f * (n - lp);
                return ((n - lp) * 0.35f + Sin(200f, t) * 0.08f) * (0.8f + 0.2f * Mathf.Sin(t * 6f));
            });
        }

        // --------- Монстр ---------

        public static AudioClip HeavyStep()
        {
            float lp = 0f;
            return Make("HeavyStep", 0.4f, t =>
            {
                lp += 0.12f * (Noise() - lp);
                return lp * Env(t, 18f) * 2f + Sin(45f, t) * Env(t, 12f) * 0.9f;
            });
        }

        public static AudioClip Breath()
        {
            float lp = 0f;
            return Make("Breath", 3.2f, t =>
            {
                lp += 0.06f * (Noise() - lp);
                float cycle = Mathf.Sin(Mathf.PI * t / 1.6f); // вдох–выдох, клип зациклен
                return lp * cycle * cycle * 2.2f + Saw(62f, t) * cycle * cycle * 0.05f;
            });
        }

        public static AudioClip Growl()
        {
            float lp = 0f;
            return Make("Growl", 1.3f, t =>
            {
                float hz = 68f + 12f * Mathf.Sin(t * 23f) + Noise() * 6f;
                lp += 0.3f * (Saw(hz, t) + Noise() * 0.3f - lp);
                return lp * Mathf.Sin(Mathf.PI * t / 1.3f) * 0.9f;
            });
        }

        public static AudioClip Scream()
        {
            float lp = 0f;
            return Make("Scream", 1.8f, t =>
            {
                float hz = t < 0.6f ? Mathf.Lerp(380f, 900f, t / 0.6f) : Mathf.Lerp(900f, 520f, (t - 0.6f) / 1.2f);
                lp += 0.4f * (Saw(hz, t) * 0.6f + Saw(hz * 1.01f, t) * 0.4f + Noise() * 0.3f - lp);
                return lp * Mathf.Sin(Mathf.PI * t / 1.8f) * 0.8f;
            });
        }

        public static AudioClip Static() => Make("Static", 0.25f, t => Noise() * Env(t, 10f) * 0.25f);

        // --------- Музыка ---------

        /// <summary>
        /// Простенький «джаз»-луп (электропиано + шагающий бас + щётки), 90 BPM, 4 такта × 2.
        /// Только заглушка: замени на свою композицию или лицензионный трек.
        /// </summary>
        public static AudioClip JazzLoop()
        {
            const float beat = 60f / 90f;
            int[][] chords =
            {
                new[] { 53, 57, 60, 64 }, // Dm9
                new[] { 53, 59, 64, 69 }, // G13
                new[] { 52, 55, 59, 62 }, // Cmaj9
                new[] { 49, 55, 58, 61 }  // A7(b9)
            };
            int[][] bass =
            {
                new[] { 38, 41, 45, 47 },
                new[] { 43, 47, 50, 49 },
                new[] { 48, 47, 45, 44 },
                new[] { 45, 49, 52, 51 }
            };
            float bar = beat * 4f;
            float length = bar * 8f;
            float lp = 0f;

            return Make("JazzLoop", length, t =>
            {
                int barIndex = (int)(t / bar) % 4;
                float inBar = t % bar;
                int beatIndex = (int)(inBar / beat);
                float inBeat = inBar % beat;

                // Электропиано: удар на 1 и на «и» второй доли (свинг).
                float compT = inBar < beat * 1.66f ? inBar : inBar - beat * 1.66f;
                float piano = 0f;
                foreach (int n in chords[barIndex])
                    piano += Sin(Midi(n), t) * (1f + 0.3f * Sin(5f, t));
                piano *= Env(compT, 1.6f) * 0.07f;

                // Шагающий бас — одна нота на долю.
                float b = Tri(Midi(bass[barIndex][beatIndex]), t) * Env(inBeat, 3f) * 0.28f;

                // Щётки: шорох на 2 и 4 доли + свинговые восьмые.
                lp += 0.5f * (Noise() - lp);
                float brush = (beatIndex % 2 == 1 ? Env(inBeat, 9f) * 0.08f : 0f)
                            + Env((inBeat + beat * 0.33f) % beat, 30f) * 0.03f;
                float drums = (Noise() - lp) * brush;

                return (float)Math.Tanh((piano + b + drums) * 1.4f) * 0.6f;
            });
        }
    }
}

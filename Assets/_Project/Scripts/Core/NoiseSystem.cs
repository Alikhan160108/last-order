using System;
using UnityEngine;

namespace LastOrder
{
    public enum NoiseKind { Footsteps, Heartbeat, Object }

    /// <summary>Один «звук» в мире: где, насколько далеко слышно и кто его издал.</summary>
    public struct NoiseEvent
    {
        public Vector3 Position;
        public float Radius;      // в метрах: дальше этого расстояния монстр не услышит
        public bool FromPlayer;
        public NoiseKind Kind;
    }

    /// <summary>
    /// Шина шума. Слепой монстр ничего не видит, он только подписан на это событие.
    /// Шаги, сердцебиение, кофемолка и т.д. вызывают Emit().
    /// </summary>
    public static class NoiseSystem
    {
        public static event Action<NoiseEvent> OnNoise;

        public static void Emit(Vector3 position, float radius, bool fromPlayer, NoiseKind kind)
        {
            if (radius <= 0f) return;
            OnNoise?.Invoke(new NoiseEvent { Position = position, Radius = radius, FromPlayer = fromPlayer, Kind = kind });
        }
    }
}

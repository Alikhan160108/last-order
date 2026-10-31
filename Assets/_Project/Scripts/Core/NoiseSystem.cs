using System;
using UnityEngine;

namespace LastOrder
{
    public enum NoiseKind { Footsteps, Heartbeat, Object }

    public struct NoiseEvent
    {
        public Vector3 Position;
        public float Radius;
        public bool FromPlayer;
        public NoiseKind Kind;
    }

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

using UnityEngine;
using UnityEngine.Rendering;

namespace LastOrder
{
    /// <summary>
    /// Фоновое освещение сцены. URP берёт его из ambientProbe (сферические гармоники),
    /// поэтому при смене цвета во время игры обновляем и цвет, и сам probe.
    /// </summary>
    public static class Ambient
    {
        public static void Apply(Color color)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = color;
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(color);
            RenderSettings.ambientProbe = probe;
        }
    }
}

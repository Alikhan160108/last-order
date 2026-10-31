using UnityEngine;
using UnityEngine.Rendering;

namespace LastOrder
{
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

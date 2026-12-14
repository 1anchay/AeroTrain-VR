using System.Linq;
using UnityEngine;

namespace AeroTrain
{
    public sealed class EnvironmentProfile : ScriptableObject
    {
        public const string Clear = "clear-day";
        public string id = Clear, version = "1.0", title, timeOfDay;
        public int order;
        [Min(0)] public float sunlight = 1.22f;
        [Range(1000, 12000)] public float kelvin = 5600;
        public float sunElevation = 40, sunBearing = -43;
        [Range(0, 1)] public float cloudCover;
        public Color ambientSky, ambientEquator, ambientGround, fogColor;
        [Min(0)] public float fogDensity = .01f;
        [Min(1)] public float visualRange = 145;
        public Texture2D sky;
        public float skyExposure = .92f, skyRotation = 82;
        public Color pavementTint = Color.white;
        [Range(0, 1)] public float pavementGloss = 1, reflections = .68f;
        [Range(0, 1)] public float wind = .19f, birds = .09f, industry = .15f;
        [Range(0, 4)] public float swayDegrees = .5f;
        [Min(0)] public float swaySpeed = .65f;

        public static EnvironmentProfile[] Load() => Resources.LoadAll<EnvironmentProfile>("Environments")
            .OrderBy(p => p.order).ToArray();

        public static EnvironmentProfile Find(string id) =>
            string.IsNullOrEmpty(id) ? null : Resources.Load<EnvironmentProfile>("Environments/" + id);
    }
}

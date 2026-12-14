
using UnityEngine;

namespace AeroTrain
{
    // Fictional terrain. Coordinates and heights are Unity metres.
    public static class OpenRegionLayout
    {
        public const int Minimum = -450, Size = 1000, SectorSize = 250, Samples = 128;
        public const float WaterHeight = -.82f;
        public const float Crossing = 92;
        public static readonly Vector2 Yard = new(224, 120), Town = new(-157, 145), Farm = new(-195, -170);
        public static readonly Vector2[][] Roads =
        {
            new[] { new Vector2(-335, 170), new Vector2(-190, 170), new Vector2(-120, 151),
                new Vector2(-75, 110), new Vector2(-43, Crossing), new Vector2(206, Crossing), new Vector2(316, Crossing),
                new Vector2(383, 122), new Vector2(505, 174) },
            new[] { new Vector2(-37, 26), new Vector2(-43, Crossing) },
            new[] { new Vector2(-320, -292), new Vector2(-211, -178), new Vector2(-180, -122),
                new Vector2(-158, -58), new Vector2(-157, 40), new Vector2(-157, 165) }
        };

        public static float River(float z) => 105 + 24 * Mathf.Sin((z - Crossing) / 85) + 12 * Mathf.Sin((z - Crossing) / 39);
        public static float HalfRiver(float z) => 7.5f + 2.4f * Mathf.Cos((z - Crossing) / 59);

        public static float Elevation(float x, float z)
        {
            var p = new Vector2(x, z);
            float hills = Mathf.Pow(Mathf.PerlinNoise(x / 195 + 9, z / 225 + 31), 1.65f) * 55;
            hills += Mathf.PerlinNoise(x / 51 + 14, z / 48 + 11) * 4.5f;
            // Extend the skyline with broad, staggered ridges. Reduce the height
            // at the river mouth instead of cutting a vertical notch in the hills.
            float ridgeDistance = Vector2.Distance(p, new Vector2(50, 50));
            if (ridgeDistance > 385)
            {
                float broad = Mathf.PerlinNoise(x / 225 + 19, z / 205 + 21);
                float spur = Mathf.PerlinNoise(x / 95 + 8, z / 113 + 35);
                float mouth = Mathf.SmoothStep(0, 1, (Mathf.Abs(x - River(z)) - 3) / 193);
                hills += Mathf.SmoothStep(0, 1, (ridgeDistance - 385) / 290) *
                    (11 + broad * 51 + spur * 23) * mouth;
            }
            float district = Mathf.Min(Mathf.Min(Weight(p, Yard, 64, 130), Weight(p, Town, 66, 135)), Weight(p, Farm, 75, 145));
            float core = Weight(p, new Vector2(0, 25), 75, 115);
            float road = Mathf.SmoothStep(0, 1, (RoadDistance(p) - 7) / 45);
            float land = Mathf.Lerp(-.075f, hills, Mathf.Min(Mathf.Min(district, core), road));
            // Keep the waterline close to the collision volume. The floodplain and the
            // channel have independent profiles so high hills cannot form vertical banks.
            float bank = Mathf.Abs(x - River(z)) - HalfRiver(z);
            float terrace = Mathf.SmoothStep(0, 1, (bank - 8) / 62);
            float valley = Mathf.Lerp(-.075f, land, terrace);
            return Mathf.Lerp(-3.3f, valley, Mathf.SmoothStep(0, 1, (bank + 4.5f) / 6.5f));
        }

        public static float RoadDistance(Vector2 position)
        {
            float distance = float.PositiveInfinity;
            foreach (var road in Roads)
            for (int i = 1; i < road.Length; i++)
            {
                Vector2 a = road[i - 1], segment = road[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(position - a, segment) / segment.sqrMagnitude);
                distance = Mathf.Min(distance, Vector2.Distance(position, a + segment * t));
            }
            return distance;
        }

        public static float Weight(Vector2 a, Vector2 b, float inner, float outer) =>
            Mathf.SmoothStep(0, 1, (Vector2.Distance(a, b) - inner) / (outer - inner));

        public static bool InRegion(Vector3 point) =>
            point.x >= Minimum && point.z >= Minimum && point.x <= Minimum + Size && point.z <= Minimum + Size;
    }
}

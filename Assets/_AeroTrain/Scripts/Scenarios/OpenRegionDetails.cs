
using UnityEngine;
using UnityEngine.Rendering;

namespace AeroTrain
{
    internal sealed partial class OpenRegion
    {
        Material tyreMarks, oldOil, fractures;

        void DressRegionDetails(Vector2 yard, Vector2 town, Vector2 farm)
        {
            var surface = Resources.Load<Material>("Visual14/Wear");
            if (surface != null)
            {
                tyreMarks = MaterialCopy(surface);
                tyreMarks.SetColor("_Tone", new Color(.078f, .067f, .058f, .61f));
                oldOil = MaterialCopy(surface);
                fractures = MaterialCopy(surface);
                fractures.SetColor("_Tone", new Color(.035f, .030f, .025f, .76f));
                fractures.SetFloat("_Fractures", 1);
                oldOil.SetColor("_Tone", new Color(.027f, .020f, .015f, .53f));
            }

            for (int i = 0; i < 3; i++)
            {
                float offset = i * 11;
                Place("barrel_03", yard + new Vector2(16 + offset, 21), 17 + 97 * i, y: .045f);
                Place("plastic_container", yard + new Vector2(17 + offset, 21), 35 + 17 * i, y: .045f);
                Place("metal_toolbox", yard + new Vector2(-4 + offset, -12.4f), -47, y: .048f);
                LayWear(yard + new Vector2(-35 + offset, -14), new Vector2(2.2f, 9.2f), 90, .052f, tyreMarks);

                var street = town + new Vector2(-4.4f, -42 + i * 18);
                Place("water_manhole_cover", street, 0, .9f, y: .04f);
                Place("fire_hydrant", street + new Vector2(-1.4f, 2.4f), 90, y: .015f);
                Place("utility_box_01", street + new Vector2(-3.9f, 4), 92, y: 0);
                LayWear(street + new Vector2(2.7f, 2), new Vector2(.76f, 1.8f), 29 * i, .050f, oldOil);
            }

            Place("utility_box_01", new Vector2(21.3f, 12.35f), 165, .76f, y: .05f);
            Place("metal_toolbox", new Vector2(23.8f, 11.6f), 20, y: .05f);
            Place("garden_hose_wall_mounted_01", new Vector2(36.7f, 38.4f), 90, .73f, y: .7f);
            Place("wine_barrel_01", farm + new Vector2(-8.1f, 4.7f), 90, y: -.022f);
            Place("wine_barrel_01", farm + new Vector2(-8.6f, 2.4f), 137, y: -.022f);
            Place("plastic_crate_02", farm + new Vector2(-6.9f, 6), 115, y: -.024f);
            Place("garden_hose_wall_mounted_01", farm + new Vector2(9.4f, -2.2f), 180, y: 1.1f);
            LayWear(farm + new Vector2(-6.8f, -1.2f), new Vector2(1.7f, 5), 4, -.05f, tyreMarks);

            LayWear(new Vector2(-61, 99.8f), new Vector2(4.4f, 6), 69, .009f, fractures);
            LayWear(new Vector2(-157, 125), new Vector2(2.4f, 6), 0, .051f, fractures);
            LayWear(yard + new Vector2(-4, -18), new Vector2(3.1f, 5), 71, .052f, fractures);

            float crossing = OpenRegionLayout.Crossing, middle = OpenRegionLayout.River(crossing);
            for (int i = -1; i <= 1; i += 2)
            {
                Place("concrete_road_barrier", new Vector2(middle + i * 17, crossing - 4.7f), 90, .87f, y: .008f);
                Place("water_manhole_cover", new Vector2(middle + i * 18, crossing + 3.2f), 90, .85f, y: .006f);
                Place("Visual14/namaqualand_boulder_05", new Vector2(middle + i * 12.2f, crossing + 6.7f), 93, .66f, y: -.71f);
            }
            if (quality == 0) return;
            DressWildlife(town, farm);
        }

        void DressWorkshop(Vector2 center)
        {
            for (int i = -1; i <= 1; i++)
            {
                float z = i * 4.8f;
                Place("barrel_03", center + new Vector2(6.8f, z -.8f), 15 + i * 36, y: .052f);
                Place("plastic_container", center + new Vector2(6.1f, z -.95f), 34, y: .052f);
                Place("utility_box_01", center + new Vector2(-7.3f, z), 90, .77f, y: 1.1f);
                Place("metal_toolbox", center + new Vector2(5.2f, z - 1.4f), 72, y: .052f);
                Place("pipe_wrench", center + new Vector2(5.4f, z - 1.5f), i * 71, y: .06f);
            }
            Place("painted_wooden_bench", center + new Vector2(-6.6f, 6.9f), 90, y: .055f);
            Place("bench_vice_01", center + new Vector2(-6.38f, 6.8f), 50, .79f, y: .50f);
            Place("garden_hose_wall_mounted_01", center + new Vector2(7.5f, -6.2f), -90, .82f, y: 1.16f);
            foreach (float z in new[] { -3.4f, 4.65f })
            {
                var fan = Place("ceiling_fan", center + new Vector2(1.7f, z), 0, .66f, y: 5.4f);
                Transform rotor = fan != null ? fan.transform.Find("Rotor") : null;
                if (rotor != null) wildlife?.AddFan(rotor);
                Place("caged_hanging_light", center + new Vector2(-1.1f, z), 81, .78f, y: 4.65f);
            }
            var wear = Resources.Load<Material>("Visual14/Wear");
            if (wear != null) LayWear(center + new Vector2(-1.8f, 4.4f), new Vector2(1.65f, 5.5f), 12, .069f, wear);
        }

        void LayWear(Vector2 center, Vector2 size, float angle, float height, Material material)
        {
            if (material == null) return;
            Vector3 at = new(center.x, height, center.y);
            Quaternion turn = Quaternion.Euler(0, angle, 0);
            Vector3 right = turn * Vector3.right * (size.x * .5f);
            Vector3 front = turn * Vector3.forward * (size.y * .5f);
            var vertices = new[] { at-right-front, at+right-front, at-right+front, at+right+front };
            var patch = Geometry("След эксплуатации", vertices, new[] { 0, 2, 1, 1, 2, 3 }, material, false,
                new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one });
            patch.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        void AddVehicleSound(GameObject vehicle)
        {
            var clip = Resources.Load<AudioClip>("WorldAudio/Equipment");
            if (clip == null) return;
            var sound = vehicle.AddComponent<AudioSource>();
            sound.clip = clip;
            sound.loop = true;
            sound.spatialBlend = 1;
            sound.minDistance = 1.6f;
            sound.maxDistance = 33;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.volume = OperatorPreferences.AmbienceVolume * .26f;
            sound.Play();
        }

        void DressWildlife(Vector2 town, Vector2 farm)
        {
            for (int i = 0; i < (quality == 3 ? 9 : 6); i++)
            {
                var bird = Place("PigeonFlight", new Vector2(70, 195), scale: 1.13f, y: 45);
                if (bird != null) wildlife.AddBird(bird.transform);
            }
            for (int i = 0; i < 5; i++)
            {
                var point = town + new Vector2(-7.2f + i * .48f, -21.4f + Mathf.Sin(i * 83) * 1.25f);
                Place("PigeonIdle", point, i * 83 - 22);
            }
            for (int i = 0; i < 5; i++)
            {
                var point = farm + new Vector2(-10 + 1.2f * i, -3.2f + Mathf.Sin(i * 91) * 1.35f);
                Place("PigeonIdle", point, i * 64);
            }
        }
    }
}

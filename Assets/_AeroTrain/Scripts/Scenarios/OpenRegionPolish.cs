
using UnityEngine;
using UnityEngine.Rendering;
using Rng = System.Random;

namespace AeroTrain
{
    internal sealed partial class OpenRegion
    {
        Transform DetailCell(Vector2 point)
        {
            var key = new Vector2Int(Mathf.FloorToInt(point.x / DetailSize), Mathf.FloorToInt(point.y / DetailSize));
            if (detailCells.TryGetValue(key, out var existing)) return existing;
            var cell = new GameObject($"Подлесок {key.x}, {key.y}").transform;
            cell.SetParent(root, false);
            cell.gameObject.SetActive(false);
            detailCells.Add(key, cell);
            sectors.Add(new Sector { Minimum = new Vector2(key.x * DetailSize, key.y * DetailSize), Details = cell });
            return cell;
        }

        static readonly Vector2[] Groves = { new(-21, 233), new(10, 274), new(-64, 174), new(163, 280), new(188, 236) };

        void BuildForestGrove(int x, int z, Rng random)
        {
            for (int grove = 0; grove < Groves.Length; grove++)
            {
                Vector2 center = Groves[grove];
                Vector2 minimum = new(x, z);
                Vector2 nearest = Vector2.Max(minimum, Vector2.Min(center, minimum + Vector2.one * OpenRegionLayout.SectorSize));
                if ((nearest - center).sqrMagnitude > 55 * 55) continue;
                for (int i = 0; i < (quality is 0 or 4 ? 136 : 245); i++)
                {
                    float heading = Range(random, 0, Mathf.PI * 2);
                    float radius = Mathf.Sqrt(Range(random, 0, 1)) * (grove % 2 == 0 ? 49 : 42);
                    Vector2 point = center + new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)) * radius;
                    if (point.x < x || point.x >= x + OpenRegionLayout.SectorSize || point.y < z || point.y >= z + OpenRegionLayout.SectorSize) continue;
                    if (!AllowsPlants(point, 11) || point.x is > 40 and < 66 && point.y is > 143 and < 237) continue;
                    if (Vector2.Distance(point, new Vector2(18, 211)) < 14 || Vector2.Distance(point, new Vector2(-32, 259)) < 12) continue;
                    string tree = radius < 34 && (i % 5 is 1 or 2 or 3) ?
                        (i % 5 == 1 ? "Polish/fir_sapling" : "Polish/fir_sapling_medium") :
                        i % 3 == 0 ? "tree_small_02" : "WorldKit/tree";
                    Place(tree, point, heading * Mathf.Rad2Deg, Range(random, .89f, 1.76f));
                }
            }

            var close = new Vector2(43, 232);
            if (close.x < x || close.x >= x + OpenRegionLayout.SectorSize || close.y < z || close.y >= z + OpenRegionLayout.SectorSize) return;
            for (int i = 0; i < 140; i++)
            {
                var point = close + new Vector2(Range(random, -24, 21), Range(random, -19, 22));
                if (!AllowsPlants(point, 6)) continue;
                string detail = (i % 9) switch
                {
                    0 => "Polish/shrub_02", 1 => "dead_tree_trunk", 2 => "tree_stump_01",
                    3 => "Visual14/namaqualand_boulder_05", 4 => "Visual14/dandelion_01",
                    5 => "Polish/grass_bermuda_01", 6 => "Polish/weed_plant_02",
                    _ => "fern_02"
                };
                var item = Place(detail, point, Range(random, 0, 360), Range(random, .38f, 1.32f), DetailCell(point));
                if (i % 7 == 0 && item != null) wildlife?.AddPlant(item.transform, i * .41f);
            }
        }

        void PlantOnBank(string model, Vector2 point, int side, float yaw, float scale)
        {
            if (model.StartsWith("Polish/", System.StringComparison.Ordinal))
            {
                // Poly Haven grass_medium_01 contains a whole 5.6 m patch. Its outer
                // tufts must stay on the dry shelf, including on bends in the river.
                scale = Mathf.Min(scale, model is "Polish/grass_medium_01" or "Polish/shrub_02" ? .86f : 1.25f);
                float halfWidth = model switch
                {
                    "Polish/grass_medium_01" => 2.81f, "Polish/shrub_02" => 3.04f,
                    "Polish/weed_plant_02" => 1.07f, _ => .85f
                };
                float center = OpenRegionLayout.River(point.y);
                float clearance = OpenRegionLayout.HalfRiver(point.y) + .28f + halfWidth * scale * 1.25f;
                point.x = center + side * Mathf.Max(clearance, side * (point.x - center));
                if ((point - new Vector2(121, 174)).sqrMagnitude < 12.25f) return;
            }
            Place(model, point, yaw, scale, DetailCell(point));
        }

        void DressValley()
        {
            var random = new Rng(711);
            // Follow the river's actual bends. The bridge approaches stay clear.
            for (int bank = -1; bank <= 1; bank += 2)
            for (int z = -264; z < 427; z += 5)
            {
                float along = z + Range(random, -2, 2);
                if (Mathf.Abs(along - OpenRegionLayout.Crossing) < 13) continue;
                float edge = OpenRegionLayout.River(along) + bank * OpenRegionLayout.HalfRiver(along);
                var point = new Vector2(edge + bank * Range(random, 4, 12), along);
                if (OpenRegionLayout.RoadDistance(point) < 8 || !OutsideRiverLaunch(point)) continue;
                if (random.NextDouble() > .27)
                {
                    string species = random.Next(3) == 0 ? "Polish/fir_sapling_medium" : "WorldKit/tree";
                    Place(species, point, Range(random, 0, 360), Range(random, .72f, 1.42f));
                }
                if (quality == 0) continue;
                for (int k = 0; k < 3; k++)
                {
                    var bankPoint = new Vector2(edge + bank * Range(random, 1.3f, 4), along + Range(random, -2, 2));
                    string model = k == 0 ? "Visual14/namaqualand_boulder_05" :
                        k == 1 ? "Polish/shrub_02" : "Polish/grass_medium_01";
                    PlantOnBank(model, bankPoint, bank, Range(random, 0, 360), Range(random, .75f, 1.45f));
                }
            }

            // Alternate dense and open sections rather than planting in regular rows.
            var edgeRng = new Rng(2048);
            for (int clump = 0; clump < (quality is 0 or 4 ? 65 : 122); clump++)
            {
                float z = Range(edgeRng, -170, 350);
                int side = clump % 2 == 0 ? -1 : 1;
                float distance = Range(edgeRng, 9, 43);
                int count = edgeRng.Next(4, 10);
                for (int i = 0; i < count; i++)
                {
                    float along = z + Range(edgeRng, -8, 8);
                    float offset = distance + Range(edgeRng, -5, 5);
                    float x = OpenRegionLayout.River(along) + side * (OpenRegionLayout.HalfRiver(along) + offset);
                    var p = new Vector2(x, along);
                    if (!AllowsPlants(p, 9) || Mathf.Abs(along - OpenRegionLayout.Crossing) < 21) continue;
                    string tree = i % 4 == 0 ? "WorldKit/tree" :
                        i % 4 == 1 ? "Polish/fir_sapling" : "Polish/fir_sapling_medium";
                    Place(tree, p, Range(edgeRng, 0, 360), Range(edgeRng, .98f, 1.92f));
                }
            }
            if (quality is 2 or 3)
            for (int n = 0; n < 93; n++)
            {
                float z = Range(edgeRng, 106, 278);
                int side = n % 2 == 0 ? -1 : 1;
                for (int i = 0; i < 4; i++)
                {
                    float along = z + Range(edgeRng, -2.3f, 2.3f);
                    float x = OpenRegionLayout.River(along) + side * (OpenRegionLayout.HalfRiver(along) + Range(edgeRng, -.65f, 2.8f));
                    var p = new Vector2(x, along);
                    if ((p - new Vector2(121, 174)).sqrMagnitude < 16) continue;
                    PlantOnBank(i == 0 ? "Visual14/namaqualand_boulder_05" : "Polish/grass_medium_01", p, side,
                        Range(edgeRng, 0, 360), i == 0 ? Range(edgeRng, .25f, 1.6f) : Range(edgeRng, .39f, .79f));
                }
            }

            // Grasses, small plants and stone clusters on the low shelves around the bend.
            if (quality > 0)
            for (int cluster = 0; cluster < 95; cluster++)
            {
                float z = Range(random, 140, 224);
                int side = cluster % 2 == 0 ? 1 : -1;
                float offset = Range(random, .7f, 13);
                for (int k = 0; k < 6; k++)
                {
                    float along = z + Range(random, -1.5f, 1.5f);
                    float edge = OpenRegionLayout.River(along) + side * OpenRegionLayout.HalfRiver(along);
                    var point = new Vector2(edge + side * (offset + Range(random, -.58f, .58f)), along);
                    if ((point - new Vector2(121, 174)).sqrMagnitude < 3.5f * 3.5f) continue;
                    string asset = k == 0 && offset > 6 && OutsideRiverLaunch(point) ? "Polish/shrub_02" :
                        k == 1 ? "Polish/weed_plant_02" : k == 2 ? "Visual14/dandelion_01" : "Polish/grass_bermuda_01";
                    PlantOnBank(asset, point, side, Range(random, 0, 360), Range(random, .72f, 1.32f));
                }
            }

            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 0; i < 8; i++)
                {
                    float z = 87 + i * 9.2f;
                    var point = new Vector2(-157 + side * (i % 2 == 0 ? 23 : 8.1f), z);
                    Place(i % 2 == 0 ? "WorldKit/tree" : "Polish/fir_sapling_medium", point, 83 * i, Range(random, .75f, 1.25f));
                    for (int j = 0; j < 4; j++)
                    {
                        var shrub = point + new Vector2(side * .6f, j * .83f - 1.25f);
                        Place("Polish/shrub_02", shrub, i * 97 + j * 11, .56f, DetailCell(shrub));
                    }
                }
                for (int i = 0; i < 18; i++)
                {
                    var tree = new Vector2(-47 + i * 6.7f, side > 0 ? 64 + Range(random, -4, 4) : -34 + Range(random, -4, 4));
                    if (OpenRegionLayout.RoadDistance(tree) < 8) continue;
                    Place(i % 3 == 0 ? "WorldKit/tree" : "Polish/fir_sapling_medium", tree, i * 77, Range(random, .92f, 1.84f));
                }
            }
        }

        void DressPolish(Vector2 yard, Vector2 town, Vector2 farm)
        {
            for (int side = 0; side < 2; side++)
            for (int i = 0; i < 4; i++)
            {
                Vector2 mail = town + new Vector2(side == 0 ? -6.8f : 4.8f, -39 + 18 * i);
                Place("Polish/mailbox", mail, side == 0 ? 90 : -90, .89f, y: 0);
                Place("Polish/planter_box_01", mail + new Vector2(side == 0 ? -1.6f : 1.6f, -3), 90, .88f, y: 0);
                if (i % 2 == 0) Place("Polish/planter_pot_clay", mail + new Vector2(side == 0 ? -3.2f : 3.2f, -3.4f), 4, .82f, y: 0);
                if (i % 2 == 1) Place("Polish/farm-gate", mail + new Vector2(side == 0 ? -4 : 4, 4), 90, .8f, y: 0);
            }

            for (int i = 0; i < 4; i++)
            {
                Place("Polish/hay-bale-stack", farm + new Vector2(-28 - i * 5, 14 - 2 * i), 69 + 51 * i, .84f + .07f * i);
                Place("Polish/farm-gate", farm + new Vector2(-36 + i * 5, -12.9f), 90, 1);
                Place("Polish/wooden-pallet", farm + new Vector2(-7 + 1.35f * i, 9.5f), i * 16);
                Place("Polish/traffic-cone", yard + new Vector2(-26 + i * 3.8f, -16), i * 46, .8f, y: .045f);
            }

            Place("Polish/planter_pot_clay", farm + new Vector2(6.6f, 4.5f), 70, .83f);
            Place("Polish/farm-trailer", farm + new Vector2(-13.1f, 12.5f), 162, .86f);
            AddLooseProp("Polish/traffic-cone", new Vector2(21.3f, 15.1f), .37f);
            AddLooseProp("Polish/cardboard_box_01", new Vector2(36.8f, 38.6f), .51f);
            Place("Polish/power_box_01", new Vector2(22.8f, 36.3f), 165, .86f, y: .04f);
            if (wildlife == null) return;
            foreach (Vector2 center in new[] { town + new Vector2(4, -26), farm + new Vector2(-8, -4), new Vector2(39, 222) })
                for (int i = 0; i < 3; i++)
                {
                    Vector2 loc = center + new Vector2(i * .83f, i * .51f);
                    var butterfly = Place("Polish/butterfly", loc, scale: .13f);
                    if (butterfly != null) wildlife.AddButterfly(butterfly.transform);
                }
        }

        void DressWorkshopPolish(Vector2 center)
        {
            bool maintenance = center.x < OpenRegionLayout.Yard.x + 10;
            for (int i = 0; i < 3; i++)
            {
                Vector2 station = center + new Vector2(maintenance ? 6.14f : -5.8f, -3.4f + i * 3.4f);
                Place("Polish/wooden-pallet", station, 90 + 8 * i, .86f, y: .053f);
                Place("Polish/cardboard_box_01", station + new Vector2(.1f, .52f), i * 35, .9f, y: .20f);
                Place("Polish/power_box_01", station + new Vector2(maintenance ? 1.12f : -1.35f, .3f),
                    maintenance ? -90 : 90, .82f, y: 1.14f);
                Place("Polish/bolt_cutters_01", station + new Vector2(-.33f, -.3f), -47, .78f, y: .20f);
            }
        }

        void AddLooseProp(string id, Vector2 point, float mass)
        {
            var item = Place(id, point, 19, .9f, y: .12f);
            if (item == null || !item.TryGetComponent(out Collider contact)) return;
            var prop = item.AddComponent<Rigidbody>();
            prop.mass = mass;
            prop.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            prop.interpolation = RigidbodyInterpolation.Interpolate;
            var rubber = new PhysicsMaterial("Лёгкие учебные обозначения")
            { staticFriction = .62f, dynamicFriction = .54f, bounciness = .22f };
            owned.Add(rubber);
            contact.sharedMaterial = rubber;
        }
    }
}

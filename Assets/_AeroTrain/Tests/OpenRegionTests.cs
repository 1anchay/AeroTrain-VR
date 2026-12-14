
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AeroTrain.Tests
{
    public sealed class OpenRegionTests
    {
        [Test]
        public void FloodplainKeepsShoreAndRiverStartClearOfSteepBanks()
        {
            for (int z = -440; z < 540; z += 4)
            {
                float river = OpenRegionLayout.River(z);
                float width = OpenRegionLayout.HalfRiver(z);
                Assert.That(OpenRegionLayout.Elevation(river, z), Is.LessThan(OpenRegionLayout.WaterHeight));
                foreach (int side in new[] { -1, 1 })
                    Assert.That(OpenRegionLayout.Elevation(river + side * (width + 4), z), Is.InRange(-.1f, .1f));
            }
            var start = FlightWorld.Starts(FlightSite.OpenRegion)[4].Position;
            Assert.That(OpenRegionLayout.Elevation(start.x, start.z), Is.GreaterThan(OpenRegionLayout.WaterHeight + .5f));
        }

        [UnityTest]
        public IEnumerator RegionLoadsFiveStartsWithContinuousGroundAndTwoAccessibleHangars()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press("Открытый регион");
            Press("Старт · Тренировочный перрон");
            Press("Аккумулятор · 100%");
            Press("Аккумулятор · 16%");
            Press("Начать полёт");
            yield return null;
            yield return new WaitForFixedUpdate();

            Assert.That(FlightWorld.Starts(FlightSite.OpenRegion).Length, Is.EqualTo(5));
            var root = GameObject.Find("AeroTrain Open Region");
            Assert.That(root, Is.Not.Null);
            Assert.That(root.GetComponentsInChildren<MeshCollider>().Count(c => c.name.StartsWith("Рельеф ")), Is.EqualTo(16));
            var terrain = root.GetComponentsInChildren<MeshRenderer>().First(r => r.name.StartsWith("Рельеф "));
            var cover = terrain.sharedMaterial.GetTexture("_Canopy") as Texture2D;
            Assert.That(cover, Is.Not.Null);
            Assert.That(cover.width, Is.EqualTo(1024));
            Assert.That(cover.isReadable, Is.False, "The CPU copy must be released after upload");
            Assert.That(terrain.sharedMaterial.GetTexture("_Shingle"), Is.Not.Null);
            var water = GameObject.Find("Река Заречная").GetComponent<MeshRenderer>();
            Assert.That(water.sharedMaterial.shader.isSupported, Is.True);
            Assert.That(water.sharedMaterial.GetFloat("_ScreenReflection"), Is.EqualTo(1));
            var ui = Object.FindAnyObjectByType<TrainingInterface>();
            var flight = Object.FindAnyObjectByType<DroneFlightController>();
            Assert.That(ui.onboard.enabled && ui.onboard.farClipPlane >= 900, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1), "An industrial start must remain flyable beyond the legacy bounds");
            Assert.That(flight.UnlimitedEnergy, Is.True);
            Assert.That(flight.transform.position.x, Is.EqualTo(221).Within(.35f));
            Assert.That(Physics.Raycast(new Vector3(105, 4, 92), Vector3.down, out var bridge, 5,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(bridge.collider.name, Is.EqualTo("Асфальтовая дорога"));
            Assert.That(bridge.point.y, Is.EqualTo(0).Within(.02f));

            foreach (float x in new[] { -200.03f, -200f, -199.97f, 49.97f, 50f, 50.03f })
            {
                Assert.That(Physics.Raycast(new Vector3(x, 90, 295), Vector3.down, out var land, 100,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True);
                Assert.That(land.collider.name, Does.StartWith("Рельеф "));
            }

            var hangars = root.GetComponentsInChildren<MeshCollider>().Where(c => c.transform.parent?.parent?.name == "open-hangar").ToArray();
            var lighting = Resources.Load<OpenRegionProbeLighting>("OpenRegion/HangarIndirect");
            Assert.That(lighting != null && lighting.Valid, Is.True);
            var outdoor = Resources.Load<OpenRegionOutdoorLighting>("OpenRegion/Polish/OutdoorLight");
            Assert.That(outdoor != null && outdoor.Valid, Is.True);
            Vector3 bridgeProbe = new(104, 1, 92);
            Assert.That(outdoor.Sample(bridgeProbe, 0)[0, 0], Is.GreaterThan(outdoor.Sample(bridgeProbe, 2)[0, 0]));
            float day = lighting.Sample(new Vector3(0, 1, 0), 0)[0, 0];
            float night = lighting.Sample(new Vector3(0, 1, 0), 7)[0, 0];
            Assert.That(Mathf.Abs(day - night), Is.GreaterThan(.02f));
            Assert.That(lighting.Sample(OpenRegionProbeLighting.Origin, 0)[0, 0],
                Is.GreaterThan(lighting.Sample(OpenRegionProbeLighting.Origin, 7)[0, 0]));
            Assert.That(root.GetComponentsInChildren<MeshRenderer>().Count(r =>
                r.lightProbeUsage == UnityEngine.Rendering.LightProbeUsage.CustomProvided), Is.GreaterThan(30));
            Assert.That(hangars.Length, Is.EqualTo(2));
            foreach (var hall in hangars)
            {
                Vector3 center = hall.bounds.center;
                Vector3 entry = new(center.x, hall.bounds.min.y + 2.4f, hall.bounds.min.z - 1);
                Assert.That(hall.Raycast(new Ray(entry, Vector3.forward), out _, hall.bounds.extents.z + 1), Is.False);
                var roof = new Vector3(center.x, hall.bounds.max.y + 2, center.z);
                Assert.That(hall.Raycast(new Ray(roof, Vector3.down), out _, 6), Is.True);
            }
            var crate = root.GetComponentsInChildren<Rigidbody>().Single(item => item.name == "plastic_crate_02");
            Assert.That(crate.isKinematic, Is.False);
            Assert.That(crate.GetComponent<BoxCollider>(), Is.Not.Null);
            Press("Камера");
            Press("Камера");
            yield return null;
            Assert.That(ui.onboard.targetTexture, Is.Not.Null);
        }

        static void Press(string caption) =>
            Object.FindObjectsByType<Button>().Single(button => button.name == caption).onClick.Invoke();
    }
}

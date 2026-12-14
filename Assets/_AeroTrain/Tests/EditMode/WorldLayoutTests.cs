using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AeroTrain.Tests
{
    public sealed class WorldLayoutTests
    {
        [Test]
        public void IndustrialProfilesPreserveEnergyAndControlChangesOnlySupportDemand()
        {
            var profiles = EnvironmentProfile.Load();
            Assert.That(profiles.Length, Is.EqualTo(4));
            var fog = EnvironmentProfile.Find("morning-fog");
            var day = EnvironmentProfile.Find(EnvironmentProfile.Clear);
            Assert.That(fog.visualRange, Is.LessThan(day.visualRange));
            Assert.That(fog.fogDensity, Is.GreaterThan(day.fogDensity));
            var scenario = Resources.Load<ScenarioDefinition>("Scenarios/IndustrialVisibility");
            var baseline = new TrainingSession(scenario, environment: day);
            var control = new TrainingSession(scenario, controlMode: true, environment: fog);
            foreach (var session in new[] { baseline, control })
            {
                session.Prepare();
                session.StartOrResume();
                session.Tick(2.5);
            }
            Assert.That(control.Difficulty.supportDemand, Is.GreaterThan(baseline.Difficulty.supportDemand));
            Assert.That(control.Difficulty.disturbances, Is.EqualTo(baseline.Difficulty.disturbances));
            Assert.That(control.Reading.energyWh, Is.EqualTo(baseline.Reading.energyWh));
            Assert.That(control.Reading.celsius, Is.EqualTo(baseline.Reading.celsius));
        }

        [Test]
        public void TrainingGroundHasLocationPreviewAndValidWorldAssets()
        {
            var location = TrainingLocation.Find("training-ground");
            Assert.That(location, Is.Not.Null);
            Assert.That(location.IsAvailable, Is.True);
            Assert.That(location.preview, Is.Not.Null);
            Assert.That(location.preview.width, Is.GreaterThanOrEqualTo(1024));

            var scene = EditorSceneManager.OpenPreviewScene("Assets/_AeroTrain/Scenes/" + location.sceneName + ".unity");
            try
            {
                var objects = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Transform>(true)).ToArray();
                Assert.That(objects.Where(t => t.GetComponents<Component>().Any(c => c == null)).Select(t => t.name), Is.Empty);
                var materials = objects.Select(t => t.GetComponent<Renderer>()).Where(r => r != null)
                    .SelectMany(r => r.sharedMaterials).ToArray();
                Assert.That(materials.Where(m => m == null || m.shader == null || !m.shader.isSupported ||
                    m.shader.name == "Hidden/InternalErrorShader"), Is.Empty);
                var hangar = objects.Single(t => t.name == "Ангар обслуживания");
                var bounds = hangar.GetComponentsInChildren<Renderer>().Select(r => r.bounds)
                    .Aggregate((a, b) => { a.Encapsulate(b); return a; });
                Assert.That(bounds.size.x, Is.InRange(17f, 22f));
                Assert.That(bounds.size.y, Is.InRange(6f, 11f));
                var hangarWalls = hangar.GetComponents<BoxCollider>();
                Assert.That(hangarWalls.Length, Is.EqualTo(4));
                Assert.That(hangarWalls.All(w => Mathf.Min(w.size.x, w.size.z) <= .75f), Is.True);
                Assert.That(objects.Count(t => t.name.StartsWith("Стальное ограждение") && t.GetComponent<BoxCollider>() != null), Is.EqualTo(3));
                Assert.That(objects.Where(t => t.name == "Куст у обочины").All(t => t.GetComponent<LODGroup>().lodCount == 2), Is.True);
                Assert.That(objects.Count(t => t.name == "Куст у обочины"), Is.GreaterThanOrEqualTo(20));
                var terrain = objects.Single(t => t.name == "Луг").GetComponent<MeshCollider>().sharedMesh;
                Assert.That(terrain, Is.Not.Null);
                var hangarGround = terrain.vertices.Where(v => Mathf.Abs(v.x - bounds.center.x) < bounds.extents.x &&
                    Mathf.Abs(v.z - bounds.center.z) < bounds.extents.z).ToArray();
                Assert.That(hangarGround, Is.Not.Empty);
                Assert.That(hangarGround.Max(v => Mathf.Abs(v.y)), Is.LessThan(.03f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}

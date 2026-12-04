using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AeroTrain.Tests
{
    public sealed class Phase13WorldTests
    {
        [UnityTest]
        public IEnumerator TrainingWorldProvidesPassableTunnelAndPhysicalWalls()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press("Быстрый полёт");
            yield return null;
            yield return null;
            var tunnel = GameObject.Find("service-tunnel");
            var ring = GameObject.Find("north-ring");
            Assert.That(tunnel, Is.Not.Null);
            Assert.That(ring, Is.Not.Null);
            AssertPassage(tunnel);
            AssertPassage(ring);
            var rail = GameObject.Find("practice-shuttle").GetComponent<Rigidbody>();
            Assert.That(rail.isKinematic, Is.True);
            Vector3 before = rail.position;
            yield return new WaitForSeconds(.9f);
            Assert.That(Vector3.Distance(before, rail.position), Is.GreaterThan(.1f));
            var pad = GameObject.Find("Приподнятая посадочная платформа");
            Assert.That(pad.GetComponent<MeshCollider>().sharedMaterial.name, Does.Contain("Concrete"));
            Assert.That(Physics.Raycast(pad.transform.position + Vector3.up * 2, Vector3.down, out var surface, 3), Is.True);
            Assert.That(surface.collider.gameObject, Is.EqualTo(pad));

            static void AssertPassage(GameObject opening)
            {
                var collider = opening.GetComponent<MeshCollider>();
                Vector3 origin = opening.transform.position - opening.transform.forward * 4;
                Ray clear = new(origin, opening.transform.forward);
                Assert.That(collider.Raycast(clear, out _, 8), Is.False);
                Assert.That(Physics.SphereCast(clear, .22f, out var blocked, 8, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    Is.False, opening.name + " approach blocked by " + (blocked.collider == null ? "" : blocked.collider.name));
                float rim = opening.name == "service-tunnel" ? 2.42f : 2;
                Ray obstructed = new(origin + opening.transform.right * rim, opening.transform.forward);
                Assert.That(collider.Raycast(obstructed, out _, 8), Is.True);
            }
        }

        [UnityTest]
        public IEnumerator IndustrialInteriorAndBothPrototypesLaunchInFpv()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            for (int site = 1; site <= 3; site++)
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                Press("Свободный полёт");
                for (int j = 0; j < site; j++) Press(FlightWorld.Sites[j].Name);
                Press("Начать полёт");
                yield return null;
                yield return null;
                var ui = Object.FindAnyObjectByType<TrainingInterface>();
                Assert.That(ui.onboard.enabled, Is.True);
                if (site == 1)
                {
                    var open = GameObject.Find("open-maintenance");
                    Assert.That(open, Is.Not.Null);
                    Assert.That(open.GetComponentsInChildren<MeshCollider>().Any(), Is.True);
                    Assert.That(GameObject.Find("maintenance-forklift").GetComponentInChildren<Collider>(), Is.Not.Null);
                }
                else
                {
                    var terrain = Object.FindAnyObjectByType<Terrain>();
                    Assert.That(terrain, Is.Not.Null);
                    Assert.That(terrain.GetComponent<TerrainCollider>(), Is.Not.Null);
                    Assert.That(terrain.materialTemplate.shader.name, Is.EqualTo("Universal Render Pipeline/Terrain/Lit"));
                    Assert.That(ui.onboard.transform.position.x, Is.GreaterThan(75));
                }
            }
        }

        static void Press(string label)
        {
            var button = Object.FindObjectsByType<Button>().Single(b => b.name == label);
            Assert.That(button.interactable, Is.True);
            button.onClick.Invoke();
        }
    }
}

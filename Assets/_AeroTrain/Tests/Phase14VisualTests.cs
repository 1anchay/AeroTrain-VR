using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AeroTrain.Tests
{
    public sealed class Phase14VisualTests
    {
        [UnityTest]
        public IEnumerator FpvAndRenderedZoneUseSupportedArtWithOpenFlightColliders()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;
            Press("Свободный полёт");
            Press("Графика · High");
            Assert.That(Button("Графика · Ultra").interactable, Is.True);
            Press("Ясно");
            Assert.That(Button("Пасмурно").interactable, Is.True);
            Press("Начать полёт");
            yield return null;
            yield return null;
            var ui = Object.FindAnyObjectByType<TrainingInterface>();
            Assert.That(ui.onboard.enabled, Is.True);
            var art = GameObject.Find("Оформление и фоновая активность");
            Assert.That(art, Is.Not.Null);
            Assert.That(art.GetComponentsInChildren<LODGroup>().Length, Is.GreaterThan(8));
            Assert.That(art.GetComponentsInChildren<Renderer>().All(r => r.sharedMaterials.All(m => m != null && m.shader.isSupported)), Is.True);
            var ground = GameObject.Find("Луг").GetComponent<MeshRenderer>();
            Assert.That(ground.sharedMaterial.shader.name, Is.EqualTo("AeroTrain/Relief Surface"));
            Assert.That(ground.GetComponent<Collider>().enabled, Is.True);
            Assert.That(GameObject.Find("service-tunnel").GetComponent<MeshCollider>().enabled, Is.True);
            Press("Камера");
            Press("Камера");
            yield return null;
            Assert.That(ui.onboard.targetTexture, Is.Not.Null);
        }

        static Button Button(string label) => Object.FindObjectsByType<Button>().Single(b => b.name == label);

        static void Press(string name) => Button(name).onClick.Invoke();
    }
}

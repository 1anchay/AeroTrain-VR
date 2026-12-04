using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AeroTrain.Tests
{
    public sealed class DesktopInputTests
    {
        [UnityTest]
        public IEnumerator KeyboardAndMouseOperateStationAndExploration()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
#if UNITY_EDITOR
            var oldRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return SceneManager.LoadSceneAsync("TrainingGround");
                yield return null;
                yield return null;
                var ui = Object.FindAnyObjectByType<TrainingInterface>();
                Assert.That(ui.Desktop, Is.Not.Null);
                Assert.That(ui.AtStation, Is.True);
                Assert.That(Object.FindObjectsByType<EventSystem>().Length, Is.EqualTo(1));
                Assert.That(Object.FindObjectsByType<Camera>().Count(c => c.enabled), Is.EqualTo(1));
                Assert.That(InputModeManager.IsDisplayRunning, Is.False);
                var start = ui.Desktop.transform.position;
                yield return KeyEvent(keyboard, Key.W);
                Assert.That(ui.Desktop.transform.position, Is.EqualTo(start), "Movement must be neutral in the station UI.");

                var explore = Object.FindObjectsByType<Button>().Single(b => b.name == "Осмотреть полигон");
                var point = RectTransformUtility.WorldToScreenPoint(null, explore.transform.TransformPoint(explore.image.rectTransform.rect.center));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point });
                yield return null;
                Assert.That(ui.AtStation, Is.False, "The station must respond to a real pointer event.");

                yield return Capture("DesktopExploration");
                var bearing = ui.observer.transform.rotation;
                InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(48, 12));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                for (int i = 0; i < 5; i++) yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.That(Vector3.Distance(ui.Desktop.transform.position, start), Is.GreaterThan(.015f));
                Assert.That(Quaternion.Angle(ui.observer.transform.rotation, bearing), Is.GreaterThan(1));
                yield return KeyEvent(keyboard, Key.F1);
                Assert.That(ui.Desktop.Captured, Is.False);
                yield return KeyEvent(keyboard, Key.Escape);
                Assert.That(ui.Desktop.Captured, Is.True);
                yield return KeyEvent(keyboard, Key.E);
                Assert.That(ui.AtStation, Is.True);
                Assert.That(ui.Desktop.Captured, Is.False);
                yield return KeyEvent(keyboard, Key.C);
                Assert.That(ui.onboard.enabled, Is.True);
                yield return new WaitForSecondsRealtime(.15f);
                Assert.That(Object.FindAnyObjectByType<OperatorStation>().monitor.texture, Is.Not.Null);
                yield return Capture("OperatorStation");
            }
            finally
            {
                InputSystem.RemoveDevice(mouse);
                InputSystem.RemoveDevice(keyboard);
                Cursor.lockState = CursorLockMode.None;
#if UNITY_EDITOR
                InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
#endif
            }
        }

        static IEnumerator Capture(string name)
        {
            const string folder = "Temp/AeroTrainScreenshots";
            if (!Directory.Exists(folder)) yield break;
            yield return new WaitForSecondsRealtime(1);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(folder, name + ".png")));
            yield return null;
        }

        static IEnumerator KeyEvent(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        [Test]
        public void UnavailableHeadsetFallsBackToDesktop()
        {
            if (InputModeManager.IsDisplayRunning) Assert.Ignore("This test requires a disconnected headset.");
            try
            {
                Assert.That(InputModeManager.Select(OperatorMode.Vr, false), Is.False);
                Assert.That(InputModeManager.Active, Is.EqualTo(OperatorMode.Desktop));
                Assert.That(InputModeManager.Notice, Does.Contain("OpenXR"));
                Assert.That(InputModeManager.IsDisplayRunning, Is.False);
            }
            finally { InputModeManager.Select(OperatorMode.Desktop, false); }
        }

        [Test]
        public void PreferencesPersist()
        {
            float original = OperatorPreferences.FieldOfView;
            try
            {
                OperatorPreferences.Save("Fov", 75f);
                Assert.That(PlayerPrefs.GetFloat("AeroTrain.Fov"), Is.EqualTo(75));
                Assert.That(OperatorPreferences.FieldOfView, Is.EqualTo(75));
            }
            finally { OperatorPreferences.Save("Fov", original); }
        }

        [Test]
        public void QaReportCarriesProvenanceAndIsExcluded()
        {
            var definition = ScriptableObject.CreateInstance<ScenarioDefinition>();
            var session = new TrainingSession(definition, OperatorMode.Vr, 15);
            var root = Path.Combine(Path.GetTempPath(), "AeroTrainTests", session.Id);
            try
            {
                session.Prepare();
                session.StartOrResume();
                Assert.That(session.LowCharge, Is.True);
                session.Finish();
                session.Analyze();
                var target = SessionExport.Save(session, root, "0.2.test");
                var json = File.ReadAllText(Path.Combine(target, "report.json"));
                Assert.That(json, Does.Contain("\"input_mode\": \"vr\"").And.Contain("\"session_type\": \"qa\"")
                    .And.Contain("\"statistics_eligible\": false"));
                Assert.That(File.ReadAllLines(Path.Combine(target, "telemetry.csv")).Last(), Does.EndWith(",vr,qa,2"));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
                Object.DestroyImmediate(definition);
            }
        }
    }
}

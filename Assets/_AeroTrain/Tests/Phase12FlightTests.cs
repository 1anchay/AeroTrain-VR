using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AeroTrain.Tests
{
    public sealed class Phase12FlightTests
    {
        [UnityTest]
        public IEnumerator KeyboardClimbPrecisionBrakeAndMouseRelease()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                Click("Свободный полёт");
                yield return null;
                Click("Начать полёт");
                yield return null;
                yield return null;
                var craft = Object.FindAnyObjectByType<DroneFlightController>();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.T));
                yield return new WaitForSeconds(2.6f);
                Assert.That(craft.Motors, Is.True);
                Assert.That(craft.Height, Is.InRange(1.55f, 2.85f));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftCtrl, Key.W));
                yield return new WaitForSeconds(.28f);
                float precision = Mathf.Abs(craft.Command.z);
                Assert.That(precision, Is.InRange(.14f, .37f));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.LeftShift, Key.W));
                yield return new WaitForSeconds(.4f);
                Assert.That(Mathf.Abs(craft.Command.z), Is.GreaterThan(precision * 2));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.Space));
                yield return null;
                yield return null;
                Assert.That(craft.Command, Is.EqualTo(Vector4.zero));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
                yield return null;
                yield return null;
                Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.Locked));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                yield return null;
                Assert.That(craft.Paused, Is.True);
                Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
                Assert.That(craft.Damage.Impacts, Is.Zero);
                Click("В меню");
                yield return null;
            }
            finally
            {
                if (mouse.added) InputSystem.RemoveDevice(mouse);
                if (keyboard.added) InputSystem.RemoveDevice(keyboard);
                Time.timeScale = 1;
            }
        }

        [UnityTest]
        public IEnumerator LiveFreeFlightUsesMappedInputAndChangesCamerasThenRestarts()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                yield return Capture("MainMenu");
                Click("Быстрый полёт");
                yield return null;
                yield return null;
                var craft = Object.FindAnyObjectByType<DroneFlightController>();
                Assert.That(craft, Is.Not.Null);
                Vector3 start = craft.Body.position;
                var ui = Object.FindAnyObjectByType<TrainingInterface>();
                Assert.That(ui.onboard.enabled, Is.True, "FPV is the default");
                Assert.That(ui.observer.enabled, Is.False);
                Click("Двигатели");
                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(.24f, .82f), rightStick = new Vector2(.2f, .39f) });
                yield return new WaitForSeconds(1.25f);
                Assert.That(craft.Motors, Is.True);
                Assert.That(craft.Height, Is.GreaterThan(1.25f));
                Assert.That(Vector2.Distance(new Vector2(start.x, start.z),
                    new Vector2(craft.Body.position.x, craft.Body.position.z)), Is.GreaterThan(.15f));
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return Capture("FPV");
                var keys = InputSystem.AddDevice<Keyboard>();
                try
                {
                    InputSystem.QueueStateEvent(keys, new KeyboardState(Key.H));
                    yield return null;
                    yield return null;
                    var canvas = Object.FindObjectsByType<Button>().Single(b => b.name == "Камера").GetComponentInParent<CanvasGroup>();
                    Assert.That(canvas.alpha, Is.Zero);
                    Assert.That(canvas.blocksRaycasts, Is.False);
                    yield return Capture("RiverPreview");
                    InputSystem.QueueStateEvent(keys, new KeyboardState());
                    yield return null;
                    InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Tab));
                    yield return null;
                    yield return null;
                    Assert.That(GameObject.Find("Местность")?.GetComponent<RawImage>().texture, Is.Not.Null);
                    yield return Capture("Map");
                }
                finally { if (keys.added) InputSystem.RemoveDevice(keys); }
                Click("Камера");
                Assert.That(ui.observer.enabled, Is.True);
                Assert.That(ui.onboard.enabled, Is.False);
                yield return Capture("Operator");
                Vector3 operatorPosition = ui.observer.transform.position;
                Click("Камера");
                yield return null;
                Assert.That(ui.onboard.targetTexture, Is.Not.Null);
                Assert.That(ui.observer.transform.position, Is.EqualTo(operatorPosition));
                yield return Capture("Console");
                Click("Камера");
                yield return Capture("ThirdPerson");
                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(0, -.85f) });
                float expires = Time.realtimeSinceStartup + 8;
                while (!craft.Landed && Time.realtimeSinceStartup < expires) yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState());
                Assert.That(craft.Landed, Is.True);
                Assert.That(craft.LastLandingSpeed, Is.LessThan(2));
                Click("Перезапуск");
                yield return null;
                yield return null;
                var fresh = Object.FindAnyObjectByType<DroneFlightController>();
                Assert.That(fresh, Is.Not.EqualTo(craft));
                Assert.That(fresh.Damage.Impacts, Is.Zero);
                Assert.That(fresh.Motors, Is.False);
                Click("Пауза");
                Click("В меню");
                yield return null;
                yield return null;
                Click("Миссии");
                yield return Capture("Campaign");
            }
            finally { if (pad.added) InputSystem.RemoveDevice(pad); Time.timeScale = 1; }
        }

        [UnityTest]
        public IEnumerator UnityContactsDamageAirframeAndStopCriticalFlight()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            InputModeManager.Select(OperatorMode.Desktop, false);
            yield return null;
            Click("Быстрый полёт");
            yield return null;
            yield return null;
            var craft = Object.FindAnyObjectByType<DroneFlightController>();
            var wall = new GameObject("Испытательный коллайдер");
            var box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(.2f, 5, 6);
            Vector3 start = craft.Body.position + Vector3.up * 2;
            wall.transform.position = start + Vector3.right * 1.15f;
            craft.Body.position = start;
            craft.Body.rotation = Quaternion.identity;
            craft.Body.linearVelocity = Vector3.right * 4.6f;
            yield return new WaitForSeconds(.30f);
            Assert.That(craft.Damage.Impacts, Is.Positive);
            Assert.That(craft.Damage.Lift, Is.LessThan(1));
            Assert.That(craft.Damage.Critical, Is.False);
            Assert.That(craft.Body.position.x, Is.LessThan(wall.transform.position.x));
            Assert.That(craft.Body.linearVelocity.x, Is.LessThan(1));
            Click("Камера");
            Click("Камера");
            Click("Камера");
            yield return Capture("DamagedDrone");

            craft.Body.position = start;
            craft.Body.rotation = Quaternion.identity;
            craft.Body.linearVelocity = Vector3.right * 11;
            yield return new WaitForSeconds(.18f);
            Assert.That(craft.Damage.Critical, Is.True);
            Assert.That(craft.CanArm, Is.False);
            Assert.That(craft.Motors, Is.False);
            Assert.That(craft.Body.position.x, Is.LessThan(wall.transform.position.x));
            Object.Destroy(wall);
            Time.timeScale = 1;
        }

        [Test]
        public void GimbalChangesPitchAndCancelsHullRollWithoutRotatingDrone()
        {
            var craft = new GameObject("Тест подвеса");
            var mount = new GameObject("Камера");
            mount.transform.SetParent(craft.transform);
            try
            {
                craft.transform.rotation = Quaternion.Euler(18, 31, 24);
                Quaternion original = craft.transform.rotation;
                var gimbal = new DroneCameraGimbal(mount.transform, craft.transform, new DroneDamageSystem());
                gimbal.Aim(24);
                gimbal.Render(1, 0);
                var desired = Quaternion.Euler(36, craft.transform.eulerAngles.y, 0);
                Assert.That(Quaternion.Angle(mount.transform.rotation, desired), Is.LessThan(.5f));
                Assert.That(Quaternion.Angle(craft.transform.rotation, original), Is.LessThan(.1f));
            }
            finally { Object.DestroyImmediate(craft); }
        }

        [Test]
        public void GatesRequireAnInBoundsForwardCrossing()
        {
            Vector3 gate = new(0, 2, 3);
            Assert.That(PilotingMission.Crosses(new Vector3(0, 2, 2), new Vector3(0, 2, 4), gate), Is.True);
            Assert.That(PilotingMission.Crosses(new Vector3(0, 2, 4), new Vector3(0, 2, 2), gate), Is.False);
            Assert.That(PilotingMission.Crosses(new Vector3(2, 2, 2), new Vector3(2, 2, 4), gate), Is.False);
            Assert.That(PilotingMission.Crosses(new Vector3(0, 4, 2), new Vector3(0, 4, 4), gate), Is.False);
        }

        [Test]
        public void OrbitAndPhotoRequirePositionVisibilityAndDistinctEvidence()
        {
            var points = new[] { Vector3.right * 10, Vector3.forward * 10 };
            var mission = new PilotingMission(new[] { PilotingGoal.Orbit, PilotingGoal.Frame, PilotingGoal.Land },
                Vector3.zero, Vector3.zero, points);
            Examine(points[0], false);
            Assert.That(mission.Progress, Is.Zero);
            Examine(points[0], true);
            Examine(points[0], true);
            Assert.That(mission.Progress, Is.EqualTo(1));
            Examine(points[1], true);
            Assert.That(mission.Current, Is.EqualTo(PilotingGoal.Frame));
            Examine(Vector3.zero, true, capture: true);
            Examine(points[0], true);
            Assert.That(mission.Current, Is.EqualTo(PilotingGoal.Frame));
            Examine(points[0], true, capture: true);
            Assert.That(mission.Current, Is.EqualTo(PilotingGoal.Land));
            Examine(Vector3.zero, true, landed: true);
            Assert.That(mission.Finished, Is.True);

            void Examine(Vector3 at, bool visible, bool capture = false, bool landed = false) =>
                mission.Observe(new FlightObservation(at, 0, 2, 0, true, landed, visible, capture), .02f, Vector3.zero);
        }

        [UnityTest]
        public IEnumerator MissionEntrypointsLoadCourseOrbitAndMovingVehicle()
        {
            InputModeManager.Select(OperatorMode.Desktop, false);
            foreach (var item in new[] { ("Полоса препятствий", "ObstacleCourse"), ("Облёт ангара", "Orbit"), ("Сопровождение автомобиля", "Follow") })
            {
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                Click("Миссии");
                Click(item.Item1);
                yield return null;
                yield return null;
                var craft = Object.FindAnyObjectByType<DroneFlightController>();
                Assert.That(craft, Is.Not.Null);
                if (item.Item2 == "Follow")
                {
                    var car = GameObject.Find("Служебный автомобиль").GetComponent<Rigidbody>();
                    Vector3 before = car.position;
                    yield return new WaitForSeconds(.5f);
                    Assert.That(Vector3.Distance(before, car.position), Is.GreaterThan(.2f));
                }
                Click("Двигатели");
                craft.Body.position += Vector3.up * 2.8f;
                yield return new WaitForSeconds(.12f);
                yield return Capture(item.Item2);
            }
        }

        static void Click(string name)
        {
            var button = Object.FindObjectsByType<Button>().Single(b => b.name.StartsWith(name, System.StringComparison.Ordinal));
            Assert.That(button.interactable, Is.True, name);
            button.onClick.Invoke();
        }

        static IEnumerator Capture(string name)
        {
            string root = Path.GetFullPath("Logs/Phase12Screenshots");
            if (!Directory.Exists(root)) yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(root, name + ".png"));
            yield return null;
        }
    }
}

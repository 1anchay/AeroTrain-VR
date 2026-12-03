
using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AeroTrain.Tests
{
    public sealed class OpenRegionPhysicsPolishTests
    {
        [UnityTest]
        public IEnumerator HealthyPartialAndCriticalCraftRespondDifferentlyToTheSameClimb()
        {
            Time.timeScale = 1;
            var ground = new GameObject("Технический испытательный пол");
            ground.transform.position = new Vector3(1200, -1, 1200);
            ground.AddComponent<BoxCollider>().size = new Vector3(36, 1, 36);
            var healthy = Spawn(1193);
            var partial = Spawn(1200);
            var critical = Spawn(1207);
            try
            {
                partial.Damage.Impact(4.4f, new Vector3(.21f, 0, .20f));
                critical.Damage.Impact(11, new Vector3(.21f, 0, .20f));
                foreach (var aircraft in new[] { healthy, partial, critical })
                {
                    aircraft.ToggleMotors();
                    aircraft.Command = new Vector4(0, .62f, .32f, 0);
                }
                var step = new WaitForFixedUpdate();
                for (int tick = 0; tick < 35; tick++) yield return step;
                Vector3 climb = new(healthy.Body.position.y, partial.Body.position.y, critical.Body.position.y);
                Assert.That(climb.x - climb.y, Is.GreaterThan(.24f));
                Assert.That(climb.x - climb.z, Is.GreaterThan(1.05f));
                Assert.That(healthy.Body.linearVelocity.z, Is.GreaterThan(.7f));
                Assert.That(critical.CanArm || critical.Motors, Is.False);
                Assert.That(partial.Motors && !partial.Damage.Critical, Is.True);

                float accelerated = healthy.Body.linearVelocity.z;
                healthy.Command = Vector4.zero;
                healthy.Wind = new Vector3(1.8f, 0, 0);
                Vector3 before = healthy.Body.position;
                for (int tick = 0; tick < 40; tick++) yield return step;
                Assert.That(healthy.Body.linearVelocity.z, Is.LessThan(accelerated * .78f));
                Assert.That(healthy.Body.position.x, Is.GreaterThan(before.x + .14f));
                Assert.That(Vector3.Angle(healthy.transform.up, Vector3.up), Is.LessThan(35));
                Debug.Log(FormattableString.Invariant($"REGION_PHYSICS climb_y={climb.x:F2}/{climb.y:F2}/{climb.z:F2} speed_before={accelerated:F2} speed_braked={healthy.Body.linearVelocity.z:F2} wind_drift={healthy.Body.position.x - before.x:F2} partial_lift={partial.Damage.Lift:F3}"));
            }
            finally
            {
                UnityEngine.Object.Destroy(healthy.gameObject);
                UnityEngine.Object.Destroy(partial.gameObject);
                UnityEngine.Object.Destroy(critical.gameObject);
                UnityEngine.Object.Destroy(ground);
            }

            static DroneFlightController Spawn(float x)
            {
                var body = new GameObject("Невидимый корпус испытаний");
                body.transform.position = new Vector3(x, 6, 1200);
                body.AddComponent<BoxCollider>().size = new Vector3(.29f, .15f, .31f);
                body.AddComponent<Rigidbody>();
                return body.AddComponent<DroneFlightController>();
            }
        }
    }
}

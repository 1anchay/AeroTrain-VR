using System;
using UnityEngine;

namespace AeroTrain
{
    public sealed class DroneDamageSystem
    {
        public const int Hull = 0, Camera = 9, Battery = 10, Stabilizer = 11;
        readonly float[] health = { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
        public float this[int component] => health[component];
        public int LastPart { get; private set; }
        public float LastImpact { get; private set; }
        public int Impacts { get; private set; }
        public float Lift { get; private set; } = 1;
        public Vector2 Imbalance { get; private set; }
        public bool Critical => health[Hull] < .17f || Lift < .53f || health[Battery] < .12f;

        public string PartName => LastPart switch
        {
            0 => "корпус", 9 => "камера", 10 => "батарея", 11 => "стабилизация",
            < 5 => "винт " + LastPart, _ => "двигатель " + (LastPart - 4)
        };

        public void Impact(float speed, Vector3 point)
        {
            if (speed < 1.75f || Critical) return;
            Impacts++;
            LastImpact = speed;
            float severity = Mathf.Clamp01((speed - 1.25f) / 7.7f);
            int rotor = (point.x >= 0 ? 1 : 0) + (point.z >= 0 ? 2 : 0);
            bool edge = Mathf.Abs(point.x) > .14f || Mathf.Abs(point.z) > .18f;
            LastPart = edge ? 1 + rotor : Hull;
            Reduce(Hull, severity * (speed > 8.2f ? 1.25f : .51f));
            if (edge)
            {
                Reduce(1 + rotor, severity * 1.1f);
                Reduce(5 + rotor, severity * .68f);
                if (health[1 + rotor] < .32f) LastPart = 5 + rotor;
            }
            if (point.z > .12f)
            {
                Reduce(Camera, severity * .9f);
                if (!edge) LastPart = Camera;
            }
            if (point.y < -.03f) Reduce(Battery, severity * .63f);
            Reduce(Stabilizer, severity * (edge ? .38f : .7f));
            Lift = 0;
            Imbalance = Vector2.zero;
            for (int i = 0; i < 4; i++)
            {
                float rotorLift = health[i + 1] * health[i + 5];
                Lift += rotorLift * .25f;
                Imbalance += new Vector2(i % 2 == 0 ? -1 : 1, i < 2 ? -1 : 1) * (1 - rotorLift);
            }
        }

        internal void Restore()
        {
            Array.Fill(health, 1);
            LastPart = 0;
            LastImpact = 0;
            Impacts = 0;
            Lift = 1;
            Imbalance = Vector2.zero;
        }

        void Reduce(int part, float amount) => health[part] = Mathf.Max(0, health[part] - amount * (1 + (1 - health[part]) * .35f));
    }

    [Serializable]
    public sealed class DroneFlightTuning
    {
        [Min(.1f)] public float mass = 1.25f;
        [Min(1)] public float maximumSpeed = 9;
        [Range(5, 65)] public float assistedTilt = 24, manualTilt = 37;
        [Min(1)] public float yawRate = 105;
    }

    [RequireComponent(typeof(Rigidbody))]
    public sealed class DroneFlightController : MonoBehaviour
    {
        public const string ModelVersion = "rigidbody-training-2";
        public DroneFlightTuning tuning = new();
        public bool Assisted { get; set; } = true;
        public bool Motors { get; private set; }
        public bool Paused { get; private set; }
        public bool Airborne { get; private set; }
        public bool Landed { get; private set; }
        public bool CanArm => !Damage.Critical && Charge > 0;
        public Vector3 Wind { get; set; }
        public Vector4 Command { get; set; }
        public float Charge { get; set; } = 100;
        public bool UnlimitedEnergy { get; set; }
        public float Height { get; private set; }
        public float EstimatedDrain { get; private set; } = .16f;
        public float LastLandingSpeed { get; private set; }
        public Rigidbody Body { get; private set; }
        public Vector3 ContactPosition { get; private set; }
        public Vector3 ContactNormal { get; private set; }
        public DroneDamageSystem Damage { get; } = new();
        public event Action<float> Hit;
        public event Action<float> SoilTouchdown;
        float yaw, lastSpeed, groundTime, initialDamping;
        Vector4 appliedCommand;
        readonly RaycastHit[] groundHits = new RaycastHit[12];

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            initialDamping = Body.linearDamping;
            Body.mass = tuning.mass;
            Body.useGravity = true;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.maxAngularVelocity = 6;
            yaw = transform.eulerAngles.y;
        }

        public void ToggleMotors()
        {
            if (Motors && !Landed) return;
            Motors = !Motors && CanArm;
            yaw = transform.eulerAngles.y;
        }

        public bool RepairOnGround()
        {
            if (!Landed || Motors && !Paused) return false;
            Motors = false;
            Damage.Restore();
            Body.linearDamping = initialDamping;
            appliedCommand = Vector4.zero;
            return true;
        }

        public void EnterWater()
        {
            if (Damage.Critical) return;
            ContactPosition = Body.position;
            ContactNormal = Vector3.up;
            Damage.Impact(11, Vector3.down);
            Motors = false;
            Body.linearDamping = 2;
            Hit?.Invoke(5);
        }

        public void Pause(bool value)
        {
            Paused = value;
            Command = Vector4.zero;
        }

        void FixedUpdate()
        {
            if (Paused) return;
            Vector3 velocity = Body.linearVelocity;
            int count = Physics.RaycastNonAlloc(Body.position + Vector3.up * .35f, Vector3.down, groundHits, 85, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Height = 85;
            for (int i = 0; i < count; i++)
                if (groundHits[i].rigidbody != Body) Height = Mathf.Min(Height, Mathf.Max(0, groundHits[i].distance - .35f));
            bool ground = Height < .19f;
            if (!ground && Height > .55f) Airborne = true;
            groundTime = ground && velocity.sqrMagnitude < .40f ? groundTime + Time.fixedDeltaTime : 0;
            Landed = groundTime >= .16f;
            lastSpeed = Mathf.Max(0, -velocity.y);

            Motors &= CanArm;
            if (!Motors) return;
            Vector4 demand = Command;
            float smoothing = 1 - Mathf.Exp(-(Assisted ? 15 : 8) * Time.fixedDeltaTime);
            appliedCommand = Vector4.Lerp(appliedCommand, demand, smoothing);
            Vector4 cmd = appliedCommand;
            if (ground && cmd.y <= .03f && (Landed || !Airborne)) return;
            yaw += Mathf.Clamp(cmd.w, -1, 1) * tuning.yawRate * Time.fixedDeltaTime;
            Quaternion heading = Quaternion.Euler(0, yaw, 0);
            Vector2 stick = Vector2.ClampMagnitude(new Vector2(cmd.x, cmd.z), 1);
            Vector3 desired = heading * new Vector3(stick.x, 0, stick.y) * tuning.maximumSpeed;
            float tilt = Assisted ? tuning.assistedTilt : tuning.manualTilt;
            Vector3 horizontal = new Vector3(velocity.x, 0, velocity.z);
            Vector3 acceleration = Assisted ? (desired - horizontal) * 1.75f
                : desired * .75f - horizontal * .33f;
            Vector3 local = Quaternion.Inverse(heading) * Vector3.ClampMagnitude(acceleration, 12);
            Vector2 damage = Damage.Imbalance;
            Quaternion target = heading * Quaternion.Euler(
                Mathf.Clamp(local.z * 5 + damage.y * 13, -tilt, tilt), 0,
                Mathf.Clamp(-local.x * 5 - damage.x * 13, -tilt, tilt));
            Quaternion delta = target * Quaternion.Inverse(Body.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180) angle -= 360;
            float stability = Mathf.Lerp(.42f, 1, Damage[DroneDamageSystem.Stabilizer]);
            Body.AddTorque(axis * (angle * Mathf.Deg2Rad * 31 * stability) - Body.angularVelocity * (Assisted ? 8 : 5.5f),
                ForceMode.Acceleration);
            float requestedClimb = cmd.y * 4.5f;
            if (Assisted && requestedClimb < 0 && Height < 3.6f)
                requestedClimb = Mathf.Max(requestedClimb, -Mathf.Lerp(.56f, 4.5f, Mathf.Clamp01((Height - .6f) / 3)));
            float vertical = Mathf.Clamp((requestedClimb - velocity.y) * 3.4f, -8.5f, 8.7f);
            float thrust = Mathf.Max(0, -Physics.gravity.y + vertical) / Mathf.Max(.66f, transform.up.y);
            Vector3 airflow = Wind * (1 + Mathf.Sin(Time.fixedTime * 1.37f) * .28f);
            Vector3 drag = velocity * (.07f + velocity.magnitude * .014f);
            Body.AddForce(transform.up * thrust * Damage.Lift + airflow - drag, ForceMode.Acceleration);
            EstimatedDrain = .16f + stick.magnitude * .16f + Mathf.Abs(cmd.y) * .24f + (1 - Damage[DroneDamageSystem.Battery]) * .65f;
            if (!UnlimitedEnergy) Charge = Mathf.Max(0, Charge - Time.fixedDeltaTime * EstimatedDrain);
        }

        void OnCollisionEnter(Collision hit)
        {
            if (hit.contactCount == 0) return;
            ContactPoint contact = hit.GetContact(0);
            float normalSpeed = Mathf.Abs(Vector3.Dot(hit.relativeVelocity, contact.normal));
            if (contact.normal.y > .55f) LastLandingSpeed = Mathf.Max(normalSpeed, lastSpeed);
            ContactPosition = contact.point;
            ContactNormal = contact.normal;
            if (Airborne && contact.normal.y > .7f && normalSpeed > .35f && hit.collider.name.StartsWith("Рельеф ", StringComparison.Ordinal))
                SoilTouchdown?.Invoke(normalSpeed);
            int old = Damage.Impacts;
            Damage.Impact(normalSpeed, transform.InverseTransformPoint(contact.point));
            if (Damage.Impacts == old) return;
            if (Damage.Critical) Motors = false;
            Hit?.Invoke(normalSpeed);
        }
    }
}

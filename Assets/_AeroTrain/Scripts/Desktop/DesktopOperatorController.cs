using UnityEngine;

namespace AeroTrain
{
    public sealed class DesktopOperatorController : MonoBehaviour
    {
        Camera observer;
        CharacterController body;
        DesktopInputProvider input;
        Transform station;
        float yaw, pitch, vertical;
        bool focused = true;
        public bool Captured { get; private set; }
        public bool NearStation => station != null && (transform.position - station.position).sqrMagnitude <= 10;
        public DesktopInputProvider Input => input;

        public void Bind(Camera camera, Transform stationAnchor, DesktopInputProvider provider)
        {
            observer = camera;
            station = stationAnchor;
            input = provider;
            body = gameObject.AddComponent<CharacterController>();
            body.height = 1.72f;
            body.radius = .28f;
            body.center = Vector3.up * .86f;
            body.stepOffset = .22f;
            yaw = observer.transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0, observer.transform.eulerAngles.x);
            observer.fieldOfView = OperatorPreferences.FieldOfView;
        }

        public void Capture(bool capture)
        {
            Captured = capture && focused;
            Cursor.lockState = Captured ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !Captured;
        }

        void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            if (!focused) Capture(false);
        }

        void LateUpdate()
        {
            if (!Captured || !focused || input == null) return;
            Vector2 look = input.Look * OperatorPreferences.Sensitivity;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch + look.y * (OperatorPreferences.InvertY ? 1 : -1), -80, 80);
            var heading = Quaternion.Euler(0, yaw, 0);
            var movement = input.Movement;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            vertical = body.isGrounded ? -2 : Mathf.Max(-12, vertical - 9.81f * dt);
            Vector3 displacement = heading * new Vector3(movement.x, 0, movement.y) * (input.Sprint ? 4.6f : 2.5f);
            displacement.y = vertical;
            if (transform.position.x < -48 && displacement.x < 0 || transform.position.x > 48 && displacement.x > 0)
                displacement.x = 0;
            if (transform.position.z < -38 && displacement.z < 0 || transform.position.z > 47 && displacement.z > 0)
                displacement.z = 0;
            body.Move(displacement * dt);
            observer.transform.rotation = Quaternion.Euler(pitch, yaw, 0);
        }

        void OnDisable() => Capture(false);
    }
}

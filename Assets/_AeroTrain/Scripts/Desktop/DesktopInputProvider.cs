using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AeroTrain
{
    public sealed class DesktopInputProvider : IDisposable
    {
        readonly InputActionMap movement = new("OperatorMovement");
        readonly InputActionMap interaction = new("OperatorInteraction");
        readonly InputActionMap camera = new("Camera");
        readonly InputActionMap simulation = new("Simulation");
        readonly InputActionMap debug = new("Debug");
        readonly InputAction move, look, sprint, lift, yaw;
        public readonly InputAction Interact, View, Telemetry, Help, Diagnostics, Escape;

        public DesktopInputProvider()
        {
            move = movement.AddAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            sprint = movement.AddAction("Sprint", InputActionType.Button, "<Keyboard>/shift");
            look = camera.AddAction("Look", InputActionType.PassThrough, "<Mouse>/delta");
            View = camera.AddAction("View", InputActionType.Button, "<Keyboard>/c");
            Interact = interaction.AddAction("Interact", InputActionType.Button, "<Keyboard>/e");
            Telemetry = simulation.AddAction("Telemetry", InputActionType.Button, "<Keyboard>/tab");
            Escape = simulation.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            Help = debug.AddAction("Help", InputActionType.Button, "<Keyboard>/f1");
            Diagnostics = debug.AddAction("Diagnostics", InputActionType.Button, "<Keyboard>/f3");
            lift = simulation.AddAction("Lift", InputActionType.Value);
            lift.AddCompositeBinding("1DAxis").With("Positive", "<Keyboard>/r").With("Negative", "<Keyboard>/f");
            yaw = simulation.AddAction("Turn", InputActionType.Value);
            yaw.AddCompositeBinding("1DAxis").With("Positive", "<Keyboard>/e").With("Negative", "<Keyboard>/q");
            SetFocused(true);
        }

        public FlightInput Flight => new(lift.ReadValue<float>(), Movement.x, Movement.y, yaw.ReadValue<float>());
        public Vector2 Movement => move.ReadValue<Vector2>();
        public Vector2 Look => look.ReadValue<Vector2>();
        public bool Sprint => sprint.IsPressed();

        public string EnabledMaps => string.Join(", ", System.Linq.Enumerable.Select(
            System.Linq.Enumerable.Where(new[] { movement, interaction, camera, simulation, debug }, map => map.enabled), map => map.name));

        public void SetFocused(bool focused)
        {
            foreach (var map in new[] { movement, interaction, camera, simulation, debug })
                if (focused) map.Enable(); else map.Disable();
        }

        public void Dispose()
        {
            foreach (var map in new[] { movement, interaction, camera, simulation, debug }) map.Dispose();
        }
    }
}

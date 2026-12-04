using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AeroTrain
{
    internal sealed class PilotFlightInput : IDisposable
    {
        readonly InputActionMap desktop = new("Drone Flight");
        readonly InputActionMap camera = new("Camera Control");
        readonly InputActionMap xr = new("VR Flight");
        readonly InputAction movement, lift, turn, left, right;
        public readonly InputAction Motors, Brake, Pause, Help, Telemetry, Restart, View, Capture, Gimbal, Look, LookHold;

        public PilotFlightInput(bool vr)
        {
            movement = desktop.AddAction("Translation", InputActionType.Value, expectedControlLayout: "Vector2");
            movement.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            movement.AddBinding("<Gamepad>/rightStick");
            lift = Axis("Lift", "<Keyboard>/f", "<Keyboard>/r", "<Gamepad>/leftStick/y");
            turn = Axis("Yaw", "<Keyboard>/q", "<Keyboard>/e", "<Gamepad>/leftStick/x");
            Motors = Button("Motors", "<Keyboard>/g", "<Gamepad>/buttonNorth");
            Brake = Button("Brake", "<Keyboard>/space", "<Gamepad>/leftShoulder");
            Pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
            Help = Button("Help", "<Keyboard>/f1", "<Gamepad>/select");
            Telemetry = Button("Telemetry", "<Keyboard>/tab", "<Gamepad>/dpad/up");
            Restart = Button("Restart", "<Keyboard>/backspace", "<Gamepad>/dpad/down");
            View = camera.AddAction("Cycle", InputActionType.Button, "<Keyboard>/c");
            View.AddBinding("<Gamepad>/rightShoulder");
            Capture = camera.AddAction("Photograph", InputActionType.Button, "<Keyboard>/x");
            Capture.AddBinding("<Gamepad>/buttonWest");
            Gimbal = camera.AddAction("Gimbal", InputActionType.Value, expectedControlLayout: "Axis");
            Gimbal.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/i").With("Positive", "<Keyboard>/k");
            Gimbal.AddCompositeBinding("1DAxis").With("Negative", "<Gamepad>/dpad/left").With("Positive", "<Gamepad>/dpad/right");
            Look = camera.AddAction("Operator look", InputActionType.Value, "<Mouse>/delta");
            LookHold = camera.AddAction("Operator look held", InputActionType.Button, "<Mouse>/rightButton");
            left = xr.AddAction("Left stick", InputActionType.Value, "<XRController>{LeftHand}/primary2DAxis");
            right = xr.AddAction("Right stick", InputActionType.Value, "<XRController>{RightHand}/primary2DAxis");
            desktop.Enable();
            camera.Enable();
            if (vr) xr.Enable();
        }

        InputAction Axis(string name, string negative, string positive, string analog)
        {
            var action = desktop.AddAction(name, InputActionType.Value, expectedControlLayout: "Axis");
            action.AddCompositeBinding("1DAxis").With("Negative", negative).With("Positive", positive);
            action.AddBinding(analog);
            return action;
        }

        InputAction Button(string name, string key, string pad)
        {
            var action = desktop.AddAction(name, InputActionType.Button, key);
            action.AddBinding(pad);
            return action;
        }

        public Vector4 Read()
        {
            Vector2 translation = xr.enabled ? right.ReadValue<Vector2>() : movement.ReadValue<Vector2>();
            Vector2 verticalYaw = xr.enabled ? left.ReadValue<Vector2>() : new Vector2(turn.ReadValue<float>(), lift.ReadValue<float>());
            float deadzone = PlayerPrefs.GetFloat("AeroTrain.PilotDeadzone", .12f);
            float gain = PlayerPrefs.GetFloat("AeroTrain.PilotGain", 1);
            float Shape(float value) => Mathf.Sign(value) * Mathf.Clamp01(gain * Mathf.InverseLerp(deadzone, 1, Mathf.Abs(value)));
            return new Vector4(Shape(translation.x), Shape(verticalYaw.y),
                Shape(translation.y) * (PlayerPrefs.GetInt("AeroTrain.PilotInvert") == 1 ? -1 : 1), Shape(verticalYaw.x));
        }

        public void Dispose()
        {
            desktop.Dispose();
            camera.Dispose();
            xr.Dispose();
        }
    }
}

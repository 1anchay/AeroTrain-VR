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
        readonly InputAction precision, fast;
        Vector2 keyboardMove;
        float keyboardTurn, keyboardLift;
        public readonly InputAction Wheel, Level, Takeoff, CleanView;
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
            precision = desktop.AddAction("Precision", InputActionType.Button, "<Keyboard>/ctrl");
            fast = desktop.AddAction("Full speed", InputActionType.Button, "<Keyboard>/shift");
            Takeoff = Button("Assisted takeoff", "<Keyboard>/t", "<Gamepad>/buttonSouth");
            CleanView = camera.AddAction("Toggle instruments", InputActionType.Button, "<Keyboard>/h");
            Wheel = camera.AddAction("Pitch wheel", InputActionType.Value, "<Mouse>/scroll/y");
            Level = camera.AddAction("Level gimbal", InputActionType.Button, "<Mouse>/middleButton");
            Level.AddBinding("<Keyboard>/v");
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

        public void ClearKeyboard()
        {
            keyboardMove = Vector2.zero;
            keyboardTurn = keyboardLift = 0;
        }

        public Vector4 Read(float dt)
        {
            Vector2 translation = xr.enabled ? right.ReadValue<Vector2>() : movement.ReadValue<Vector2>();
            Vector2 verticalYaw = xr.enabled ? left.ReadValue<Vector2>() : new Vector2(turn.ReadValue<float>(), lift.ReadValue<float>());
            float deadzone = PlayerPrefs.GetFloat("AeroTrain.PilotDeadzone", .12f);
            float gain = PlayerPrefs.GetFloat("AeroTrain.PilotGain", 1);
            float Shape(float value) => Mathf.Sign(value) * Mathf.Clamp01(gain * Mathf.InverseLerp(deadzone, 1, Mathf.Abs(value)));
            // Apply the ramp only to digital axes. A centred stick should stop commanding motion immediately.
            float rate = precision.IsPressed() ? .24f : fast.IsPressed() ? 1f : .63f;
            if (!xr.enabled && movement.activeControl?.device is Keyboard)
            {
                Vector2 target = translation * Mathf.Min(1, rate * gain);
                keyboardMove = Vector2.MoveTowards(keyboardMove, target, dt * 3.6f);
                translation = keyboardMove;
            }
            else
            {
                keyboardMove = Vector2.zero;
                translation = new Vector2(Shape(translation.x), Shape(translation.y));
            }
            float pitch = PlayerPrefs.GetInt("AeroTrain.PilotInvert") == 1 ? -translation.y : translation.y;
            return new Vector4(translation.x, AxisValue(lift, verticalYaw.y, ref keyboardLift), pitch,
                AxisValue(turn, verticalYaw.x, ref keyboardTurn));

            float AxisValue(InputAction axis, float value, ref float ramp)
            {
                if (xr.enabled || axis.activeControl?.device is not Keyboard)
                {
                    ramp = 0;
                    return Shape(value);
                }
                ramp = Mathf.MoveTowards(ramp, value * Mathf.Min(1, rate * gain), dt * 4.5f);
                return ramp;
            }
        }

        public void Dispose()
        {
            desktop.Dispose();
            camera.Dispose();
            xr.Dispose();
        }
    }
}

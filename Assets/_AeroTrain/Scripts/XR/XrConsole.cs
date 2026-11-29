using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace AeroTrain
{
    public sealed class XrConsole : MonoBehaviour
    {
        readonly List<(XRRayInteractor ray, LineRenderer line, InputAction tracked)> controllers = new();
        readonly InputActionMap xr = new("XR");
        readonly List<InputAction> poseActions = new();
        XROrigin origin;
        Canvas canvas;
        Vector3 anchor;
        Quaternion heading;
        InputAction recenter;
        Material rayMaterial;

        public static bool IsTracking => InputModeManager.IsDisplayRunning;

        public void Bind(Canvas target, Camera camera, EventSystem ui, bool isGround)
        {
            canvas = target;
            anchor = camera.transform.position;
            heading = Quaternion.Euler(0, camera.transform.eulerAngles.y, 0);
            var rig = new GameObject("XR Origin");
            rig.transform.SetParent(transform, false);
            rig.transform.SetPositionAndRotation(new Vector3(anchor.x, isGround ? anchor.y - 1.8f : 0, anchor.z), heading);
            rig.SetActive(false);
            origin = rig.AddComponent<XROrigin>();
            origin.Origin = rig;
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(rig.transform, false);
            origin.CameraFloorOffsetObject = offset;
            origin.Camera = camera;
            camera.transform.SetParent(offset.transform, false);
            camera.transform.localPosition = Vector3.zero;
            camera.transform.localRotation = Quaternion.identity;
            BindPose(camera.gameObject, "<XRHMD>", "centerEyePosition", "centerEyeRotation");
            ConfigureHeight();
            var manager = rig.AddComponent<XRInteractionManager>();

            rayMaterial = new Material(Shader.Find("UI/Default"));
            CreateHand(offset.transform, manager, "LeftHand");
            CreateHand(offset.transform, manager, "RightHand");
            recenter = xr.AddAction("Recenter", InputActionType.Button);
            recenter.AddBinding("<XRController>{LeftHand}/primaryButton");
            recenter.AddBinding("<XRController>{RightHand}/primaryButton");
            xr.Enable();
            rig.SetActive(true);

            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.GetComponent<CanvasScaler>().enabled = false;
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            var module = ui.gameObject.AddComponent<XRUIInputModule>();
            module.enableMouseInput = false;
            module.enableTouchInput = false;
            module.enableGamepadInput = false;
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(1440, 900);
            rect.SetPositionAndRotation(PanelPosition, heading);
            rect.localScale = Vector3.one * (.00155f * OperatorPreferences.InterfaceScale);
        }

        Vector3 PanelPosition => new Vector3(anchor.x, origin.transform.position.y + (OperatorPreferences.Seated ? 1.34f : 1.62f),
            anchor.z) + heading * Vector3.forward * 2.05f;

        void ConfigureHeight()
        {
            origin.RequestedTrackingOriginMode = OperatorPreferences.Seated
                ? XROrigin.TrackingOriginMode.Device : XROrigin.TrackingOriginMode.Floor;
            origin.CameraYOffset = OperatorPreferences.Seated ? 1.34f : 1.62f;
        }

        public void Recenter()
        {
            if (origin == null) return;
            ConfigureHeight();
            origin.MatchOriginUpCameraForward(Vector3.up, heading * Vector3.forward);
            var eye = origin.Camera.transform.position;
            origin.MoveCameraToWorldLocation(new Vector3(anchor.x,
                OperatorPreferences.Seated ? origin.transform.position.y + 1.34f : eye.y, anchor.z));
            canvas.transform.position = PanelPosition;
        }

        void BindPose(GameObject target, string path, string position, string rotation)
        {
            var pose = target.AddComponent<TrackedPoseDriver>();
            var positionAction = new InputAction(binding: path + "/" + position);
            var rotationAction = new InputAction(binding: path + "/" + rotation);
            poseActions.Add(positionAction);
            poseActions.Add(rotationAction);
            pose.positionInput = new InputActionProperty(positionAction);
            pose.rotationInput = new InputActionProperty(rotationAction);
        }

        void CreateHand(Transform parent, XRInteractionManager manager, string hand)
        {
            var controller = new GameObject(hand);
            controller.SetActive(false);
            controller.transform.SetParent(parent, false);
            string path = "<XRController>{" + hand + "}";
            BindPose(controller, path, "devicePosition", "deviceRotation");
            var tracked = xr.AddAction(hand + " tracked", InputActionType.Button, path + "/isTracked");
            var ray = controller.AddComponent<XRRayInteractor>();
            ray.interactionManager = manager;
            ray.rayOriginTransform = controller.transform;
            ray.enableUIInteraction = true;
            ray.maxRaycastDistance = 5;
            var press = new InputAction(binding: path + "/triggerPressed", type: InputActionType.Button);
            poseActions.Add(press);
            ray.uiPressInput.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            ray.uiPressInput.inputActionPerformed = press;

            var line = controller.AddComponent<LineRenderer>();
            line.sharedMaterial = rayMaterial;
            line.positionCount = 2;
            line.widthMultiplier = .006f;
            line.startColor = new Color(.3f, .82f, .96f);
            line.endColor = line.startColor;
            controllers.Add((ray, line, tracked));
            controller.SetActive(true);
        }

        void Update()
        {
            if (origin == null) return;
            if (Application.isFocused && recenter.WasPressedThisFrame()) Recenter();
            foreach (var (ray, line, tracked) in controllers)
            {
                bool available = Application.isFocused && tracked.IsPressed();
                ray.enabled = available;
                line.enabled = available;
                if (!available) continue;
                var start = ray.transform.position;
                line.SetPosition(0, start);
                line.SetPosition(1, ray.TryGetCurrentUIRaycastResult(out var hit)
                    ? hit.worldPosition : start + ray.transform.forward * 3);
            }
        }

        void OnDestroy()
        {
            if (origin != null) origin.gameObject.SetActive(false);
            xr.Dispose();
            foreach (var action in poseActions) action.Dispose();
            if (rayMaterial != null) Destroy(rayMaterial);
        }
    }
}

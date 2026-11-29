using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace AeroTrain
{
    public sealed class XrConsole : MonoBehaviour
    {
        Canvas canvas;
        Camera observer;
        Image cursor;
        InputAction select;
        GameObject hovered;
        readonly List<RaycastResult> hits = new();
        public static bool IsTracking => XRGeneralSettings.Instance != null
            && XRGeneralSettings.Instance.Manager != null
            && XRGeneralSettings.Instance.Manager.isInitializationComplete
            && XRGeneralSettings.Instance.Manager.activeLoader != null
            && XRGeneralSettings.Instance.Manager.activeLoader.GetLoadedSubsystem<XRDisplaySubsystem>()?.running == true;

        public void Bind(Canvas target, Camera camera)
        {
            canvas = target;
            observer = camera;
        }

        void Update()
        {
            if (select == null && IsTracking) EnableConsole();
            if (select == null || EventSystem.current == null) return;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = new Vector2(observer.pixelWidth * .5f, observer.pixelHeight * .5f),
                button = PointerEventData.InputButton.Left
            };
            hits.Clear();
            EventSystem.current.RaycastAll(pointer, hits);
            var next = hits.Count > 0 ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) : null;
            if (hovered != next)
            {
                ExecuteEvents.Execute(hovered, pointer, ExecuteEvents.pointerExitHandler);
                hovered = next;
                ExecuteEvents.Execute(hovered, pointer, ExecuteEvents.pointerEnterHandler);
            }
            cursor.color = hovered != null ? new Color(.32f, .8f, .94f) : Color.white;
            if (select.WasPressedThisFrame()) ExecuteEvents.Execute(hovered, pointer, ExecuteEvents.pointerClickHandler);
        }

        void EnableConsole()
        {
            var pose = observer.gameObject.AddComponent<TrackedPoseDriver>();
            pose.positionInput = new InputActionProperty(new InputAction(binding: "<XRHMD>/centerEyePosition"));
            pose.rotationInput = new InputActionProperty(new InputAction(binding: "<XRHMD>/centerEyeRotation"));
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = observer;
            canvas.GetComponent<CanvasScaler>().enabled = false;
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = new Vector2(1440, 900);
            rect.SetPositionAndRotation(observer.transform.position + observer.transform.forward * 2.6f,
                observer.transform.rotation);
            rect.localScale = Vector3.one * .0019f;

            cursor = new GameObject("Прицел", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            cursor.transform.SetParent(observer.transform, false);
            cursor.transform.localPosition = Vector3.forward;
            cursor.transform.localScale = Vector3.one * .002f;
            cursor.rectTransform.sizeDelta = new Vector2(5, 5);
            cursor.raycastTarget = false;
            // The reticle has its own canvas so it follows the HMD while the console remains fixed.
            var reticle = cursor.gameObject.AddComponent<Canvas>();
            reticle.renderMode = RenderMode.WorldSpace;
            select = new InputAction(type: InputActionType.Button);
            select.AddBinding("<XRController>/triggerPressed");
            select.Enable();
        }

        void OnDestroy() => select?.Dispose();
    }
}

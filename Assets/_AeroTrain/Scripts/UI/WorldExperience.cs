using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        WorldAudio worldAudio;
        RectTransform targetCue, onboardCue;
        Rect onboardArea;
        Renderer targetRenderer;


        static TrainingLocation LocationFor(ScenarioDefinition definition) => TrainingLocation.Find(definition.locationId);

        void LocationImage(TrainingLocation location, int x, int y, int width, int height)
        {
            if (location?.preview == null) return;
            var image = Rect(page, location.title, x, y, width, height).gameObject.AddComponent<RawImage>();
            image.texture = location.preview;
            image.raycastTarget = false;
            float targetAspect = (float)width / height;
            float sourceAspect = (float)image.texture.width / image.texture.height;
            if (targetAspect > sourceAspect)
            {
                float crop = sourceAspect / targetAspect;
                image.uvRect = new Rect(0, (1 - crop) * .5f, 1, crop);
            }
            else
            {
                float crop = targetAspect / sourceAspect;
                image.uvRect = new Rect((1 - crop) * .5f, 0, crop, 1);
            }
        }

        void SetupWorldFeedback()
        {
            worldAudio = gameObject.AddComponent<WorldAudio>();
            worldAudio.Setup(onboard.transform.parent.parent, activeEnvironment);
            if (!string.IsNullOrWhiteSpace(scenario.targetObject))
                targetRenderer = GameObject.Find(scenario.targetObject)?.GetComponentInChildren<Renderer>();
        }

        void DrawTargetCue()
        {
            if (InputModeManager.Active != OperatorMode.Desktop || targetRenderer == null || session.Phase == SessionPhase.Analysis ||
                session.Progress.Met(ObjectiveTrigger.ObserveTarget)) return;
            targetCue = Rect(page, "Указатель учебного объекта", 0, 0, 228, 36);
            targetCue.anchorMin = targetCue.anchorMax = new Vector2(.5f, .5f);
            var background = targetCue.gameObject.AddComponent<Image>();
            background.color = Ink;
            background.raycastTarget = false;
            var text = Label("◆  " + scenario.targetObject, 0, 0, 213, 36, 16, Accent, true);
            text.rectTransform.SetParent(targetCue, false);
            text.rectTransform.anchoredPosition = new Vector2(13, 0);
            RefreshTargetCue();
        }

        void RefreshTargetCue()
        {
            if (targetCue == null || targetRenderer == null) return;
            var marker = observer.WorldToViewportPoint(targetRenderer.bounds.center + Vector3.up * .8f);
            bool show = observer.enabled && marker.z > 0 &&
                marker.x > .34f && marker.x < .69f && marker.y is > .19f and < .86f;
            targetCue.gameObject.SetActive(show);
            if (!show) return;
            var screen = observer.ViewportToScreenPoint(marker);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(page, screen, canvas.worldCamera, out var local))
                targetCue.anchoredPosition = local - page.rect.center + new Vector2(-114, 18);
        }

        void DrawOnboardCue(int x, int y, int width, int height)
        {
            if (targetRenderer == null || session.Progress.Met(ObjectiveTrigger.ObserveTarget)) return;
            onboardArea = new Rect(x, y, width, height);
            onboardCue = Rect(page, "Рамка объекта в бортовом кадре", x, y, 18, 18);
            var outline = onboardCue.gameObject.AddComponent<Text>();
            outline.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            outline.text = "+";
            outline.fontStyle = FontStyle.Bold;
            outline.fontSize = 16;
            outline.alignment = TextAnchor.MiddleCenter;
            outline.color = Accent;
            outline.raycastTarget = false;
            RefreshOnboardCue();
        }

        void RefreshOnboardCue()
        {
            if (onboardCue == null) return;
            onboardCue.gameObject.SetActive(TargetInFrame());
            if (!onboardCue.gameObject.activeSelf) return;
            var target = onboard.WorldToViewportPoint(targetRenderer.bounds.center);
            float x = onboardArea.x + Mathf.Clamp(target.x * onboardArea.width, 9, onboardArea.width - 9);
            float y = onboardArea.y + Mathf.Clamp((1 - target.y) * onboardArea.height, 9, onboardArea.height - 9);
            onboardCue.anchoredPosition = new Vector2(x - 9, -y + 9);
        }
    }
}

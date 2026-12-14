using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        static readonly Color FlightGold = new(1f, .715f, .28f);
        static readonly Color FlightGlass = new(.028f, .061f, .079f, .82f);
        static readonly Color FlightMuted = new(.78f, .84f, .86f);
        static readonly Color FlightLine = new(1, 1, 1, .2f);

        void LaunchBackdrop()
        {
            var background = Rect(page, "Панорама", 0, 0, 1440, 900);
            background.anchorMin = background.anchorMax = background.pivot = Vector2.one * .5f;
            background.anchoredPosition = Vector2.zero;
            var bounds = ((RectTransform)canvas.transform).rect.size;
            float width = Mathf.Max(1440, bounds.x, bounds.y * 16 / 9);
            background.sizeDelta = new Vector2(width, width * 9 / 16);
            var image = background.gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>("OpenRegion/Launch");
            image.raycastTarget = false;
            var shade = Rect(background, "Тени", 0, 0, 0, 0);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.gameObject.AddComponent<LaunchShade>().raycastTarget = false;
        }

        Button FlightButton(string caption, int x, int y, int width, System.Action handler,
            bool primary = false, int height = 48, int size = 19, bool link = false)
        {
            var button = Action(caption, x, y, width, handler, primary);
            var rect = (RectTransform)button.transform;
            rect.sizeDelta = new Vector2(width, height);
            var text = button.GetComponentInChildren<Text>();
            text.fontSize = size;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = size;
            text.rectTransform.anchoredPosition = new Vector2(link ? 0 : 16, 0);
            text.rectTransform.sizeDelta = new Vector2(width - (link ? 4 : 32), height);
            text.color = primary ? new Color(.046f, .075f, .08f) : Color.white;
            button.image.color = Color.white;
            var colors = button.colors;
            colors.normalColor = primary ? FlightGold : link ? Color.clear : new Color(.07f, .12f, .15f, .89f);
            colors.selectedColor = colors.highlightedColor = primary
                ? new Color(1, .815f, .44f) : new Color(.22f, .33f, .37f, .93f);
            colors.pressedColor = primary ? new Color(.91f, .58f, .19f) : FlightGlass;
            colors.fadeDuration = .09f;
            button.colors = colors;
            // Newly built rows must not flash white during the first transition.
            button.targetGraphic.CrossFadeColor(colors.normalColor, 0, true, true);
            return button;
        }

        void ShowFlightHome()
        {
            LaunchBackdrop();
            Label("AeroTrain", 72, 65, 458, 108, 89, Color.white, true);
            Label("VR", 488, 86, 98, 51, 37, FlightGold, true);
            Label("Симулятор гражданских дронов", 78, 176, 558, 42, 25, FlightMuted);
            FlightButton("Быстрый полёт", 78, 276, 389, () => LaunchPilot(new PilotLaunch { Site = FlightSite.OpenRegion, Start = 4 }), true, 65, 25);
            FlightButton("Открытый регион", 78, 356, 389, () =>
            {
                configurator.Site = FlightSite.OpenRegion;
                configurator.Start = 0;
                ShowPilotSetup();
            }, height: 57, size: 22);
            FlightButton("Свободный полёт", 78, 422, 389, ShowPilotSetup, height: 57, size: 22);
            FlightButton("Миссии", 78, 488, 389, ShowPilotCatalog, height: 57, size: 22);
            FlightButton("Первый полёт · обучение", 78, 554, 389, () => LaunchPilot(new PilotLaunch { Mission = 1 }), height: 57, size: 22);
            if (InputModeManager.Notice != null)
                Label(InputModeManager.Notice, 78, 619, 790, 44, 17, FlightGold);

            Plate(0, 660, 1440, 240, new Color(.012f, .035f, .054f, .78f));
            Plate(76, 675, 1288, 1, FlightLine);
            Group("ПОДГОТОВКА", 78);
            Group("ПРАКТИКА", 402);
            Group("АНАЛИЗ", 719);
            Group("СИСТЕМА", 1063);
            Link("Начать обучение", 78, 728, () => BeginBriefing(scenario, TrainingPath.Practice));
            Link("Программа подготовки", 78, 767, () => ShowProgram(TrainingPath.Campaign));
            Link("Контрольное обучение", 78, 806, () => ShowProgram(TrainingPath.Control));
            Link("Свободная практика", 402, 728, OpenScenarioCatalog);
            Link("Практические сценарии", 402, 767, OpenScenarioCatalog);
            Link("Учебные локации", 402, 806, ShowLocations);
            Link("Панель обучаемого", 719, 728, OpenDashboard);
            Link("Результаты подготовки", 719, 767, OpenHistory);
            Link("Исследовательский режим", 719, 806, ShowResearch);
            Link("Настройки", 1063, 728, ShowSettings);
            Link("Параметры полёта", 1063, 767, ShowPilotSettings);
            Link("Выход", 1063, 806, Application.Quit);

            void Group(string title, int x) => Label(title, x, 687, 300, 34, 15, FlightGold, true);
            void Link(string title, int x, int y, System.Action action) =>
                FlightButton(title, x, y, 295, action, height: 36, size: 18, link: true);
        }
    }

    // A screen-space gradient keeps white type readable over the landscape at any aspect ratio.
    internal sealed class LaunchShade : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect bounds = rectTransform.rect;
            var stops = new[] { 0f, .31f, .60f, 1f };
            var heights = new[] { 0f, .18f, .38f, 1f };
            foreach (float y in heights)
            foreach (float x in stops)
            {
                float left = .84f * (1 - Mathf.SmoothStep(0, 1, x / .61f));
                float bottom = .95f * (1 - Mathf.SmoothStep(0, 1, (y - .12f) / .27f));
                var point = new Vector3(bounds.xMin + x * bounds.width, bounds.yMin + y * bounds.height);
                mesh.AddVert(point, new Color(.012f, .038f, .055f, 1 - (1 - left) * (1 - bottom)), Vector2.zero);
            }
            for (int row = 0; row < heights.Length - 1; row++)
            for (int column = 0; column < stops.Length - 1; column++)
            {
                int a = row * stops.Length + column;
                mesh.AddTriangle(a, a + stops.Length, a + 1);
                mesh.AddTriangle(a + 1, a + stops.Length, a + stops.Length + 1);
            }
        }
    }
}

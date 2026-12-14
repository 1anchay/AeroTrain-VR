using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        sealed class PilotLaunch
        {
            public int Mission, Weather, View = 1;
            public bool Industrial, Manual, Control, LowBattery, Exploration;
            public FlightSite Site;
            public int Start;
            public int Quality = 2;
        }

        static PilotLaunch pendingPilot;
        PilotLaunch pilot;
        FlightWorld flightWorld;
        OpenRegion region;
        PhotorealCameraProfile regionCamera;
        OpenRegionGraphics regionGraphics;
        FlightWorldArt visualWorld;
        AudioSource siteAmbience;
        AudioListener fpvListener, operatorListener;
        DroneFlightController flight;
        PilotFlightInput pilotInput;
        PilotingMission flightMission;
        TrainingAircraftView physicalAircraft;
        Rigidbody serviceVehicle;
        Vector3[] vehicleRoute;
        int vehicleLeg;
        Vector3 home, originalObserver, originalAngle;
        Transform inspectionTarget;
        bool examFlight;
        ParticleSystem smoke, contactDust;
        RawImage cockpitScreen;
        RectTransform leftDot, rightDot;
        Image fpvLoss;
        LineRenderer[] markers;
        Material markerMaterial;
        RenderTexture pilotFeed;
        AudioSource flightAudio;
        AudioClip impactAudio;
        Text flightReadout, flightHint, flightTitle, photoStatus, flightEnergy, flightBearing, flightHealth;
        Image batteryFill;
        CanvasGroup instruments;
        bool cleanView, climbing, looking;
        float climbAltitude, pendingYaw;
        DroneCameraGimbal gimbal;
        RectTransform mapDrone, mapGoal;
        int initialImpacts;
        float operatorYaw, operatorPitch, photoUntil;
        float orbitYaw, orbitPitch, orbitDistance = 5;
        bool photoBusy;
        string photoMessage;
        bool flightPause, flightHelp, extraFlightTelemetry, flightEnded, flightSuccess, pilotCapture;
        float flightSeconds, refreshFlight;
        double worldLoadingMs;
        bool freshCamera, scriptedRegionEvidence;
        PilotLaunch configurator = new();
        static readonly string[] pilotMissions = { "Свободный полёт", "Первый полёт", "Маршрут и разворот",
            "Полоса препятствий", "Облёт ангара", "Сопровождение автомобиля", "Инспекция здания",
            "Посадка при низком заряде", "Осмотр здания с разных сторон", "Инспекция крыши и дефекта", "Посадка повреждённого дрона" };
        static readonly string[] pilotViews = { "Внешний учебный обзор", "Бортовая камера", "Оператор на земле", "Инспекция", "Пульт оператора" };
        static readonly string[] pilotWeather = { "Ясно", "Пасмурно", "Утренний туман", "Сумерки", "Дождь", "Ясное утро", "Ветер", "Ночь" };
        static readonly string[] pilotEnvironment = { "clear", "overcast", "morning-fog", "evening-dusk", "overcast", "clear", "clear", "evening-dusk" };

        void LaunchPilot(PilotLaunch choice)
        {
            Time.timeScale = 1;
            pendingPilot = choice;
            if (choice.Mission == 0 && choice.Site == FlightSite.OpenRegion && !InputModeManager.QaRequested)
            {
                NewPage();
                LaunchBackdrop();
                Plate(0, 0, 1440, 900, new Color(.012f, .027f, .044f, .40f));
                Label("ОТКРЫТЫЙ РЕГИОН", 76, 522, 650, 48, 21, FlightGold, true);
                Label(OpenRegion.Starts[choice.Start].Name, 74, 580, 970, 85, 56, Color.white, true);
                Label("Подготовка к полёту…", 78, 686, 750, 51, 24, FlightMuted);
            }
            requestedAt = Time.realtimeSinceStartupAsDouble;
            SceneManager.LoadScene(choice.Mission == 0 ? FlightWorld.Sites[(int)(choice.Industrial ? FlightSite.Industrial : choice.Site)].Scene : choice.Industrial ? "IndustrialLogistics" : "TrainingGround");
        }

        void ShowPilotCatalog()
        {
            NewPage();
            LaunchBackdrop();
            Plate(0, 0, 1440, 900, new Color(.013f, .035f, .05f, .88f));
            Label("Полётные задания", 76, 53, 1220, 87, 55, Color.white, true);
            for (int i = 1; i < pilotMissions.Length; i++)
            {
                int index = i;
                int column = (i - 1) % 2, row = (i - 1) / 2;
                bool passed = PlayerPrefs.GetInt("AeroTrain.Campaign2." + index) != 0;
                FlightButton(pilotMissions[i] + (passed ? "  ·  пройдено" : ""), 76 + column * 641, 172 + row * 95, 609,
                    () => LaunchPilot(new PilotLaunch { Mission = index, Industrial = index == 9, Manual = index == 8,
                        Weather = index == 8 ? 3 : 0, LowBattery = index == 7, Control = examFlight }), index == 1);
            }
            Label("Лётная программа   /   10 заданий", 76, 651, 1200, 50, 23, Muted);
            FlightButton(examFlight ? "Подсказки · выключены" : "Подсказки · включены", 717, 701, 609,
                () => { examFlight = !examFlight; ShowPilotCatalog(); });
            FlightButton("Свободный полёт", 76, 701, 398, ShowPilotSetup);
            FlightButton("В меню", 76, 789, 398, () => ShowMenu(false));
        }

        void ShowPilotSetup()
        {
            NewPage();
            var c = configurator;
            LaunchBackdrop();
            Plate(0, 0, 1440, 900, new Color(.013f, .035f, .05f, .81f));
            Label("Свободный полёт", 74, 50, 1250, 85, 57, Color.white, true);
            var info = FlightWorld.Sites[(int)c.Site];
            var starts = FlightWorld.Starts(c.Site);
            bool open = c.Site == FlightSite.OpenRegion;
            var art = Resources.Load<Texture2D>(open ? "OpenRegion/Preview" : "WorldKit/Preview-" + c.Site);
            if (art != null)
            {
                var preview = Rect(page, "Кадр локации", 76, 176, 690, 388).gameObject.AddComponent<RawImage>();
                preview.texture = art;
                preview.raycastTarget = false;
            }
            else LocationImage(TrainingLocation.LoadAvailable().FirstOrDefault(x => x.sceneName == info.Scene), 76, 176, 690, 388);
            Label(info.Environment.ToUpperInvariant(), 76, 585, 690, 37, 16, FlightGold, true);
            Label(info.Name, 76, 625, 690, 56, 32, Color.white, true);
            Label(info.Description, 76, 689, 690, 73, 21, FlightMuted);
            int y = 176;
            Choice(info.Name, d => {
                c.Site = (FlightSite)Step((int)c.Site, d, FlightWorld.Sites.Length);
                c.Start = 0;
                if (c.Site != FlightSite.OpenRegion) c.Exploration = false;
            });
            Choice("Старт · " + starts[c.Start].Name, d => c.Start = Step(c.Start, d, starts.Length), starts.Length > 1);
            Choice(c.Manual ? "Manual Flight" : "Assisted Flight", d => c.Manual = !c.Manual,
                title: c.Manual ? "Пилотирование · ручное" : "Пилотирование · стабилизация");
            Choice(pilotWeather[c.Weather], d => c.Weather = Step(c.Weather, d, pilotWeather.Length),
                title: "Погода · " + pilotWeather[c.Weather]);
            Choice("Камера · " + pilotViews[c.View], d => {
                for (int i = 0; i < (d > 0 ? 1 : pilotViews.Length - 1); i++) c.View = NextPilotView(c.View);
            });
            Choice(c.Exploration && open ? "Исследование · без разряда" :
                c.LowBattery ? "Аккумулятор · 16%" : "Аккумулятор · 100%", d => {
                int value = Step(c.Exploration ? 2 : c.LowBattery ? 1 : 0, d, open ? 3 : 2);
                c.LowBattery = value == 1;
                c.Exploration = value == 2;
            });
            string[] quality = open ? new[] { "Performance", "Balanced", "Realistic", "Cinematic", "VR" }
                : new[] { "Low", "Medium", "High", "Ultra", "VR" };
            Choice("Графика · " + quality[c.Quality], d => c.Quality = Step(c.Quality, d, quality.Length));
            FlightButton("Начать полёт", 815, 770, 549, () => LaunchPilot(c), true, 63, 23);
            FlightButton("В меню", 76, 778, 210, () => ShowMenu(false), height: 55);

            static int Step(int value, int delta, int count) => (value + delta + count) % count;
            void Choice(string name, System.Action<int> update, bool enabled = true, string title = null)
            {
                void Change(int delta) { update(delta); ShowPilotSetup(); }
                var back = FlightButton("‹", 815, y, 55, () => Change(-1), height: 58, size: 31);
                var select = FlightButton(name, 875, y, 429, () => Change(1), height: 58, size: 20);
                var next = FlightButton("›", 1309, y, 55, () => Change(1), height: 58, size: 31);
                if (title != null) select.GetComponentInChildren<Text>().text = title;
                back.interactable = next.interactable = select.interactable = enabled;
                y += 77;
            }
        }

        void PrepareFlightWorld()
        {
            if (pendingPilot == null || pendingPilot.Mission != 0) return;
            var selection = pendingPilot;
            if (selection.Industrial) selection.Site = FlightSite.Industrial;
            bool open = selection.Site == FlightSite.OpenRegion;
            Transform craft = onboard.transform.parent.parent;
            if (open) region = new OpenRegion(transform, craft, xr != null ? 4 : selection.Quality, selection.Weather);
            flightWorld = new FlightWorld(transform, open ? FlightSite.Training : selection.Site);
            FlightWorld.Start choice = FlightWorld.Starts(selection.Site)[Mathf.Clamp(selection.Start, 0, FlightWorld.Starts(selection.Site).Length - 1)];
            if (open || selection.Start != 0 || selection.Site is FlightSite.Urban or FlightSite.Natural)
            {
                Vector3 point = choice.Position;
                point.y = open && Physics.Raycast(point + Vector3.up * 120, Vector3.down, out var surface, 150, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? surface.point.y + .06f : FlightWorld.Grade(point) + .06f;
                craft.SetPositionAndRotation(point, Quaternion.Euler(0, choice.Heading, 0));
                observer.transform.SetPositionAndRotation(point + Quaternion.Euler(0, choice.Heading, 0) * new Vector3(-2, 1.75f, -4),
                    Quaternion.Euler(0, choice.Heading, 0));
            }
            region?.Tick(true);
            observer.farClipPlane = 265;
            onboard.farClipPlane = 265;
        }

        void ShowPilotSettings()
        {
            NewPage();
            LaunchBackdrop();
            Plate(0, 0, 1440, 900, new Color(.013f, .035f, .05f, .88f));
            Label("Параметры полёта", 76, 60, 1200, 93, 62, Color.white, true);
            Label("КЛАВИАТУРА И МЫШЬ", 788, 179, 570, 51, 18, FlightGold, true);
            Label("T    Взлёт со стабилизацией\nW A S D    Движение     R / F    Высота\nQ / E    Поворот     Пробел    Торможение\nCtrl    Точный ход     Shift    Полная скорость\nПКМ    Обзор     V    Выровнять подвес\nC    Камера     H    Приборы     Tab    Карта", 788, 232, 580, 208, 21, Color.white);
            Label("ГЕЙМПАД", 788, 474, 580, 51, 18, FlightGold, true);
            Label("Левый стик    Высота и поворот\nПравый стик    Движение\nA    Взлёт     Y    Двигатели     X    Снимок\nLB    Торможение     RB    Камера", 788, 527, 580, 151, 21, Color.white);
            Slider("AeroTrain.PilotGain", "Чувствительность", .7f, 1.5f, 1, .1f, 188);
            Slider("AeroTrain.PilotDeadzone", "Мёртвая зона", 0, .3f, .12f, .03f, 255);
            Slider("AeroTrain.PilotFov", "Угол обзора", 55, 95, 72, 5, 322);
            FlightButton(PlayerPrefs.GetInt("AeroTrain.PilotInvert") == 1 ? "Продольная ось · обратная" : "Продольная ось · обычная",
                76, 389, 485, () => { PlayerPrefs.SetInt("AeroTrain.PilotInvert", 1 - PlayerPrefs.GetInt("AeroTrain.PilotInvert")); ShowPilotSettings(); });
            bool photoreal = PlayerPrefs.GetInt("AeroTrain.PilotPhotoreal", 1) == 1;
            FlightButton(photoreal ? "Цвет бортовой камеры · профиль" : "Цвет бортовой камеры · стандарт",
                76, 465, 590, () => { PlayerPrefs.SetInt("AeroTrain.PilotPhotoreal", photoreal ? 0 : 1); ShowPilotSettings(); });
            Slider("AeroTrain.Mouse", "Скорость обзора", .05f, .5f, .15f, .025f, 541);
            FlightButton("В меню", 76, 784, 390, () => ShowMenu(false));

            void Slider(string key, string title, float minimum, float maximum, float fallback, float step, int y)
            {
                float value = PlayerPrefs.GetFloat(key, fallback);
                Label(title + "   " + value.ToString("0.##"), 76, y, 427, 50, 23, Color.white);
                FlightButton("−", 530, y, 70, () => Shift(-step));
                FlightButton("+", 620, y, 70, () => Shift(step));
                void Shift(float delta) { PlayerPrefs.SetFloat(key, Mathf.Clamp(value + delta, minimum, maximum)); ShowPilotSettings(); }
            }
        }

        void StartPiloting()
        {
            pilot = pendingPilot;
            pendingPilot = null;
            if (region != null) regionGraphics = new OpenRegionGraphics(xr != null ? 4 : pilot.Quality);
            string weatherId = pilotEnvironment[pilot.Weather];
            var environment = EnvironmentProfile.Find(region != null && weatherId == "clear" ? EnvironmentProfile.Clear : weatherId);
            if (environment != null) gameObject.AddComponent<EnvironmentView>().Apply(environment, pilot.Quality >= 2);
            if (region != null)
                RenderSettings.fogDensity *= pilot.Weather switch { 0 or 5 or 6 => .19f, 2 => .46f, 4 => .39f, _ => .28f };
            if (region != null && pilot.Weather == 0 && RenderSettings.sun != null)
            {
                var key = RenderSettings.sun;
                key.transform.rotation = Quaternion.Euler(36, -31, 0);
                key.color = Mathf.CorrelatedColorTemperatureToRGB(5150);
                key.intensity = 1.52f;
                key.shadowStrength = .79f;
                RenderSettings.ambientSkyColor = new Color(.74f, .81f, .92f);
                RenderSettings.ambientEquatorColor = new Color(.54f, .61f, .68f);
                RenderSettings.ambientGroundColor = new Color(.34f, .38f, .3f);
                RenderSettings.fogColor = new Color(.59f, .69f, .78f);
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogDensity = .00245f;
            }
            if (region != null && pilot.Weather == 7)
            {
                RenderSettings.fogColor = new Color(.145f, .185f, .25f);
                RenderSettings.ambientSkyColor = new Color(.36f, .43f, .57f);
                RenderSettings.ambientEquatorColor = new Color(.29f, .33f, .46f);
            }
            if (pilot.Weather == 5 && RenderSettings.sun != null)
                RenderSettings.sun.transform.rotation = Quaternion.Euler(20, 100, 0);
            observer.allowMSAA = onboard.allowMSAA = pilot.Quality is 1 or 2 or 3 or 4;
            foreach (Camera camera in new[] { observer, onboard })
            {
                var urp = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (urp == null) continue;
                urp.renderShadows = pilot.Quality >= 1;
                if (region != null) urp.requiresDepthTexture = true;
                if (region != null && xr == null && pilot.Quality is 2 or 3)
                {
                    urp.requiresColorTexture = true;
                    if (QualitySettings.renderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline &&
                        pipeline.rendererDataList.Length > 1 && pipeline.rendererDataList[1]?.name == "Flight Landscape")
                        urp.SetRenderer(1);
                }
                urp.renderPostProcessing = pilot.Quality is 2 or 3;
            }
            if (flightWorld != null)
                observer.farClipPlane = onboard.farClipPlane = pilot.Quality switch
                { 0 => 160, 1 => 205, 2 => 265, 3 => 330, _ => 200 };
            if (region != null)
            {
                observer.farClipPlane = onboard.farClipPlane = pilot.Quality switch { 0 => 520, 3 => 1350, 4 => 640, _ => 920 };
                if (pilot.Quality is 2 or 3 && PlayerPrefs.GetInt("AeroTrain.PilotPhotoreal", 1) == 1)
                    regionCamera = new PhotorealCameraProfile(transform, pilot.Weather);
            }
            observer.allowHDR = onboard.allowHDR = pilot.Quality >= 2;
            if (flightWorld != null)
            {
                if (!(InputModeManager.QaRequested && Environment.GetCommandLineArgs().Contains("--visual-baseline")))
                    visualWorld = new FlightWorldArt(transform, region != null ? FlightSite.Training : pilot.Site, pilot.Quality, pilot.Weather);
                if (region != null && GameObject.Find("Луг")?.GetComponent<MeshRenderer>() is MeshRenderer meadow)
                    meadow.enabled = false;
                siteAmbience = gameObject.AddComponent<AudioSource>();
                siteAmbience.clip = Resources.Load<AudioClip>(pilot.Site == FlightSite.Industrial ? "WorldAudio/IndustrialYard" : "WorldAudio/Wind");
                siteAmbience.loop = true;
                siteAmbience.volume = OperatorPreferences.AmbienceVolume * .45f;
                if (siteAmbience.clip != null) siteAmbience.Play();
            }
            Transform craft = onboard.transform.parent.parent;
            craft.gameObject.isStatic = false;
            flight = craft.gameObject.AddComponent<DroneFlightController>();
            flight.Assisted = !pilot.Manual;
            flight.UnlimitedEnergy = region != null && pilot.Exploration;
            flight.Charge = pilot.LowBattery ? 16 : 100;
            flight.Wind = pilot.Weather is 0 or 5 ? Vector3.zero : new Vector3(.26f, 0, -.12f) * (pilot.Weather == 6 ? 5 : pilot.Weather);
            flight.Hit += PlayFlightImpact;
            if (region != null && pilot.Quality > 0) flight.SoilTouchdown += EmitRegionContact;
            physicalAircraft = new TrainingAircraftView(craft);
            home = craft.position;
            originalObserver = observer.transform.position;
            originalAngle = observer.transform.eulerAngles;
            operatorListener = observer.GetComponent<AudioListener>();
            if (operatorListener != null && xr == null) fpvListener = onboard.gameObject.AddComponent<AudioListener>();
            onboard.transform.localRotation = Quaternion.Euler(region != null ? 3 : 12, 0, 0);
            gimbal = new DroneCameraGimbal(onboard.transform, craft, flight.Damage);
            if (region != null) gimbal.Aim(-9);
            if (pilot.Mission == 10)
            {
                flight.Damage.Impact(3.2f, new Vector3(.25f, 0, -.2f));
                initialImpacts = flight.Damage.Impacts;
            }
            onboard.fieldOfView = 75;
            if (inspection != null) inspection.enabled = false;
            pilotInput = new PilotFlightInput(xr != null);
            flightAudio = craft.gameObject.AddComponent<AudioSource>();
            flightAudio.clip = Resources.Load<AudioClip>("WorldAudio/Motor");
            flightAudio.loop = true; flightAudio.spatialBlend = .65f;
            impactAudio = Resources.Load<AudioClip>("WorldAudio/Alert");
            if (flightAudio.clip != null) flightAudio.Play();
            flightAudio.volume = 0;
            BuildFlightMission();
            if (pilot.Weather == 4 && pilot.Quality > 0) CreatePilotParticles(craft, true);
            ChangePilotCamera(pilot.View);
            ShowPilotHud();
            worldLoadingMs = (Time.realtimeSinceStartupAsDouble - requestedAt) * 1000;
            requestedAt = 0;
            if (InputModeManager.QaRequested)
            {
                string[] args = Environment.GetCommandLineArgs();
                scriptedRegionEvidence = region != null && (args.Contains("--region-tour") ||
                    args.Contains("--region-collision") || args.Contains("--region-weather-flight"));
                if (scriptedRegionEvidence)
                {
                    focused = true;
                    UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior =
                        UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
                    StartCoroutine(RecordRegionFlight(args.Contains("--region-collision")));
                }
                else if (region != null && args.Contains("--region-zones")) StartCoroutine(SampleRegionZones());
                else if (region != null && args.Contains("--region-comparison")) StartCoroutine(CaptureRegionComparison());
                else if (args.Contains("--pilot-smoke")) StartCoroutine(VerifyWindowsFlight());
            }
        }

        void BuildFlightMission()
        {
            Vector3 target = new(8, 2, 17);
            Vector3[] route = { new(1, 2.2f, 3.5f) };
            PilotingGoal[] goals = pilot.Mission switch
            {
                1 => new[] { PilotingGoal.Arm, PilotingGoal.Lift, PilotingGoal.Hover, PilotingGoal.Zone, PilotingGoal.Turn, PilotingGoal.Land },
                2 => new[] { PilotingGoal.Lift, PilotingGoal.Zone, PilotingGoal.Turn, PilotingGoal.Land },
                3 => new[] { PilotingGoal.Lift, PilotingGoal.Gate, PilotingGoal.Land },
                4 => new[] { PilotingGoal.Lift, PilotingGoal.Orbit, PilotingGoal.Land },
                5 => new[] { PilotingGoal.Lift, PilotingGoal.Follow, PilotingGoal.Land },
                6 or 9 => new[] { PilotingGoal.Lift, PilotingGoal.Frame, PilotingGoal.Land },
                8 => new[] { PilotingGoal.Lift, PilotingGoal.Orbit, PilotingGoal.Land },
                10 => new[] { PilotingGoal.Lift, PilotingGoal.Zone, PilotingGoal.Land },
                7 => new[] { PilotingGoal.Lift, PilotingGoal.Zone, PilotingGoal.Land },
                _ => Array.Empty<PilotingGoal>()
            };
            switch (pilot.Mission)
            {
                case 2: route = new[] { new Vector3(-4, 2.5f, 4), new Vector3(1, 5, 9), new Vector3(8, 3.6f, 9) }; break;
                case 3: route = new[] { new Vector3(-1, 2.4f, 3), new Vector3(4.5f, 3.7f, 8), new Vector3(3, 4.9f, 13) }; break;
                case 4:
                    target = new Vector3(-10.4f, 3, 27);
                    route = new[] { new Vector3(-10, 6, 15), new Vector3(2.7f, 6, 27),
                        new Vector3(-10, 6, 39), new Vector3(-23.5f, 6, 27) };
                    break;
                case 5: StartServiceVehicle(); break;
                case 6: route = new[] { new Vector3(8, 5.4f, 8) }; break;
                case 7: route = new[] { new Vector3(-2, 2.2f, 1) }; break;
                case 8: route = new[] { new Vector3(8, 5, 8), new Vector3(19, 5, 17), new Vector3(8, 5, 27), new Vector3(-2, 5, 17) }; break;
                case 10: route = new[] { new Vector3(-3, 2.5f, 2) }; break;
            }
            string objectName = pilot.Mission switch { 4 => "Ангар обслуживания", 6 or 8 => "Техническое здание", 9 => "Склад приёмки", _ => null };
            if (objectName != null) inspectionTarget = GameObject.Find(objectName)?.transform;
            if (pilot.Mission == 9 && inspectionTarget != null)
            {
                var renderers = inspectionTarget.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length > 0)
                {
                    Bounds roof = renderers[0].bounds;
                    foreach (var renderer in renderers) roof.Encapsulate(renderer.bounds);
                    target = new Vector3(roof.center.x, roof.max.y + .08f, roof.center.z - 1);
                    if (Physics.Raycast(target + Vector3.up * 2, Vector3.down, out var hit, roof.size.y + 3) &&
                        hit.transform.IsChildOf(inspectionTarget)) target.y = hit.point.y + .08f;
                    route = new[] { target + new Vector3(0, 5, -2.8f) };
                }
            }
            flightMission = new PilotingMission(goals, home, target, route);
            markers = new LineRenderer[route.Length];
            markerMaterial = new Material(Shader.Find("Sprites/Default"));
            for (int i = 0; i < markers.Length; i++)
            {
                var marker = new GameObject("Метка полёта");
                marker.transform.SetParent(transform, false);
                var line = marker.AddComponent<LineRenderer>();
                line.sharedMaterial = markerMaterial;
                line.positionCount = 5;
                line.widthMultiplier = .043f;
                markers[i] = line;
            }
            if (pilot.Mission == 3) BuildCoursePosts(route);
            if (pilot.Mission == 9) DrawRoofDefect(target);
            UpdateFlightMarkers();
        }

        void DrawRoofDefect(Vector3 center)
        {
            var defect = new GameObject("Учебный дефект кровли");
            defect.transform.SetParent(transform);
            var line = defect.AddComponent<LineRenderer>();
            line.sharedMaterial = markerMaterial;
            line.startColor = line.endColor = new Color(.19f, .08f, .045f);
            line.widthMultiplier = .13f;
            line.positionCount = 5;
            line.SetPositions(new[] { center + new Vector3(-.83f, 0, -.39f), center + new Vector3(-.40f, 0, .07f),
                center + new Vector3(-.08f, 0, -.12f), center + new Vector3(.41f, 0, .32f), center + new Vector3(.73f, 0, .1f) });
        }

        void BuildCoursePosts(Vector3[] route)
        {
            var source = GameObject.Find("Опора освещения перрона");
            if (source == null) return;
            foreach (Vector3 gate in route)
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 location = new(gate.x + 1.62f * side, 0, gate.z);
                if (Physics.Raycast(location + Vector3.up * 2, Vector3.down, out var ground, 5))
                    location.y = ground.point.y;
                var post = Instantiate(source, location, Quaternion.identity, transform);
                post.name = "Опора створа";
                var renderers = post.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0) continue;
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                float desiredHeight = gate.y + 1.1f - location.y;
                post.transform.localScale *= desiredHeight / Mathf.Max(.1f, bounds.size.y);
                if (post.GetComponentInChildren<Collider>() == null)
                {
                    var barrier = new GameObject("Коллайдер опоры");
                    barrier.transform.SetParent(transform);
                    barrier.transform.position = location + Vector3.up * desiredHeight * .5f;
                    barrier.AddComponent<BoxCollider>().size = new Vector3(.28f, desiredHeight, .28f);
                }
            }
        }

        void StartServiceVehicle()
        {
            var car = GameObject.Find("Служебный автомобиль");
            if (car == null) return;
            foreach (var child in car.GetComponentsInChildren<Transform>(true)) child.gameObject.isStatic = false;
            var box = car.GetComponent<BoxCollider>() ?? car.AddComponent<BoxCollider>();
            box.center = new Vector3(0, .76f, 0);
            box.size = new Vector3(1.85f, 1.5f, 4.1f);
            serviceVehicle = car.AddComponent<Rigidbody>();
            serviceVehicle.isKinematic = true;
            serviceVehicle.interpolation = RigidbodyInterpolation.Interpolate;
            vehicleRoute = new[] { new Vector3(1.2f, .035f, 4.2f), new Vector3(10, .035f, 5.6f),
                new Vector3(11, .035f, 10), new Vector3(4, .035f, 9.5f) };
            vehicleLeg = 1;
        }

        void FixedUpdate()
        {
            if (flight == null || flightPause || flightEnded) return;
            if (serviceVehicle != null)
            {
                Vector3 delta = vehicleRoute[vehicleLeg] - serviceVehicle.position;
                if (delta.sqrMagnitude < .09f) vehicleLeg = (vehicleLeg + 1) % vehicleRoute.Length;
                else
                {
                    serviceVehicle.MovePosition(Vector3.MoveTowards(serviceVehicle.position, vehicleRoute[vehicleLeg], 1.55f * Time.fixedDeltaTime));
                    serviceVehicle.MoveRotation(Quaternion.RotateTowards(serviceVehicle.rotation, Quaternion.LookRotation(delta), 120 * Time.fixedDeltaTime));
                }
            }
            if (flight.Motors || flight.Airborne) flightSeconds += Time.fixedDeltaTime;
            Vector3 aim = serviceVehicle != null ? serviceVehicle.position + Vector3.up * .75f : flightMission.Target;
            var goal = flightMission.Current;
            bool visible = goal is PilotingGoal.Orbit or PilotingGoal.Frame or PilotingGoal.Follow && TargetVisible(aim);
            flightMission.Observe(new FlightObservation(flight.Body.position, flight.Body.rotation.eulerAngles.y, flight.Height,
                flight.Body.linearVelocity.magnitude, flight.Motors, flight.Landed, visible, pilotCapture), Time.fixedDeltaTime, aim);
            pilotCapture = false;
            if (flightMission.Finished) EndPiloting(true);
            else if ((flight.Damage.Critical || flight.Charge <= 0) && (flight.Landed || flight.Height > 82 || flight.Body.position.y < -5))
                EndPiloting(false);
            else if (flight.Body.position.y < -5 || (region != null
                ? !region.ContainsFlightSpace(flight.Body.position)
                : flight.Body.position.sqrMagnitude > 40000)) EndPiloting(false);
        }

        bool TargetVisible(Vector3 point)
        {
            if (flight.Damage[DroneDamageSystem.Camera] < .22f) return false;
            Vector3 projected = onboard.WorldToViewportPoint(point);
            if (projected.z <= 0 || projected.x is < .1f or > .9f || projected.y is < .12f or > .88f) return false;
            Vector3 offset = point - onboard.transform.position;
            if (!Physics.Raycast(onboard.transform.position, offset.normalized, out var hit,
                offset.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return true;
            return serviceVehicle != null && hit.rigidbody == serviceVehicle ||
                inspectionTarget != null && hit.transform.IsChildOf(inspectionTarget);
        }

        void UpdateFlightMarkers()
        {
            bool gate = flightMission.Current == PilotingGoal.Gate;
            bool path = gate || flightMission.Current is PilotingGoal.Zone or PilotingGoal.Orbit or PilotingGoal.Frame or PilotingGoal.Land;
            Vector3 p = flightMission.Focus;
            for (int i = 0; i < markers.Length; i++) markers[i].enabled = i == 0 && path && !pilot.Control;
            if (!path || pilot.Control) return;
            var line = markers[0];
            line.startColor = line.endColor = Color.cyan;
            Vector3 side = Vector3.right * (gate ? 1.35f : .85f);
            Vector3 up = gate ? Vector3.up * 1.05f : Vector3.forward * .85f;
            if (!gate && flightMission.Current != PilotingGoal.Land) p.y -= .55f;
            line.SetPosition(0, p - side - up);
            line.SetPosition(1, p + side - up);
            line.SetPosition(2, p + side + up);
            line.SetPosition(3, p - side + up);
            line.SetPosition(4, p - side - up);
        }

        void TickPiloting()
        {
            if (!flightPause) region?.Tick();
            if (focused)
            {
                if (pilotInput.Pause.WasPressedThisFrame() && !flightEnded) SetPilotPause(!flightPause);
                if (pilotInput.Restart.WasPressedThisFrame()) { LaunchPilot(pilot); return; }
                if (!flightPause && pilotInput.View.WasPressedThisFrame()) CyclePilotCamera();
                if (!flightPause && pilotInput.Help.WasPressedThisFrame()) { cleanView = false; flightHelp = !flightHelp; ShowPilotHud(); }
                if (!flightPause && pilotInput.Telemetry.WasPressedThisFrame()) { cleanView = false; extraFlightTelemetry = !extraFlightTelemetry; ShowPilotHud(); }
                if (!flightPause && xr == null && pilotInput.CleanView.WasPressedThisFrame())
                {
                    cleanView = !cleanView;
                    SetInstrumentsVisible(!cleanView);
                }
            }
            if (!(focused && !flightPause && !flightEnded)) flight.Command = Vector4.zero;
            else
            {
                ReadFlightControls();
                if (pilotInput.Capture.WasPressedThisFrame()) RequestPhoto();
            }
            if (!flightPause && !flightEnded)
            {
                physicalAircraft.DisplayPhysical(flight, Time.deltaTime);
                flightAudio.volume = flight.Motors ? .24f * OperatorPreferences.AircraftVolume : 0;
                flightAudio.pitch = Mathf.Clamp(.82f + flight.Command.y * .16f + flight.Body.linearVelocity.magnitude * .035f
                    - (1 - flight.Damage.Lift) * .39f, .52f, 1.45f);
            }
            bool cameraLost = flight.Damage[DroneDamageSystem.Camera] < .22f;
            if (fpvLoss != null)
            {
                float loss = 1 - flight.Damage[DroneDamageSystem.Camera];
                fpvLoss.enabled = loss > .02f;
                fpvLoss.color = cameraLost ? Ink : new Color(.15f, .25f, .27f, loss * .50f);
            }
            if (cockpitScreen != null) cockpitScreen.color = cameraLost ? Color.black : Color.Lerp(Color.white, new Color(.48f, .58f, .57f), (1 - flight.Damage[DroneDamageSystem.Camera]) * .85f);
            if (photoStatus != null) photoStatus.text = Time.unscaledTime < photoUntil ? photoMessage : "";
            UpdatePilotMap();
            if (leftDot != null)
            {
                leftDot.anchoredPosition = new Vector2(flight.Command.w, flight.Command.y) * 30;
                rightDot.anchoredPosition = new Vector2(flight.Command.x, flight.Command.z) * 30;
            }
            if (Time.unscaledTime < refreshFlight) return;
            refreshFlight = Time.unscaledTime + .1f;
            UpdateFlightMarkers();
            RefreshInstruments();
        }

        void PlayFlightImpact(float speed)
        {
            if (region != null && pilot.Quality > 0) EmitRegionContact(speed);
            if (smoke == null && (flight.Damage.Critical || flight.Damage.Lift < .76f))
                smoke = CreatePilotParticles(flight.transform, false);
            if (impactAudio != null) flightAudio.PlayOneShot(impactAudio, Mathf.Clamp01(speed / 9) * OperatorPreferences.InterfaceVolume);
        }

        void CyclePilotCamera()
        {
            if (xr != null) { vrScreenVisible = !vrScreenVisible; ShowPilotHud(); return; }
            int next = NextPilotView(pilot.View);
            if (pilot.Mission != 0 && !flightEnded && next == 0) next = 1;
            ChangePilotCamera(next);
            ShowPilotHud();
        }

        bool vrScreenVisible = true;
        static int NextPilotView(int mode) => mode switch { 1 => 2, 2 => 4, 4 => 0, 0 => 3, _ => 1 };

        void ChangePilotCamera(int mode)
        {
            SetMouseLook(false);
            pilot.View = mode;
            orbitYaw = orbitPitch = 0;
            orbitDistance = mode == 3 ? 4.6f : 3.25f;
            if (fpvListener != null)
            {
                operatorListener.enabled = mode != 1;
                fpvListener.enabled = mode == 1;
            }
            freshCamera = true;
            float fov = PlayerPrefs.GetFloat("AeroTrain.PilotFov", 72);
            observer.fieldOfView = fov;
            onboard.fieldOfView = fov;
            if (xr != null || mode == 4)
            {
                if (pilotFeed == null) pilotFeed = new RenderTexture(pilot.Quality >= 2 ? 1024 : 640, pilot.Quality >= 2 ? 576 : 360, 24);
                onboard.targetTexture = pilotFeed;
                onboard.enabled = true;
                observer.enabled = true;
                return;
            }
            onboard.targetTexture = null;
            onboard.enabled = mode == 1;
            observer.enabled = mode != 1;
        }

        void LateUpdate()
        {
            if (flight == null) return;
            if (!flightPause) gimbal.Render(Time.unscaledDeltaTime, Time.unscaledTime);
            regionCamera?.Adapt(onboard.transform.position, Time.unscaledDeltaTime);
            if (xr != null || pilot.View == 1 || flightPause && !freshCamera) return;
            var eye = observer.transform;
            if (pilot.View is 2 or 4)
            {
                eye.SetPositionAndRotation(originalObserver, Quaternion.Euler(originalAngle.x + operatorPitch, originalAngle.y + operatorYaw, 0));
                freshCamera = false;
                return;
            }
            Vector3 point = flight.transform.position + Vector3.up * .30f;
            Quaternion direction = Quaternion.Euler(0, flight.transform.eulerAngles.y, 0);
            Vector3 desired = pilot.View == 0 ? point + direction * new Vector3(0, 1.8f, -4.7f)
                : point + new Vector3(4.3f, 3.4f, -3.2f);
            if (pilot.View is 0 or 3)
            {
                Vector3 arm = desired - point;
                Quaternion orbit = Quaternion.AngleAxis(orbitYaw, Vector3.up) *
                    Quaternion.AngleAxis(orbitPitch, Vector3.Cross(arm.normalized, Vector3.up).normalized);
                desired = point + orbit * arm.normalized * orbitDistance;
            }
            Vector3 offset = desired - point;
            if (Physics.SphereCast(point + Vector3.up * .34f, .18f, offset.normalized, out var hit,
                offset.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.rigidbody != flight.Body)
                desired = point + offset.normalized * Mathf.Max(.48f, hit.distance - .24f);
            float alpha = freshCamera ? 1 : 1 - Mathf.Exp(-9 * Time.unscaledDeltaTime);
            eye.position = Vector3.Lerp(eye.position, desired, alpha);
            if ((point - eye.position).sqrMagnitude > .01f)
                eye.rotation = Quaternion.Slerp(eye.rotation, Quaternion.LookRotation(point - eye.position), alpha);
            freshCamera = false;
        }

        void SetPilotPause(bool value)
        {
            if (value)
            {
                SetMouseLook(false);
                pilotInput.ClearKeyboard();
                climbing = false;
            }
            flightPause = value;
            flight.Pause(value);
            Time.timeScale = value ? 0 : 1;
            if (flightAudio != null) { if (value) flightAudio.Pause(); else flightAudio.UnPause(); }
            ShowPilotHud();
        }

        void EndPiloting(bool reachedGoals)
        {
            flightEnded = true;
            flightSuccess = reachedGoals && flight.Damage.Impacts == initialImpacts && flight.LastLandingSpeed < 2;
            if (flightSuccess) PlayerPrefs.SetInt("AeroTrain.Campaign2." + pilot.Mission, 1);
            SetPilotPause(true);
            Debug.Log($"PILOT RESULT mission={pilot.Mission} goals={flightMission.Index}/{flightMission.Count} impacts={flight.Damage.Impacts} success={flightSuccess}");
        }

        void ShowPilotHud()
        {
            NewPage();
            fpvLoss = null; cockpitScreen = null; leftDot = rightDot = null; mapDrone = mapGoal = null;
            if (pilot.View == 1 && xr == null && !flightPause)
            {
                fpvLoss = Rect(page, "Потеря видеосигнала", 0, 0, 1440, 900).gameObject.AddComponent<Image>();
                fpvLoss.rectTransform.anchorMin = Vector2.zero;
                fpvLoss.rectTransform.anchorMax = Vector2.one;
                fpvLoss.rectTransform.sizeDelta = new Vector2(1600, 900);
                fpvLoss.rectTransform.pivot = new Vector2(.5f, .5f);
                fpvLoss.rectTransform.anchoredPosition = Vector2.zero;
                fpvLoss.color = Ink; fpvLoss.raycastTarget = false;
                fpvLoss.enabled = flight.Damage[DroneDamageSystem.Camera] < .22f;
            }
            BuildInstruments();
            RefreshInstruments();
            if (pilot.View == 1 && xr == null && !flightPause)
                Label("+", 705, 425, 30, 50, 25, Color.white).alignment = TextAnchor.MiddleCenter;
            if ((pilot.View == 4 && xr == null || xr != null && vrScreenVisible) && !flightPause)
            {
                Plate(290, 184, 839, 493, Ink);
                cockpitScreen = Rect(page, "Экран пульта", 308, 208, 802, 451).gameObject.AddComponent<RawImage>();
                cockpitScreen.texture = pilotFeed;
                cockpitScreen.raycastTarget = false;
                leftDot = StickAt(155);
                rightDot = StickAt(1185);

                RectTransform StickAt(int x)
                {
                    var plate = Rect(page, "Стик", x, 607, 75, 75);
                    plate.gameObject.AddComponent<Image>().color = FlightGlass;
                    var dot = Rect(plate, "Положение стика", 0, 0, 15, 15);
                    dot.anchorMin = dot.anchorMax = new Vector2(.5f, .5f);
                    dot.pivot = Vector2.one * .5f;
                    dot.gameObject.AddComponent<Image>().color = FlightGold;
                    return dot;
                }
                FlightButton("Подвес вверх", 1005, 702, 177, () => gimbal.Aim(-12));
                FlightButton("Подвес вниз", 1193, 702, 180, () => gimbal.Aim(12));
            }
            if (xr != null && !flightPause) FlightButton("Центрировать", 752, 704, 211, xr.Recenter);
            if (flightEnded && xr == null)
                FlightButton("Осмотреть аппарат", 1065, 807, 300, () => { ChangePilotCamera(0); ShowPilotHud(); });
            if (flightHelp && !flightPause)
            {
                Plate(35, 181, 530, 315, FlightGlass);
                Label("WASD   Движение     R / F   Высота     Q / E   Поворот\n" +
                    "G   Двигатели     T   Автовзлёт со стабилизацией\n" +
                    "Ctrl   Точный ход     Shift   Полная скорость\n" +
                    "ПКМ + мышь   Поворот и наклон камеры в FPV\n" +
                    "I / K или колесо   Подвес     V   Горизонт\n" +
                    "Внешний вид   ПКМ   Облёт     Колесо   Зум\n" +
                    "Пробел   Торможение со стабилизацией\n" +
                    "Tab   Карта и данные     H   Скрыть приборы\n" +
                    "C   Камера     X   Снимок     Esc   Пауза",
                    54, 194, 494, 287, 18, Color.white);
            }
            if (!flightPause)
            {
                foreach (Button button in page.GetComponentsInChildren<Button>())
                    button.navigation = new Navigation { mode = Navigation.Mode.None };
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                return;
            }
            Plate(371, 223, 692, 484, Ink);
            Plate(371, 223, 692, 4, FlightGold);
            Label(flightEnded ? flightSuccess ? "Задание выполнено" : "Полёт завершён" : "Пауза", 410, 255, 620, 71, 42, Color.white, true);
            if (flightEnded)
            {
                Label($"Цели {flightMission.Index}/{flightMission.Count} · Столкновения {flight.Damage.Impacts}\nЗаряд {flight.Charge:F0}% · Полёт {flightSeconds:F0} с\nПосадка {flight.LastLandingSpeed:F1} м/с",
                    411, 340, 613, 139, 22, Muted);
                if (flightSuccess && pilot.Mission + 1 < pilotMissions.Length)
                    FlightButton("Следующее задание", 680, 508, 338, () =>
                        LaunchPilot(new PilotLaunch { Mission = pilot.Mission + 1, Industrial = pilot.Mission + 1 == 9, LowBattery = pilot.Mission + 1 == 7 }));
            }
            else FlightButton("Продолжить", 411, 418, 610, () => SetPilotPause(false), true);
            FlightButton("Повторить", 411, 508, 243, () => LaunchPilot(pilot));
            if (region != null && !flightEnded && flight.Landed && flight.Damage.Impacts > 0)
                FlightButton("Ремонт на месте", 680, 508, 338, () =>
                {
                    if (!flight.RepairOnGround()) return;
                    if (smoke != null) { Destroy(smoke.gameObject); smoke = null; }
                    ShowPilotHud();
                });
            FlightButton("В меню", 411, 572, 610, ReturnFromPilot);
            if (flightEnded) FlightButton("Свободный полёт", 411, 630, 610, () => LaunchPilot(new PilotLaunch { Industrial = pilot.Industrial }));
        }

        void EmitRegionContact(float speed)
        {
            if (markerMaterial == null) return;
            Vector3 at = flight.ContactPosition;
            if (contactDust == null)
            {
                var dust = new GameObject("Частицы контакта");
                dust.transform.SetParent(transform, false);
                contactDust = dust.AddComponent<ParticleSystem>();
                contactDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = contactDust.main;
                main.loop = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .52f);
                main.startSize = new ParticleSystem.MinMaxCurve(.027f, .072f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.55f, 1.65f);
                main.gravityModifier = .48f;
                main.maxParticles = 50;
                var emission = contactDust.emission;
                emission.enabled = false;
                var shape = contactDust.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.radius = .065f;
                shape.angle = 49;
                contactDust.GetComponent<ParticleSystemRenderer>().sharedMaterial = markerMaterial;
            }
            contactDust.transform.SetPositionAndRotation(at, Quaternion.LookRotation(flight.ContactNormal));
            var color = at.y < OpenRegionLayout.WaterHeight + .12f
                ? new Color(.71f, .84f, .90f, .55f) : new Color(.67f, .57f, .44f, .48f);
            contactDust.Emit(new ParticleSystem.EmitParams { startColor = color, applyShapeToPosition = true },
                Mathf.RoundToInt(Mathf.Clamp(speed * 2.7f, 4, 23)));
        }

        ParticleSystem CreatePilotParticles(Transform owner, bool precipitation)
        {
            var emitter = new GameObject(precipitation ? "Игровой дождь" : "Дым повреждения");
            emitter.transform.SetParent(owner, false);
            emitter.transform.localPosition = precipitation ? new Vector3(0, 7, 0) : Vector3.up * .2f;
            var particles = emitter.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = precipitation ? 380 : 75;
            main.startLifetime = precipitation ? .68f : 1.3f;
            main.startSpeed = precipitation ? 12 : .6f;
            main.startSize = precipitation ? .045f : .27f;
            main.startColor = precipitation ? new Color(.64f, .79f, .91f, .45f) : new Color(.52f, .51f, .50f, .35f);
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = precipitation ? new Vector3(17, .1f, 17) : Vector3.one * .12f;
            var emission = particles.emission;
            emission.rateOverTime = precipitation ? 460 : 32;
            emitter.transform.rotation = Quaternion.Euler(precipitation ? 90 : -90, 0, 0);
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = markerMaterial;
            if (precipitation)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 3;
            }
            return particles;
        }

        void ReturnFromPilot()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene(Menu);
        }

        void ReleasePilot()
        {
            SetMouseLook(false);
            if (mapTexture != null) Destroy(mapTexture);
            pilotInput?.Dispose();
            regionCamera?.Dispose();
            regionGraphics?.Dispose();
            region?.Dispose();
            visualWorld?.Dispose();
            flightWorld?.Dispose();
            if (markerMaterial != null) Destroy(markerMaterial);
            if (pilotFeed != null) { pilotFeed.Release(); Destroy(pilotFeed); }
            if (pilot != null) Time.timeScale = 1;
        }
    }
}

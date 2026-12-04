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
        Text flightReadout, flightHint, flightTitle, photoStatus;
        DroneCameraGimbal gimbal;
        RectTransform mapDrone, mapGoal;
        int initialImpacts;
        float operatorYaw, operatorPitch, photoUntil;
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
            requestedAt = Time.realtimeSinceStartupAsDouble;
            SceneManager.LoadScene(choice.Mission == 0 ? FlightWorld.Sites[(int)(choice.Industrial ? FlightSite.Industrial : choice.Site)].Scene : choice.Industrial ? "IndustrialLogistics" : "TrainingGround");
        }

        void ShowPilotCatalog()
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Полётные задания", 76, 53, 1220, 87, 55, Color.white, true);
            for (int i = 1; i < pilotMissions.Length; i++)
            {
                int index = i;
                int column = (i - 1) % 2, row = (i - 1) / 2;
                bool passed = PlayerPrefs.GetInt("AeroTrain.Campaign2." + index) != 0;
                Action(pilotMissions[i] + (passed ? "  ·  пройдено" : ""), 76 + column * 641, 172 + row * 95, 609,
                    () => LaunchPilot(new PilotLaunch { Mission = index, Industrial = index == 9, Manual = index == 8,
                        Weather = index == 8 ? 3 : 0, LowBattery = index == 7, Control = examFlight }), index == 1);
            }
            Label("Лётная программа · campaign-2", 76, 651, 1200, 50, 23, Muted);
            Action(examFlight ? "Подсказки · выключены" : "Подсказки · включены", 717, 701, 609,
                () => { examFlight = !examFlight; ShowPilotCatalog(); });
            Action("Свободный полёт", 76, 701, 398, ShowPilotSetup);
            Action("В меню", 76, 789, 398, () => ShowMenu(false));
        }

        void ShowPilotSetup()
        {
            NewPage();
            var c = configurator;
            Plate(0, 0, 1440, 900, Ink);
            Label("Свободный полёт", 76, 55, 1200, 93, 61, Color.white, true);
            var info = FlightWorld.Sites[(int)c.Site];
            var starts = FlightWorld.Starts(c.Site);
            var art = Resources.Load<Texture2D>("WorldKit/Preview-" + c.Site);
            if (art != null)
            {
                var preview = Rect(page, "Кадр локации", 76, 175, 690, 387).gameObject.AddComponent<RawImage>();
                preview.texture = art;
                preview.raycastTarget = false;
            }
            else LocationImage(TrainingLocation.LoadAvailable().FirstOrDefault(x => x.sceneName == info.Scene), 76, 175, 690, 387);
            Label(info.Name, 76, 574, 690, 55, 28, Color.white, true);
            Label(info.Environment + " · " + info.Description, 76, 634, 690, 88, 22, Muted);
            Action(info.Name, 825, 165, 541, () => { c.Site = (FlightSite)(((int)c.Site + 1) % FlightWorld.Sites.Length); c.Start = 0; ShowPilotSetup(); });
            Action("Старт · " + starts[c.Start].Name, 825, 222, 541, () => { c.Start = (c.Start + 1) % starts.Length; ShowPilotSetup(); });
            Action(c.Manual ? "Manual Flight" : "Assisted Flight", 825, 279, 541, () => { c.Manual = !c.Manual; ShowPilotSetup(); });
            Action(pilotWeather[c.Weather], 825, 336, 541, () => { c.Weather = (c.Weather + 1) % pilotWeather.Length; ShowPilotSetup(); });
            Action("Камера · " + pilotViews[c.View], 825, 393, 541, () => { c.View = NextPilotView(c.View); ShowPilotSetup(); });
            string battery = c.Exploration && c.Site == FlightSite.OpenRegion ? "Исследование · без разряда" :
                c.LowBattery ? "Аккумулятор · 16%" : "Аккумулятор · 100%";
            Action(battery, 825, 450, 541, () =>
            {
                if (c.Site == FlightSite.OpenRegion)
                {
                    if (c.Exploration) { c.Exploration = false; c.LowBattery = false; }
                    else if (c.LowBattery) { c.LowBattery = false; c.Exploration = true; }
                    else c.LowBattery = true;
                }
                else c.LowBattery = !c.LowBattery;
                ShowPilotSetup();
            });
            string[] quality = c.Site == FlightSite.OpenRegion
                ? new[] { "Performance", "Balanced", "Realistic", "Cinematic", "VR" }
                : new[] { "Low", "Medium", "High", "Ultra", "VR" };
            Action("Графика · " + quality[c.Quality], 825, 507, 541, () => { c.Quality = (c.Quality + 1) % quality.Length; ShowPilotSetup(); });
            Action("Начать полёт", 825, 600, 541, () => LaunchPilot(c), true);
            Action("В меню", 76, 789, 398, () => ShowMenu(false));
        }

        void PrepareFlightWorld()
        {
            if (pendingPilot == null || pendingPilot.Mission != 0) return;
            var selection = pendingPilot;
            if (selection.Industrial) selection.Site = FlightSite.Industrial;
            bool open = selection.Site == FlightSite.OpenRegion;
            Transform craft = onboard.transform.parent.parent;
            if (open) region = new OpenRegion(transform, craft, selection.Quality, selection.Weather);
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
            Plate(0, 0, 1440, 900, Ink);
            Label("Параметры полёта", 76, 60, 1200, 93, 62, Color.white, true);
            Slider("AeroTrain.PilotGain", "Чувствительность", .7f, 1.5f, 1, .1f, 188);
            Slider("AeroTrain.PilotDeadzone", "Мёртвая зона", 0, .3f, .12f, .03f, 255);
            Slider("AeroTrain.PilotFov", "Угол обзора", 55, 95, 72, 5, 322);
            Action(PlayerPrefs.GetInt("AeroTrain.PilotInvert") == 1 ? "Продольная ось · обратная" : "Продольная ось · обычная",
                76, 389, 485, () => { PlayerPrefs.SetInt("AeroTrain.PilotInvert", 1 - PlayerPrefs.GetInt("AeroTrain.PilotInvert")); ShowPilotSettings(); });
            bool photoreal = PlayerPrefs.GetInt("AeroTrain.PilotPhotoreal", 1) == 1;
            Action(photoreal ? "Цвет бортовой камеры · профиль" : "Цвет бортовой камеры · стандарт",
                76, 465, 590, () => { PlayerPrefs.SetInt("AeroTrain.PilotPhotoreal", photoreal ? 0 : 1); ShowPilotSettings(); });
            Action("В меню", 76, 784, 390, () => ShowMenu(false));

            void Slider(string key, string title, float minimum, float maximum, float fallback, float step, int y)
            {
                float value = PlayerPrefs.GetFloat(key, fallback);
                Label(title + "   " + value.ToString("0.##"), 76, y, 427, 50, 23, Color.white);
                Action("−", 530, y, 70, () => Shift(-step));
                Action("+", 620, y, 70, () => Shift(step));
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
            if (pilot.Weather == 5 && RenderSettings.sun != null)
                RenderSettings.sun.transform.rotation = Quaternion.Euler(20, 100, 0);
            observer.allowMSAA = onboard.allowMSAA = pilot.Quality is 1 or 2 or 3 or 4;
            foreach (Camera camera in new[] { observer, onboard })
            {
                var urp = camera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (urp == null) continue;
                urp.renderShadows = pilot.Quality >= 1;
                if (region != null) urp.requiresDepthTexture = true;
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
            onboard.transform.localRotation = Quaternion.Euler(12, 0, 0);
            gimbal = new DroneCameraGimbal(onboard.transform, craft, flight.Damage);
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
                if (pilotInput.View.WasPressedThisFrame()) CyclePilotCamera();
                if (pilotInput.Help.WasPressedThisFrame()) { flightHelp = !flightHelp; ShowPilotHud(); }
                if (pilotInput.Telemetry.WasPressedThisFrame()) { extraFlightTelemetry = !extraFlightTelemetry; ShowPilotHud(); }
            }
            if (!(focused && !flightPause && !flightEnded)) flight.Command = Vector4.zero;
            else
            {
                if (pilotInput.Motors.WasPressedThisFrame()) flight.ToggleMotors();
                flight.Command = pilotInput.Brake.IsPressed() && flight.Assisted ? Vector4.zero : pilotInput.Read();
                gimbal.Aim(pilotInput.Gimbal.ReadValue<float>() * Time.unscaledDeltaTime * 56);
                if (pilotInput.Capture.WasPressedThisFrame()) RequestPhoto();
                if (xr == null && pilot.View is 2 or 4 && pilotInput.LookHold.IsPressed())
                {
                    Vector2 look = pilotInput.Look.ReadValue<Vector2>();
                    operatorYaw = Mathf.Clamp(operatorYaw + look.x * .14f, -155, 155);
                    operatorPitch = Mathf.Clamp(operatorPitch - look.y * .14f, -55, 65);
                }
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
            var d = flight.Damage;
            string condition = d.Critical ? "КРИТИЧЕСКИЙ ОТКАЗ" : d.Impacts > 0 ? "Повреждение · " + d.PartName :
                flight.Charge < 20 ? "Низкий заряд · пора садиться" : flight.Motors ? "Двигатели запущены" : "Двигатели выключены · G";
            flightTitle.text = pilotMissions[pilot.Mission] + (flightMission.Count == 0 ? "" : $"   {flightMission.Index}/{flightMission.Count}");
            Vector3 speed = flight.Body.linearVelocity;
            Vector3 delta = flight.Body.position - home;
            float draw = flight.EstimatedDrain;
            float left = draw > 0 ? flight.Charge / draw / 60 : 0;
            float range = new Vector2(delta.x, delta.z).magnitude;
            string energy = flight.UnlimitedEnergy ? "Исследование · без разряда" : $"{flight.Charge:F0}%  ·  расчёт {left:F1} мин";
            flightReadout.text = $"{energy}    H {delta.y:+0.0;-0.0;0.0} м    D {range:F1} м\n" +
                $"{speed.magnitude:F1} м/с    V/S {speed.y:+0.0;-0.0;0.0}    Курс {flight.Body.rotation.eulerAngles.y:000}°    Подвес {gimbal.Pitch:F0}°\n" +
                $"{(flight.Motors ? "ДВИГАТЕЛИ ВКЛ" : "ДВИГАТЕЛИ ВЫКЛ")}  ·  {condition}";
            if (extraFlightTelemetry)
                flightReadout.text += $"\nТяга {d.Lift:P0}  ·  Камера {d[DroneDamageSystem.Camera]:P0}  ·  Стабилизация {d[DroneDamageSystem.Stabilizer]:P0}";
            flightReadout.color = d.Impacts > 0 || flight.Charge < 20 ? WarningColor : Color.white;
            flightHint.text = flightMission.Current == null && !flight.Motors && flight.CanArm
                ? "G · Запуск двигателей   /   R · Взлёт" : flightMission.Hint;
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
            pilot.View = mode;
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
                if (pilotFeed == null) pilotFeed = new RenderTexture(640, 360, 16);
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
            if (xr != null || pilot.View == 1) return;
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
            Plate(35, 35, 615, 145, Ink);
            flightTitle = Label("", 54, 43, 535, 36, 23, Accent, true);
            flightReadout = Label("", 54, 79, 570, 96, 19, Color.white);
            photoStatus = Label("", 52, 709, 772, 44, 18, Accent);
            BuildPilotMap();
            Plate(35, 765, 924, 48, Ink);
            flightHint = Label(flightMission.Hint, 52, 768, 890, 42, 20, Color.white);
            Label((flight.Assisted ? "ASSISTED" : "MANUAL") + "   /   " + (xr != null ? "Пульт OpenXR" : pilotViews[pilot.View]),
                1029, 40, 372, 49, 22, Color.white, true);
            Action("Двигатели", 35, 828, 178, () => { if (!flightPause) flight.ToggleMotors(); });
            Action("Камера", 228, 828, 155, CyclePilotCamera);
            Action("Снимок", 398, 828, 148, RequestPhoto);
            Action("Пауза", 562, 828, 156, () => { if (!flightEnded) SetPilotPause(!flightPause); });
            if (!flightPause)
                Action("Перезапуск", 735, 828, 204, () => LaunchPilot(pilot));
            if (pilot.View == 1 && xr == null && !flightPause)
            {
                Label("+", 708, 420, 30, 50, 27, Color.white);
                fpvLoss = Rect(page, "Потеря видеосигнала", 0, 171, 1440, 585).gameObject.AddComponent<Image>();
                fpvLoss.color = Ink; fpvLoss.raycastTarget = false;
                fpvLoss.enabled = flight.Damage[DroneDamageSystem.Camera] < .22f;
            }
            if (pilot.View == 4 && xr == null || xr != null && vrScreenVisible)
            {
                Plate(290, 184, 839, 493, Ink);
                cockpitScreen = Rect(page, "Экран пульта", 308, 208, 802, 451).gameObject.AddComponent<RawImage>();
                cockpitScreen.texture = pilotFeed;
                cockpitScreen.raycastTarget = false;
                leftDot = StickAt(155);
                rightDot = StickAt(1185);

                RectTransform StickAt(int x)
                {
                    var plate = Rect(page, "Стик", x, 666, 75, 75);
                    plate.gameObject.AddComponent<Image>().color = Surface;
                    var dot = Rect(plate, "Положение стика", 0, 0, 15, 15);
                    dot.anchorMin = dot.anchorMax = new Vector2(.5f, .5f);
                    dot.gameObject.AddComponent<Image>().color = Accent;
                    return dot;
                }
                Action("Подвес вверх", 1005, 702, 177, () => gimbal.Aim(-12));
                Action("Подвес вниз", 1193, 702, 180, () => gimbal.Aim(12));
            }
            if (xr != null) Action("Центрировать", 1040, 828, 220, xr.Recenter);
            if (flightEnded && xr == null)
                Action("Осмотреть аппарат", 1065, 828, 300, () => { ChangePilotCamera(0); ShowPilotHud(); });
            if (flightHelp && !flightPause)
            {
                Plate(35, 190, 510, 167, Ink);
                Label("WASD · курс движения   R/F · высота\nQ/E · поворот   C · камера   X · снимок\nSpace · торможение   Tab · телеметрия\nI/K · подвес   Правая кнопка мыши · обзор\nEsc · пауза   Backspace · перезапуск",
                    54, 204, 475, 132, 19, Color.white);
            }
            if (!flightPause)
            {
                foreach (Button button in page.GetComponentsInChildren<Button>())
                    button.navigation = new Navigation { mode = Navigation.Mode.None };
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                return;
            }
            Plate(371, 223, 692, 461, Ink);
            Label(flightEnded ? flightSuccess ? "Задание выполнено" : "Полёт завершён" : "Пауза", 410, 255, 620, 71, 42, Color.white, true);
            if (flightEnded)
            {
                Label($"Цели {flightMission.Index}/{flightMission.Count} · Столкновения {flight.Damage.Impacts}\nЗаряд {flight.Charge:F0}% · Полёт {flightSeconds:F0} с\nПосадка {flight.LastLandingSpeed:F1} м/с",
                    411, 340, 613, 139, 22, Muted);
                if (flightSuccess && pilot.Mission + 1 < pilotMissions.Length)
                    Action("Следующее задание", 680, 508, 338, () =>
                        LaunchPilot(new PilotLaunch { Mission = pilot.Mission + 1, Industrial = pilot.Mission + 1 == 9, LowBattery = pilot.Mission + 1 == 7 }));
            }
            else Action("Продолжить", 411, 418, 610, () => SetPilotPause(false), true);
            Action("Повторить", 411, 508, 243, () => LaunchPilot(pilot));
            if (region != null && !flightEnded && flight.Landed && flight.Damage.Impacts > 0)
                Action("Ремонт на месте", 680, 508, 338, () =>
                {
                    if (!flight.RepairOnGround()) return;
                    if (smoke != null) { Destroy(smoke.gameObject); smoke = null; }
                    ShowPilotHud();
                });
            Action("В меню", 411, 572, 610, ReturnFromPilot);
            if (flightEnded) Action("Свободный полёт", 411, 630, 610, () => LaunchPilot(new PilotLaunch { Industrial = pilot.Industrial }));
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

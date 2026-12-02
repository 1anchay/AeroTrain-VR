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
            public bool Industrial, Manual, Control, LowBattery;
        }

        static PilotLaunch pendingPilot;
        PilotLaunch pilot;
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
        ParticleSystem smoke;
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
        bool freshCamera;
        PilotLaunch configurator = new();
        static readonly string[] pilotMissions = { "Свободный полёт", "Первый полёт", "Маршрут и разворот",
            "Полоса препятствий", "Облёт ангара", "Сопровождение автомобиля", "Инспекция здания",
            "Посадка при низком заряде", "Осмотр здания с разных сторон", "Инспекция крыши и дефекта", "Посадка повреждённого дрона" };
        static readonly string[] pilotViews = { "Внешний учебный обзор", "Бортовая камера", "Оператор на земле", "Инспекция", "Пульт оператора" };
        static readonly string[] pilotWeather = { "Ясно", "Пасмурно", "Утренний туман", "Сумерки", "Дождь" };
        static readonly string[] pilotEnvironment = { "clear", "overcast", "morning-fog", "evening-dusk", "overcast" };

        void LaunchPilot(PilotLaunch choice)
        {
            Time.timeScale = 1;
            pendingPilot = choice;
            SceneManager.LoadScene(choice.Industrial ? "IndustrialLogistics" : "TrainingGround");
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
            var location = TrainingLocation.LoadAvailable().FirstOrDefault(x => x.sceneName == (c.Industrial ? "IndustrialLogistics" : "TrainingGround"));
            LocationImage(location, 76, 175, 690, 420);
            Label(location?.title ?? "Локация", 76, 619, 690, 54, 28, Color.white, true);
            Action(c.Industrial ? "Логистический комплекс" : "Учебный полигон", 835, 175, 522, () => { c.Industrial = !c.Industrial; ShowPilotSetup(); });
            Action(c.Manual ? "Manual Flight" : "Assisted Flight", 835, 237, 522, () => { c.Manual = !c.Manual; ShowPilotSetup(); });
            Action(pilotWeather[c.Weather], 835, 299, 522, () => { c.Weather = (c.Weather + 1) % pilotWeather.Length; ShowPilotSetup(); });
            Action("Камера · " + pilotViews[c.View], 835, 361, 522, () => { c.View = NextPilotView(c.View); ShowPilotSetup(); });
            Action(c.LowBattery ? "Аккумулятор · 16%" : "Аккумулятор · 100%", 835, 423, 522, () => { c.LowBattery = !c.LowBattery; ShowPilotSetup(); });
            Action("Начать полёт", 835, 545, 522, () => LaunchPilot(c), true);
            Action("В меню", 76, 789, 398, () => ShowMenu(false));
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
            var environment = EnvironmentProfile.Find(pilotEnvironment[pilot.Weather]);
            if (environment != null) gameObject.AddComponent<EnvironmentView>().Apply(environment);
            Transform craft = onboard.transform.parent.parent;
            craft.gameObject.isStatic = false;
            flight = craft.gameObject.AddComponent<DroneFlightController>();
            flight.Assisted = !pilot.Manual;
            flight.Charge = pilot.LowBattery ? 16 : 100;
            flight.Wind = pilot.Weather == 0 ? Vector3.zero : new Vector3(.48f, 0, -.21f) * pilot.Weather;
            flight.Hit += PlayFlightImpact;
            physicalAircraft = new TrainingAircraftView(craft);
            home = craft.position;
            originalObserver = observer.transform.position;
            originalAngle = observer.transform.eulerAngles;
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
            if (pilot.Weather == 4) CreatePilotParticles(craft, true);
            ChangePilotCamera(pilot.View);
            ShowPilotHud();
            if (InputModeManager.QaRequested && Environment.GetCommandLineArgs().Contains("--pilot-smoke")) StartCoroutine(VerifyWindowsFlight());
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
            else if (flight.Body.position.y < -5 || flight.Body.position.sqrMagnitude > 40000) EndPiloting(false);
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
            flightReadout.text = $"{flight.Charge:F0}%  ·  расчёт {left:F1} мин    H {delta.y:+0.0;-0.0;0.0} м    D {range:F1} м\n" +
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
            Action("В меню", 411, 572, 610, ReturnFromPilot);
            if (flightEnded) Action("Свободный полёт", 411, 630, 610, () => LaunchPilot(new PilotLaunch { Industrial = pilot.Industrial }));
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
            if (markerMaterial != null) Destroy(markerMaterial);
            if (pilotFeed != null) { pilotFeed.Release(); Destroy(pilotFeed); }
            if (pilot != null) Time.timeScale = 1;
        }
    }
}

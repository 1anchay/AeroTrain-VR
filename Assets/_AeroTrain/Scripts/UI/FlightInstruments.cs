using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        void SetMouseLook(bool active)
        {
            if (looking == active) return;
            looking = active;
            pendingYaw = 0;
            Cursor.lockState = active ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !active;
        }

        void StartAssistedClimb()
        {
            if (flightPause || climbing || !flight.Assisted || !flight.CanArm || flight.Height > .35f || flight.Damage.Impacts != 0) return;
            if (!flight.Motors) flight.ToggleMotors();
            climbAltitude = flight.Body.position.y + 2.2f;
            climbing = true;
        }

        void ReadFlightControls()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            if (pilotInput.Motors.WasPressedThisFrame()) flight.ToggleMotors();
            if (pilotInput.Takeoff.WasPressedThisFrame()) StartAssistedClimb();
            bool braking = pilotInput.Brake.IsPressed() && flight.Assisted;
            Vector4 command = pilotInput.Read(dt);
            SetMouseLook(xr == null && pilotInput.LookHold.IsPressed());
            if (looking)
            {
                Vector2 look = pilotInput.Look.ReadValue<Vector2>() * OperatorPreferences.Sensitivity;
                if (pilot.View == 1)
                {
                    pendingYaw = Mathf.Clamp(pendingYaw + look.x, -14, 14);
                    gimbal.Aim(-look.y);
                }
                else if (pilot.View is 0 or 3)
                {
                    orbitYaw += look.x;
                    orbitPitch = Mathf.Clamp(orbitPitch - look.y, -18, 49);
                }
                else
                {
                    operatorYaw = Mathf.Clamp(operatorYaw + look.x, -155, 155);
                    operatorPitch = Mathf.Clamp(operatorPitch - look.y, -55, 65);
                }
            }
            if (flight.Motors && !braking && looking && pilot.View == 1)
            {
                float degrees = Mathf.Max(.01f, flight.tuning.yawRate * dt);
                float applied = Mathf.Clamp(pendingYaw, -degrees, degrees);
                command.w = Mathf.Clamp(command.w + applied / degrees, -1, 1);
                pendingYaw -= applied;
            }
            else pendingYaw = 0;
            if (braking || !flight.Motors || Mathf.Abs(command.y) > .02f || flight.Damage.Impacts > 0)
                climbing = false;
            if (climbing)
            {
                float error = climbAltitude - flight.Body.position.y;
                if (error < .08f) climbing = false;
                else command.y = Mathf.Clamp(error * .36f - flight.Body.linearVelocity.y * .05f, .045f, .52f);
            }
            if (braking || !flight.Motors) pilotInput.ClearKeyboard();
            flight.Command = braking || !flight.Motors ? Vector4.zero : command;
            float wheel = xr == null ? Mathf.Clamp(pilotInput.Wheel.ReadValue<float>(), -1, 1) : 0;
            if (pilot.View is 0 or 3 && xr == null)
            {
                orbitDistance = Mathf.Clamp(orbitDistance - wheel * .5f, 1.5f, 12);
                wheel = 0;
            }
            gimbal.Aim(pilotInput.Gimbal.ReadValue<float>() * dt * 56 - wheel * 3);
            if (pilotInput.Level.WasPressedThisFrame()) gimbal.Aim(-gimbal.Pitch);
        }

        void SetInstrumentsVisible(bool visible)
        {
            instruments.alpha = visible ? 1 : 0;
            instruments.blocksRaycasts = instruments.interactable = visible;
        }

        void BuildInstruments()
        {
            takeoffButton = null;
            instruments = page.gameObject.AddComponent<CanvasGroup>();
            SetInstrumentsVisible(!cleanView || flightPause);
            refreshFlight = 0;
            Plate(32, 30, 395, 70, FlightGlass);
            Plate(32, 30, 4, 70, FlightGold);
            flightTitle = Label("", 52, 37, 363, 28, 19, Color.white, true);
            string view = xr != null ? "Пульт OpenXR" : pilotViews[pilot.View];
            Label((flight.Assisted ? "Стабилизация" : "Ручной режим") + "   /   " + view,
                52, 64, 364, 26, 16, FlightMuted);
            Plate(607, 30, 226, 45, FlightGlass);
            flightBearing = Label("", 613, 30, 214, 45, 19, Color.white, true);
            flightBearing.alignment = TextAnchor.MiddleCenter;
            Plate(1131, 30, 277, 50, FlightGlass);
            flightEnergy = Label("", 1145, 31, 245, 42, 18, Color.white, true);
            flightEnergy.alignment = TextAnchor.MiddleRight;
            batteryFill = Rect(page, "Заряд", 1131, 77, 277, 3).gameObject.AddComponent<Image>();
            batteryFill.raycastTarget = false;
            if (extraFlightTelemetry || flightMission.Count > 0 && !pilot.Control) BuildPilotMap();
            if (extraFlightTelemetry) Plate(32, 108, 612, 65, FlightGlass);
            flightHealth = Label("", 51, 113, 589, 55, 18, FlightGold, true);
            flightHealth.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1, -1);
            photoStatus = Label("", 360, 657, 720, 43, 20, Color.white, true);
            photoStatus.alignment = TextAnchor.MiddleCenter;
            photoStatus.gameObject.AddComponent<Shadow>();
            Plate(32, 759, 588, 107, FlightGlass);
            flightReadout = Label("", 50, 768, 550, 45, 23, Color.white, true);
            flightHint = Label("", 50, 808, 555, 52, 17, FlightMuted);
            flightHint.resizeTextForBestFit = true;
            flightHint.resizeTextMinSize = 14;
            flightHint.resizeTextMaxSize = 17;
            if (flightPause) return;
            int x = 640;
            Control("Двигатели", "G", 159, () => { if (!flightPause) flight.ToggleMotors(); });
            Control("Камера", "C", 132, CyclePilotCamera);
            Control("Снимок", "X", 128, RequestPhoto);
            Control("Пауза", "Esc", 134, () => { if (!flightEnded) SetPilotPause(!flightPause); });
            if (!flightPause) Control("Перезапуск", "Bksp", 187, () => LaunchPilot(pilot));
            if (!flightPause && xr == null && pilot.View != 4)
            {
                if (flight.Assisted && flight.Damage.Impacts == 0)
                    takeoffButton = FlightButton("Взлететь    T", 640, 759, 159, StartAssistedClimb, true, 44, 18);
                FlightButton("Управление    F1", 1208, 759, 200, () =>
                {
                    flightHelp = !flightHelp;
                    ShowPilotHud();
                }, height: 44, size: 17);
            }

            void Control(string title, string key, int width, System.Action action)
            {
                var button = FlightButton(title, x, 816, width, action, height: 50, size: 17);
                var text = button.GetComponentInChildren<Text>();
                text.rectTransform.sizeDelta = new Vector2(width - 57, 50);
                var hint = Label(key, 0, 0, 45, 50, 15, FlightGold, true);
                hint.rectTransform.SetParent(button.transform, false);
                hint.rectTransform.anchoredPosition = new Vector2(width - 49, 0);
                hint.alignment = TextAnchor.MiddleCenter;
                x += width + 7;
            }
        }

        void RefreshInstruments()
        {
            var damage = flight.Damage;
            var velocity = flight.Body.linearVelocity;
            var displacement = flight.Body.position - home;
            float distance = new Vector2(displacement.x, displacement.z).magnitude;
            int bearing = Mathf.RoundToInt(flight.Body.rotation.eulerAngles.y) % 360;
            flightTitle.text = pilotMissions[pilot.Mission] + (flightMission.Count == 0 ? "" : $"   {flightMission.Index}/{flightMission.Count}");
            flightBearing.text = $"{bearing:000}°    /    Кам. {-gimbal.Pitch:+0;-0;0}°";
            float minutes = flight.Charge / Mathf.Max(.16f, flight.EstimatedDrain) / 60;
            flightEnergy.text = flight.UnlimitedEnergy ? "Без разряда" : !flight.Motors ? $"Аккумулятор    {flight.Charge:F0}%" : $"{flight.Charge:F0}%    ·    ≈ {minutes:F1} мин";
            batteryFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 277 * Mathf.Clamp01(flight.Charge / 100));
            batteryFill.color = flight.Charge < 20 ? WarningColor : new Color(.34f, .92f, .66f);
            flightReadout.text = $"H  {displacement.y:F1} м      D  {distance:F1} м      {velocity.magnitude:F1} м/с";
            flightHealth.text = damage.Critical ? "КРИТИЧЕСКИЙ ОТКАЗ" : damage.Impacts > 0
                ? $"Повреждение · {damage.PartName}   /   Тяга {damage.Lift:P0}" : flight.Charge < 20 ? "Низкий заряд · пора садиться" : "";
            if (extraFlightTelemetry)
                flightHealth.text += (flightHealth.text.Length == 0 ? "" : "\n") + $"Камера {damage[DroneDamageSystem.Camera]:P0}  ·  Стабилизация {damage[DroneDamageSystem.Stabilizer]:P0}  ·  V/S {velocity.y:+0.0;-0.0;0.0} м/с";
            if (cleanView && (flight.Charge < 20 || damage.Impacts > 0))
            {
                cleanView = false;
                SetInstrumentsVisible(true);
            }
            flightHint.text = climbing ? "Набор высоты   ·   Пробел для отмены" :
                flightMission.Current != null ? flightMission.Hint :
                !flight.Motors ? "G   Запуск двигателей     /     R   Набор высоты" :
                flight.Landed ? "Двигатели включены    ·    R   Набор высоты" :
                $"В полёте    ·    V/S {velocity.y:+0.0;-0.0;0.0} м/с    ·    Tab   Карта    /    H   Скрыть";
            if (takeoffButton != null) takeoffButton.gameObject.SetActive(flight.Height <= .35f && (!flight.Airborne || flight.Landed) && !climbing && flight.CanArm && damage.Impacts == 0);
        }

        Button takeoffButton;
    }
}

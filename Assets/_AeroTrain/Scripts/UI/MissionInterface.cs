using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        const int VideoX = 421, VideoY = 162, VideoW = 640, VideoH = 360;
        static readonly Color WarningColor = new(1f, .71f, .35f);
        Transform[] missionObjects;
        Renderer[] missionRenderers;
        Vector3[] originalPointPositions;
        Button[] pointButtons;
        Text missionGoal, missionReading, missionMessage, missionSignal;
        string instructorMessage;
        bool quitting;

        void BindMission()
        {
            if (!scenario.IsMission) return;
            missionObjects = scenario.missionPoints.Select(p => GameObject.Find(p.sceneObject)?.transform).ToArray();
            missionRenderers = missionObjects.Select(t => t != null ? t.GetComponentInChildren<Renderer>() : null).ToArray();
            originalPointPositions = missionObjects.Select(t => t != null ? t.position : Vector3.zero).ToArray();
            ResetMissionView();
        }

        void ResetMissionView()
        {
            instructorMessage = null;
            ApplyMissionLayout();
        }

        void ApplyMissionLayout()
        {
            if (missionObjects == null) return;
            for (int i = 0; i < missionObjects.Length; i++)
                if (missionObjects[i] != null)
                    missionObjects[i].position = originalPointPositions[i] +
                        scenario.missionPoints[i].alternateOffset * session.LayoutVariant;
            Physics.SyncTransforms();
        }

        void ShowMission()
        {
            NewPage();
            var phase = session.Phase;
            if (phase == SessionPhase.Briefing) { session.Prepare(); phase = session.Phase; }
            bool ready = phase == SessionPhase.Preparation;
            bool running = phase == SessionPhase.Running;

            Plate(32, 28, 1000, 108, Ink);
            Label(scenario.title, 53, 35, 951, 45, 31, Color.white, true);
            missionGoal = Label("", 53, 83, 945, 42, 22, Accent, true);
            Plate(1048, 28, 360, 108, Ink);
            missionReading = Label("", 1068, 39, 323, 63, 20, Color.white);
            missionSignal = Label("", 1068, 99, 323, 28, 18, WarningColor, true);

            if (viewingCamera && (running || !ready))
            {
                Plate(VideoX - 8, VideoY - 8, VideoW + 16, VideoH + 16, Ink);
                var video = Rect(page, "Бортовой кадр задания", VideoX, VideoY, VideoW, VideoH).gameObject.AddComponent<RawImage>();
                video.texture = feed;
                video.raycastTarget = false;
                pointButtons = new Button[scenario.missionPoints.Length];
                for (int i = 0; i < pointButtons.Length; i++)
                {
                    int index = i;
                    pointButtons[i] = Action("Точка " + (i + 1), VideoX, VideoY, 48, () => RecordScenePoint(index),
                        !session.ControlMode && session.CurrentObjective == scenario.missionPoints[i].trigger);
                    pointButtons[i].GetComponentInChildren<Text>().text = (i + 1).ToString();
                }
                Action("Курс ↶", VideoX, 542, 144, running ? () => Pulse(0, 0, 0, -1) : null);
                Action("Курс ↷", VideoX + VideoW - 144, 542, 144, running ? () => Pulse(0, 0, 0, 1) : null);
            }

            if (ready)
            {
                Plate(45, 579, 690, 110, Ink);
                Label("Осмотрите аппарат перед запуском. Для осмотра точек поверните бортовую камеру и выберите метку в кадре.",
                    65, 590, 643, 84, 21, Color.white);
                if (scenario.alternateLayout)
                    Action(session.LayoutVariant == 0 ? "Раскладка А" : "Раскладка Б", 758, 619, 221, () =>
                    {
                        session.SetLayoutVariant(1 - session.LayoutVariant);
                        ApplyMissionLayout();
                        ShowStation();
                    });
            }

            if (ready && session.CurrentObjective == ObjectiveTrigger.AssessEnvironment)
                Action("Проверить условия", 1080, 170, 328, () => ShowMissionQuestion(ObjectiveTrigger.AssessEnvironment,
                    scenario.environmentQuestion, scenario.environmentCorrect, scenario.environmentIncorrect), true);
            if (ready && session.CurrentObjective == ObjectiveTrigger.BriefingAnswer)
                Action("Проверить задание", 1080, 170, 328, () => ShowMissionQuestion(ObjectiveTrigger.BriefingAnswer,
                    scenario.briefingQuestion, scenario.correctAnswer, scenario.incorrectAnswer), true);
            if (running && session.CurrentObjective == ObjectiveTrigger.CheckTelemetry)
                Action("Интерпретировать телеметрию", 1080, 170, 328, () => ShowMissionQuestion(ObjectiveTrigger.CheckTelemetry,
                    "Какой показатель сообщает долю оставшегося заряда?", "Заряд, %", "Напряжение, В"), true);
            if (running && session.CurrentObjective == ObjectiveTrigger.SubmitChecklist)
                Action("Контрольный список", 1080, 170, 328, ShowObjectiveChecklist, true);

            if (running && session.CurrentObjective == ObjectiveTrigger.AcknowledgeWarning)
                Action("Подтвердить сигнал", 1091, 169, 317, session.Warnings > 0 ? () =>
                {
                    session.Acknowledge();
                    MissionFeedback(InstructorText("mission_signal", "Предупреждение зарегистрировано. Снизьте модельную нагрузку.", "Предупреждение зарегистрировано."));
                } : null, session.Warnings > 0);

            if (running && session.CurrentObjective == ObjectiveTrigger.ReduceLoad)
                Action("Снизить нагрузку", 1091, 169, 317, () =>
                {
                    session.ReduceMissionLoad();
                    MissionFeedback(InstructorText("mission_load", "Профиль изменён. Сравните мощность и обновившийся прогноз.", "Профиль изменён."));
                }, true);

            if (running && session.CurrentObjective == ObjectiveTrigger.ExplainForecast)
            {
                Plate(1080, 155, 328, 298, Ink);
                Label("Когда применим текущий прогноз остатка времени?", 1095, 164, 295, 92, 22, Color.white);
                status = Label("", 1095, 256, 295, 64, 18, Accent);
                Action("При постоянной мощности", 1095, 326, 295, () => ExplainMissionForecast(true));
                Action("При любой нагрузке", 1095, 385, 295, () => ExplainMissionForecast(false));
            }

            Plate(32, 748, 1376, 115, Ink);
            missionMessage = Label("", 54, 752, 1328, 42, 20, Muted);
            if (ready)
            {
                Action(session.Inspected ? "Аппарат осмотрен" : "Осмотреть БПЛА", 54, 801, 244, Inspect);
                Action("Начать задание", 310, 801, 216, session.Inspected && session.ReadyToStart ? () =>
                {
                    SetInspectionView(false);
                    session.StartOrResume();
                    ToggleFeed();
                } : null, true);
                Action(session.Path == TrainingPath.Practice ? "В меню" : "К программе", 1152, 801, 235, ReturnToMenu);
            }
            else
            {
                Action(running ? "Пауза" : "Продолжить", 54, 801, 194,
                    () => { pulseUntil = 0; if (running) session.Pause(); else session.StartOrResume(); ShowStation(); });
                Action(viewingCamera ? "Скрыть камеру" : "Бортовая камера", 267, 801, 245, ToggleFeed);
                Action("Завершить", 1121, 801, 265, Complete, true);
            }
            Action("Подсказка", 532, 801, 211, ShowMissionHint);
            if (activeEnvironment != null || scenario.requiredBriefing)
            {
                Action("Телеметрия", 758, 801, 234, ShowTelemetryOverlay);
                if (activeEnvironment != null)
                {
                    Plate(32, 140, 379, 37, Ink);
                    Label($"{activeEnvironment.title}  ·  Видимость {activeEnvironment.visualRange:F0} м", 53, 140, 350, 37, 18, Color.white);
                }
            }
            RefreshMissionHud();
        }

        string InstructorText(string action, string training, string control)
        {
            var message = scenario.instructor?.FirstOrDefault(line => line.action == action);
            string configured = session.ControlMode ? message?.control : message?.training;
            return string.IsNullOrWhiteSpace(configured) ? session.ControlMode ? control : training : configured;
        }

        void ShowMissionQuestion(ObjectiveTrigger trigger, string question, string correct, string incorrect)
        {
            Overlay("Проверка", question);
            if (trigger == ObjectiveTrigger.CheckTelemetry && session.HasFlight)
                Label(FlightReadout(session.Reading), 465, 326, 510, 164, 17, Color.white);
            bool correctFirst = trigger == ObjectiveTrigger.BriefingAnswer;
            Action(correctFirst ? correct : incorrect, 465, 507, 510, () => Answer(correctFirst));
            Action(correctFirst ? incorrect : correct, 465, 565, 510, () => Answer(!correctFirst));
            Action("К панели станции", 465, 623, 510, CloseOverlay);

            void Answer(bool evidence)
            {
                session.SubmitObjective(trigger, evidence);
                if (session.Progress.Met(trigger)) MissionFeedback("Ответ зарегистрирован.");
                else
                {
                    worldAudio?.Reject();
                    instructorMessage = InstructorText("mission_answer_wrong", "Сверьте условия и повторите.", "Ответ не засчитан.");
                    ShowStation();
                }
            }
        }

        void ExplainMissionForecast(bool correct)
        {
            session.SubmitObjective(ObjectiveTrigger.ExplainForecast, correct);
            if (session.Progress.Met(ObjectiveTrigger.ExplainForecast))
                MissionFeedback("Ограничение учтено. Можно завершить занятие на площадке.");
            else
            {
                worldAudio?.Reject();
                instructorMessage = InstructorText("mission_answer_wrong", "Прогноз пересчитывается при смене нагрузки. Сравните показания и повторите.", "Ответ не засчитан.");
                RefreshMissionHud();
            }
        }

        void ShowMissionHint()
        {
            session.RequestHint();
            instructorMessage = session.ControlMode
                ? "Сверьте текущую цель с показаниями. Подсказка учтена."
                : scenario.hint;
            RefreshMissionHud();
        }

        void MissionFeedback(string message)
        {
            instructorMessage = message;
            worldAudio?.Confirm();
            ShowStation();
        }

        void RecordScenePoint(int index)
        {
            var point = scenario.missionPoints[index];
            if (session.InspectMissionPoint(point.trigger, MissionPointInFrame(index, out _)))
                MissionFeedback(point.observation);
            else
            {
                instructorMessage = "Шаг не засчитан. Выберите текущий объект после наведения камеры.";
                worldAudio?.Reject();
                RefreshMissionHud();
            }
        }

        bool MissionPointInFrame(int index, out Vector3 viewport)
        {
            viewport = default;
            if (!viewingCamera || missionObjects[index] == null) return false;
            var target = missionObjects[index];
            var renderer = missionRenderers[index];
            if (renderer == null) return false;
            Vector3 anchor = renderer.bounds.center;
            viewport = onboard.WorldToViewportPoint(anchor);
            return viewport.z > onboard.nearClipPlane && viewport.z <= (activeEnvironment?.visualRange ?? onboard.farClipPlane) && viewport.x is > .07f and < .93f &&
                viewport.y is > .1f and < .9f &&
                (!Physics.Linecast(onboard.transform.position, anchor, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    hit.transform == target || hit.transform.IsChildOf(target));
        }

        void RefreshMissionHud()
        {
            if (missionGoal == null || !scenario.IsMission) return;
            var reading = session.Reading;
            int count = scenario.objectives.Count(o => session.Progress.Met(o.trigger));
            var current = session.CurrentObjective;
            string goal = scenario.objectives.FirstOrDefault(o => o.trigger == current).label ?? "Все цели выполнены";
            missionGoal.text = $"{count}/{scenario.objectives.Length}   ·   {goal}";
            missionReading.text = $"МОДЕЛЬ  ·  {reading.seconds:F0} с\nЗаряд {reading.chargePercent:F1} %   ·   {reading.volts:F2} В";
            bool warning = session.LowCharge;
            missionSignal.text = warning ? (session.Acknowledged ? "НИЗКИЙ ЗАРЯД · УЧТЁН" : "НИЗКИЙ ЗАРЯД") : "";
            missionMessage.text = instructorMessage ?? (OperatorPreferences.ShowTrainingTips && !session.ControlMode
                ? "Инструктор · " + (session.Phase == SessionPhase.Preparation ? "Осмотрите аппарат на стартовой площадке." :
                    "Поверните курс Q/E или экранными кнопками. Выбирайте текущую точку в бортовом кадре.") : "");
            if (status != null)
            {
                double? seconds = estimate.EstimateSeconds(reading);
                status.text = seconds.HasValue ? $"Мощность {reading.watts:F0} Вт · прогноз {seconds.Value:F0} с" : "Ожидание телеметрии";
            }
            if (session.Phase == SessionPhase.Running && current == ObjectiveTrigger.AcknowledgeWarning &&
                session.Warnings > 0 && warningForMission != session.Id)
            {
                warningForMission = session.Id;
                ShowStation();
                return;
            }
            if (pointButtons == null) return;
            for (int i = 0; i < pointButtons.Length; i++)
            {
                var button = pointButtons[i];
                var point = scenario.missionPoints[i];
                bool visible = MissionPointInFrame(i, out var p) && !session.Progress.Met(point.trigger);
                button.gameObject.SetActive(visible);
                if (!visible) continue;
                button.interactable = session.Phase == SessionPhase.Running;
                ((RectTransform)button.transform).anchoredPosition = new Vector2(
                    VideoX + p.x * VideoW - 24, -VideoY - (1 - p.y) * VideoH + 25);
            }
        }

        string MissionAdvice(ScenarioResult result)
        {
            if (result.criticalSafety == 0)
            {
                if (session.Events.Any(e => e.action == "objective_attempt_ExplainForecast"))
                    return "Прогноз применим при неизменной мощности. Сравните показания после смены профиля.";
                if (session.Events.Any(e => e.action.StartsWith("objective_attempt_Inspection", StringComparison.Ordinal)))
                    return "Засчитывается текущая точка в видимой части кадра. Проверьте курс и порядок осмотра.";
            }
            return ReportAdvice(result);
        }

        string warningForMission;

        void OnApplicationQuit()
        {
            quitting = true;
            desktop?.Capture(false);
            worldAudio?.StopAudio();
        }
    }
}

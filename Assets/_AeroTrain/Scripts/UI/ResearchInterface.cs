using System;
using System.IO;
using UnityEngine;

namespace AeroTrain
{
    public sealed partial class TrainingInterface
    {
        double initialResearchCharge = 60, ambientResearch = 20;
        int durationResearch = 60;
        EnergyParameters researchParameters = EnergyParameters.Default;
        LoadProfile researchProfile = LoadProfile.Variable;
        BatteryKind baseline = BatteryKind.Demo;
        EnergyComparison comparison;
        string researchStatus;

        void ShowResearch()
        {
            NewPage();
            Plate(0, 0, 1440, 900, Ink);
            Label("Сравнение энергетических моделей", 76, 55, 1290, 81, 58, Color.white, true);
            Label("Синтетический эксперимент  /  одинаковый входной профиль", 76, 141, 1290, 45, 25, Accent);
            Plate(72, 200, 478, 575, Surface);
            Action("Поменять модели местами", 94, 221, 434, () =>
            {
                baseline = baseline == BatteryKind.Demo ? BatteryKind.Energy : BatteryKind.Demo;
                ChangeResearch();
            });
            ResearchSetting("Заряд", $"{initialResearchCharge:F0} %", 305,
                d => initialResearchCharge = Math.Clamp(initialResearchCharge + d * 10, 0, 100));
            ResearchSetting("Температура", $"{ambientResearch:F0} °C", 370,
                d => ambientResearch = Math.Clamp(ambientResearch + d * 5, -20, 50));
            ResearchSetting("Ёмкость", $"{researchParameters.capacityWh:F1} Вт·ч", 435,
                d => researchParameters.capacityWh = Math.Clamp(researchParameters.capacityWh + d * .4, .4, 12));
            ResearchSetting("Время", $"{durationResearch} с", 500,
                d => durationResearch = Math.Clamp(durationResearch + d * 15, 15, 300));
            Action("Нагрузка  ·  " + ProfileLabel(researchProfile), 94, 565, 434, () =>
            {
                researchProfile = (LoadProfile)(((int)researchProfile + 1) % 5);
                ChangeResearch();
            });
            Action("Запустить сравнение", 94, 654, 434, RunComparison, true);

            var candidate = baseline == BatteryKind.Demo ? BatteryKind.Energy : BatteryKind.Demo;
            Label("Базовая  " + ModelLabel(baseline), 587, 211, 735, 43, 24, Accent, true);
            Label("Сравниваемая  " + ModelLabel(candidate), 587, 250, 735, 43, 24, new Color(1, .69f, .32f), true);
            if (comparison == null)
            {
                Label("Задайте исходные условия и запустите прогон.\nДемонстрационная модель сохраняет своё фиксированное правило разряда.",
                    587, 337, 750, 151, 28, Muted);
            }
            else
            {
                CreatePlot("Заряд, %   ·   0—100", 593, 315, 748, 120, false)
                    .SetSeries(comparison.baseline, comparison.candidate, false, 100, comparison.durationSeconds);
                CreatePlot("Фактическая модельная мощность, Вт   ·   0—150", 593, 488, 748, 120, true)
                    .SetSeries(comparison.baseline, comparison.candidate, true, 150, comparison.durationSeconds);
                var a = comparison.baseline[^1];
                var b = comparison.candidate[^1];
                Label($"Через {comparison.durationSeconds} с: заряд {a.chargePercent:F1} / {b.chargePercent:F1} %, расход {a.energyWh:F3} / {b.energyWh:F3} Вт·ч.",
                    593, 655, 748, 67, 22, Color.white);
                Action("Экспорт JSON и CSV", 593, 732, 370, ExportComparison);
                Label(researchStatus ?? "", 986, 722, 360, 72, 18, Muted);
            }
            Action("Сопоставить попытки", 593, 732, 384, () => { dashboardTab = 3; OpenDashboard(); });
            Action("В меню", 94, 800, 434, () => ShowMenu(false));
            Action("Повторные занятия и журналы", 593, 800, 384, OpenResearchHistory);
            Action("Конфигурации сценариев", 986, 800, 355, ShowResearchConfigurations);
        }

        void ResearchSetting(string label, string value, int y, Action<int> change)
        {
            Action("−", 94, y, 61, () => { change(-1); ChangeResearch(); });
            Label(label + "   " + value, 172, y, 285, 50, 22, Color.white);
            Action("+", 467, y, 61, () => { change(1); ChangeResearch(); });
        }

        void ChangeResearch()
        {
            comparison = null;
            researchStatus = null;
            ShowResearch();
        }

        void RunComparison()
        {
            var candidate = baseline == BatteryKind.Demo ? BatteryKind.Energy : BatteryKind.Demo;
            comparison = EnergyComparison.Run(baseline, candidate, researchParameters, initialResearchCharge,
                ambientResearch, researchProfile, durationResearch);
            comparison.input_mode = InputModeManager.Active == OperatorMode.Vr ? "vr" : "desktop";
            comparison.applicationVersion = Application.version;
            researchStatus = null;
            ShowResearch();
        }

        void ExportComparison()
        {
            try
            {
                SessionExport.SaveComparison(comparison, Path.Combine(Application.persistentDataPath, "Research"));
                researchStatus = "Ряды сохранены · Research";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning(error.Message);
                researchStatus = "Ошибка сохранения";
            }
            ShowResearch();
        }

        static string ModelLabel(BatteryKind model) => model == BatteryKind.Demo ? DemoBattery.Version : EnergyBattery.ModelVersion;
    }
}

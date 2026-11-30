# Архитектура AeroTrain VR

`InputModeManager` выбирает активный режим и управляет жизненным циклом загрузчика OpenXR. Автоинициализация XR при старте выключена, поэтому режим ПК запускается независимо от среды OpenXR. Успешная смена режима в меню перестраивает сцену. `OperatorPreferences` хранит настройки в PlayerPrefs.

В Desktop `DesktopInputProvider` владеет картами OperatorMovement, OperatorInteraction, Camera, Simulation и Debug. UI использует модуль Input System с собственной картой UI. `DesktopOperatorController` применяет движение и обзор через CharacterController только при захваченном курсоре. VR использует XR Origin, два XR Ray Interactor, Tracked Device Graphic Raycaster и единственный XR UI Input Module. Владельцы ресурсов отключают и освобождают действия при уничтожении сцены.

`TrainingInterface` связывает режим ввода и представление с `TrainingSession`. Контроллер сессии сохраняет общий жизненный цикл, предупреждения и оценку. `DemoBattery` рассчитывает синтетические показания без Unity. `IFlightModel` задаёт контракт будущей модели движения. `OperatorStation` отображает бортовой RenderTexture и состояние на экранах prefab.

`SessionExport` атомарно сохраняет обе формы результата. Схема 2 сохраняет поля JSON и первые шесть колонок CSV Phase 01. Поля `input_mode`, `session_type` и `schema_version` добавлены в CSV. JSON также содержит источник данных, семейство ОС, GPU и `statistics_eligible`. Диагностическая подмена заряда маркируется `qa`, исключается из научной выборки и пишется в отдельный каталог. Тип `research` предусмотрен схемой для будущего процесса проведения экспериментов. Эффективность обучения в Desktop и VR оценивается раздельно.

Сцены и prefab версионируются. **AeroTrain → Собрать сцены AeroTrain** воспроизводит базовое размещение. Пользовательские правки сцены переносите в генератор перед пересборкой.

## Phase 03

`TrainingSession` интегрирует `IBatteryModel` и опциональный `IFlightModel` с шагом 20 мс. `TrainingAircraftView` интерполирует импортированную модель. `FlightPractice.asset` выбирает энергетический баланс, вводный сценарий сохраняет демонстрационную модель. `EnergyComparison` подаёт обеим моделям один входной профиль. `TelemetryPlot` обновляет сетку вершин при появлении новых снимков.

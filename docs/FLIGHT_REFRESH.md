# AeroTrain VR · Полёт над долиной

Сборка Windows x64 лежит в `Builds/Valley/AeroTrainVR.exe`. Ключ `--desktop` запускает симулятор без гарнитуры. Варианты `--choose` и `--vr` сохранены. Для возврата к предыдущим версиям оставлены каталоги `Builds/FlightRefresh` и `Builds/Phase14.2`. Бинарные файлы, видео и телеметрия доступны локально.

## Попробовать полёт

1. Выберите «Быстрый полёт». Нажмите **T** и дождитесь зависания. Набор высоты можно отменить клавишами **R**, **F** или **Пробел**.
2. Наберите высоту над кронами на **R**. Двигайтесь на **WASD** и удерживайте **ПКМ** для поворота и наклона камеры. При повороте в FPV меняется курс самого дрона. **V** возвращает подвес к горизонту.
3. Используйте **Ctrl** для точного движения, **Shift** для быстрого и **Пробел** для торможения в режиме стабилизации. При посадке снижайтесь клавишей **F**. На воде посадка невозможна.
4. Переключите камеру клавишей **C**. Во внешнем режиме ПКМ вращает камеру вокруг аппарата, колесо меняет дистанцию. Включите карту по **Tab** и скройте приборы по **H**. При повреждении или низком заряде приборы вернутся автоматически.

[Полное управление](CONTROLS.md) · [Параметры запуска](screenshots/landscape/Setup.png) · [Пульт](screenshots/landscape/Console.png) · [Карта в PlayMode](screenshots/landscape/Map.jpg)

[Старт в промежуточной сборке 6509d3f](screenshots/flight-refresh/FPV.png) · [Старт в Valley](screenshots/landscape/FPV.png). Положение дрона в двух прогонах немного отличается. Для сравнения с одинаковых точек используйте таблицу ниже.

![Полёт у воды в Windows Player](screenshots/landscape/FreeFlight.png)

На [главном экране](screenshots/landscape/Home.png) используется иллюстрация OpenAI Image Generation. Превью в выборе региона и все изображения полёта получены в Unity. Новые сторонние 3D-модели не импортировались. [Источники ассетов](../THIRD_PARTY_ASSETS.md)

## Одни и те же ракурсы

Откройте [сравнение с подвижной границей](COMPARE_VALLEY.html) локально в браузере. Слева показана Phase 14.2, справа Valley. Положение, направление, погода и поле зрения 72° совпадают. Все исходные кадры сняты в 1600 × 900. Эти виды сняты фиксированной камерой без HUD. Положение растительности и освещение менялись.

| Ракурс | 14.2 | Valley |
|---|---|---|
| Река | [![River](screenshots/phase-14.2/phase-14.2/River.jpg)](screenshots/phase-14.2/phase-14.2/River.jpg) | [![River](screenshots/landscape/River.jpg)](screenshots/landscape/River.jpg) |
| Лес | [![Woodland](screenshots/phase-14.2/phase-14.2/Woodland.jpg)](screenshots/phase-14.2/phase-14.2/Woodland.jpg) | [![Woodland](screenshots/landscape/Woodland.jpg)](screenshots/landscape/Woodland.jpg) |
| Регион | [![Region](screenshots/phase-14.2/phase-14.2/Region.jpg)](screenshots/phase-14.2/phase-14.2/Region.jpg) | [![Region](screenshots/landscape/Region.jpg)](screenshots/landscape/Region.jpg) |
| Мост | [![Bridge](screenshots/phase-14.2/phase-14.2/Bridge.jpg)](screenshots/phase-14.2/phase-14.2/Bridge.jpg) | [![Bridge](screenshots/landscape/Bridge.jpg)](screenshots/landscape/Bridge.jpg) |
| Улица | [![UrbanStreet](screenshots/phase-14.2/phase-14.2/UrbanStreet.jpg)](screenshots/phase-14.2/phase-14.2/UrbanStreet.jpg) | [![UrbanStreet](screenshots/landscape/UrbanStreet.jpg)](screenshots/landscape/UrbanStreet.jpg) |
| Ангар | [![HangarInterior](screenshots/phase-14.2/phase-14.2/HangarInterior.jpg)](screenshots/phase-14.2/phase-14.2/HangarInterior.jpg) | [![HangarInterior](screenshots/landscape/HangarInterior.jpg)](screenshots/landscape/HangarInterior.jpg) |
| Полигон ночью | [![Night](screenshots/phase-14.2/phase-14.2/Night.jpg)](screenshots/phase-14.2/phase-14.2/Night.jpg) | [![Night](screenshots/landscape/Night.jpg)](screenshots/landscape/Night.jpg) |
| Верстак | [![WorkshopDetail](screenshots/phase-14.2/phase-14.2/WorkshopDetail.jpg)](screenshots/phase-14.2/phase-14.2/WorkshopDetail.jpg) | [![WorkshopDetail](screenshots/landscape/WorkshopDetail.jpg)](screenshots/landscape/WorkshopDetail.jpg) |

Всего сопоставлено 24 пар. Остальные виды открываются по ссылкам ниже.

[Apron](screenshots/landscape/Apron.jpg) · [GroundDetail](screenshots/landscape/GroundDetail.jpg) · [Gates](screenshots/landscape/Gates.jpg) · [Tunnel](screenshots/landscape/Tunnel.jpg) · [ContainerYard](screenshots/landscape/ContainerYard.jpg) · [SecondHangar](screenshots/landscape/SecondHangar.jpg) · [Farm](screenshots/landscape/Farm.jpg) · [MetalDetail](screenshots/landscape/MetalDetail.jpg) · [AsphaltDetail](screenshots/landscape/AsphaltDetail.jpg) · [FacadeDetail](screenshots/landscape/FacadeDetail.jpg) · [ForestFloor](screenshots/landscape/ForestFloor.jpg) · [Night-Industry](screenshots/landscape/Night-Industry.jpg) · [Rain](screenshots/landscape/Rain.jpg) · [Rain-Industry](screenshots/landscape/Rain-Industry.jpg) · [Sunset](screenshots/landscape/Sunset.jpg) · [Sunset-Industry](screenshots/landscape/Sunset-Industry.jpg)

Дополнительные ракурсы новой версии

[Bank](screenshots/landscape/Bank.jpg) · [Valley](screenshots/landscape/Valley.jpg) · [TreeLine](screenshots/landscape/TreeLine.jpg) · [Glade](screenshots/landscape/Glade.jpg) · [Canopy](screenshots/landscape/Canopy.jpg) · [TownPorch](screenshots/landscape/TownPorch.jpg) · [TownLane](screenshots/landscape/TownLane.jpg) · [EastGarden](screenshots/landscape/EastGarden.jpg)


## Что изменилось в сцене

- Вдоль реки построена низкая пойма. Для каменистого берега смешиваются текстуры гравия и камней, область у воды темнее. Под деревьями меняются покрытие почвы и яркость рассеянного света. Для этого один раз при создании мира записывается текстура расположения крон размером 1024 × 1024.
- Вода отражает видимые участки берега по глубине кадра. За пределами экрана остаётся отражение окружения. На границах видимости возможны переходы. У деревьев и объектов вблизи появились контактные тени. На ПК в Realistic и Cinematic карта теней 4096 × 4096 разделена на три каскада. Для VR и облегчённых режимов эти дополнительные эффекты отключены.
- Открытый мир использует ранее запечённые данные освещения и динамический свет. Статические пробы не пересчитывались после изменения рельефа и растительности. Вклад новых деревьев в непрямой свет приближённый. Визуальное соответствие реальности требует оценки владельца проекта. Иллюстрация на главном экране и превью региона из промежуточной версии отличаются от итогового рендера.
- Исправлены направление ограждений на мосту, положение центральной улицы и тротуаров. Новые участки леса используют имеющиеся модели дубов, хвойных деревьев, кустов и трав. На дальнем плане заметно повторение моделей. Машины и дома нуждаются в более разнообразных материалах.

## Проверки

Сборка \`a441e59235d1515175f6da08a55118ad23748eb4\` проверена в Desktop. Unity EditMode 28/28, PlayMode 31/31, Python 6/6. Проверки использовали виртуальные клавиатуру, мышь и геймпад Unity Input System. Физические контроллеры и стереорендер OpenXR не проверены.

- В тесте FPV с берега дрон поднялся на 4,70 м. Сохранение JPEG и переключение на пульт прошли проверку. Время готовности игрового мира от запуска сцены составило 2099 мс на берегу и 2204 мс на перроне. Это два отдельных запуска, без усреднения.
- В \`Builds/Valley/RiverFlight.mp4\` записан пролёт над водой длительностью 9,73 с. Кадры распределены равномерно по длительности записи. Захват PNG влияет на производительность и интервалы между кадрами.
- В \`Builds/Valley/OpenRegion-Collision.mp4\` записан контакт с препятствием и посадка. В симуляции зарегистрировано 1 столкновение. Коэффициент тяги изменился с 1 до 0,756. Итоговое состояние посадки \`True\`, скорость при касании 1,45 м/с. Запись длится 25,87 с, для воспроизведения использованы временные отметки Player. Обе записи без звука.
- Сохранён [внешний вид в PlayMode](screenshots/landscape/ThirdPerson.jpg). Все числа относятся к синтетической модели полёта проекта. Они не описывают характеристики реального дрона.

### Частота кадров

Windows x64, 1600 × 900, Realistic, ясно. В восьми неподвижных положениях после 1,7 с прогрева собирались кадры по 8,5 с. Всего 6740 кадров. Показатель 1% low вычислен по средней длительности самого медленного процента кадров каждой серии. Столбец «Пик» показывает самый долгий кадр в миллисекундах.

| Участок | Средний FPS | 1% low | CPU, мс | GPU, мс | Пик, мс |
|---|---:|---:|---:|---:|---:|
| Полигон | 100,00 | 99,83 | 10,00 | 7,79 | 10,02 |
| Лес | 100,00 | 99,83 | 10,00 | 9,90 | 10,02 |
| Промышленный двор | 100,00 | 99,83 | 10,00 | 3,37 | 10,02 |
| Ангар 1 | 100,00 | 99,89 | 10,00 | 5,67 | 10,01 |
| Ангар 2 | 99,88 | 89,91 | 10,01 | 4,53 | 20,00 |
| Квартал | 100,00 | 99,81 | 10,00 | 5,21 | 10,02 |
| Река | 92,60 | 49,93 | 10,80 | 10,43 | 20,04 |
| Ферма | 100,00 | 99,82 | 10,00 | 2,67 | 10,02 |

У реки выявлен наибольший разброс времени кадра, 1% low составил 49,93 FPS. Именно здесь среднее время работы GPU достигло 10,43 мс. Для определения вклада отражений и теней нужен дополнительный замер с их поочерёдным отключением. В кадре TownPorch часть дома перекрыта автомобилем.

Расчёт рельефа теперь переиспользует соседние высоты при вычислении нормалей. Ранее каждая вершина требовала четырёх дополнительных вычислений. На загрузку также влияют создание моделей, коллайдеров, подготовка шейдеров и отражений. Для разделения этих затрат нужен профилировщик. Текущие замеры не охватывают длительный перелёт, переключение сектора под нагрузкой и VR. Длительная запись Phase 14.2 относится только к прошлой сборке.

[Манифест текущей сборки](LANDSCAPE_BUILD.json) · [Архив 14.2 с длительными измерениями и видео](PHASE14_2_RESULTS.md) · [Draft PR №1](https://github.com/1anchay/AeroTrain-VR/pull/1)

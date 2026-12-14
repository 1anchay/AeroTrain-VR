# Сторонние ресурсы Phase 01

Пути в таблице заданы относительно `Assets/_AeroTrain/Art`. Размеры приведены для геометрии и включённых текстур без `.meta`.

| Ресурс и источник | Автор | Лицензия | Формат и размер | Путь |
|---|---|---|---|---|
| [Quadcopter with flight electronics](https://www.innerscene.com/tools/library/3d-parts/quadcopter-with-flight-electronics-a25968c1) | Innerscene | CC0 1.0 | GLB 274 444 Б на источнике, OBJ + MTL + JSON 725 920 Б в проекте | `Innerscene/` |
| [SUV](https://github.com/osrf/gazebo_models/tree/master/suv) | Nate Koenig | CC BY 3.0 | OBJ + MTL + PNG, 1 779 889 Б | `Gazebo/suv/` |
| [Oak tree](https://github.com/osrf/gazebo_models/tree/master/oak_tree) | Louise Poubel | CC BY 3.0 | DAE + PNG, 317 881 Б | `Gazebo/oak_tree/` |
| [House 1](https://github.com/osrf/gazebo_models/tree/master/house_1) | Cole Biesemeyer, Nate Koenig | CC BY 3.0 | DAE + PNG, 848 774 Б | `Gazebo/house_1/` |
| [Construction Barrel](https://github.com/osrf/gazebo_models/tree/master/construction_barrel) | Cole Biesemeyer, Nate Koenig | CC BY 3.0 | DAE + PNG, 1 010 362 Б | `Gazebo/construction_barrel/` |
| [Asphalt Track](https://polyhaven.com/a/asphalt_track) | Dimitrios Savva | CC0 1.0 | JPG + PNG, 1K, 3 168 508 Б | `PolyHaven/asphalt_track_*` |
| [Aerial Grass Rock](https://polyhaven.com/a/aerial_grass_rock) | Rob Tuytel | CC0 1.0 | JPG + PNG, 1K, 3 582 198 Б | `PolyHaven/aerial_grass_rock_*` |
| [Kloofendal 48d Partly Cloudy (Pure Sky)](https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky) | Greg Zaal, Jarod Guest | CC0 1.0 | HDR 2K, 5 451 493 Б | `PolyHaven/kloofendal_48d_partly_cloudy_puresky_2k.hdr` |

[CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) допускает изменение и распространение исходных файлов. Poly Haven публикует материалы на условиях [CC0](https://polyhaven.com/license).

[Лицензия набора Gazebo](https://github.com/osrf/gazebo_models/blob/master/LICENSE) и [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/) допускают распространение с указанием автора, источника, лицензии и изменений. Уведомление сохранено в `Gazebo/LICENSE.txt`. Изменения включают адаптацию путей к текстурам, настройку ориентации и масштаба в Unity и назначение материалов URP.

GLB Innerscene доступен по кнопке **Download GLB** на странице автора. В проекте используется преобразование в OBJ с сохранением масштаба и палитры материалов. Карты ARM Poly Haven перепакованы для URP. В результирующем PNG красный канал содержит metallic, зелёный — ambient occlusion, альфа — инверсию roughness.

## Операторская станция Phase 02

| Модель | Автор | Лицензия | Формат и размер в проекте | Путь относительно Art |
|---|---|---|---|---|
| [Metal Office Desk](https://polyhaven.com/a/metal_office_desk) | Ulan Cabanilla | CC0 1.0 | OBJ, MTL, JPG/PNG 1K, 3 259 754 Б | `Workstation/metal_office_desk` |
| [Classic Laptop](https://polyhaven.com/a/classic_laptop) | Arrangemonk | CC0 1.0 | OBJ, MTL, JPG/PNG 1K, 4 447 815 Б | `Workstation/classic_laptop` |
| [Mid Century Lounge Chair](https://polyhaven.com/a/mid_century_lounge_chair) | Kuutti Siitonen | CC0 1.0 | OBJ, MTL, JPG/PNG 1K, 3 697 837 Б | `Workstation/mid_century_lounge_chair` |

Сетку glTF авторов конвертировали в OBJ с сохранением UV и масштаба. Карты ARM перепакованы под URP. Три экземпляра ноутбука используют общую геометрию и текстуры. CC0 допускает распространение файлов в публичном репозитории. [Условия Poly Haven](https://polyhaven.com/license)

## Анимация Phase 03

Корпус и четыре группы винтов в `Innerscene/Resources/FlightMeshes` выделены из OBJ модели Innerscene, указанной выше. Переиспользована геометрия CC0. Центры вращения получены из ступиц.

## Phase 04

Задания используют существующие лицензированные модели полигона. Гражданский осмотр использует служебный автомобиль и дорожные ограждения из инвентаря выше. Новых сторонних ассетов в этой фазе нет.

## Полигон Phase 05

| Модель или материал | Автор и лицензия | Геометрия, материалы, карты | Размер в проекте |
|---|---|---|---:|
| [Aircraft Hangar](https://grab3d.com/models/buildings/hangar/) | Grab3D, CC0 1.0 | 19 608 треугольников, 10 материалов, цвет, normal и packed mask до 1K | 2 720 402 Б |
| [Guard Rail](https://grab3d.com/models/city/guard-rail/) | Grab3D, CC0 1.0 | 3 672 треугольника, один материал, PBR до 1K | 1 766 949 Б |
| [Stop Sign](https://grab3d.com/models/city/stop-sign/) | Grab3D, CC0 1.0 | 20 531 треугольник, 3 материала, PBR до 1K | 3 266 328 Б |
| [Street Light](https://grab3d.com/models/city/street-light/) | Grab3D, CC0 1.0 | 5 280 треугольников, 2 материала, PBR до 1K | 1 016 110 Б |
| [Shrub 01](https://polyhaven.com/a/shrub_01) | Rico Cilliers, CC0 1.0 | Blender LOD 11 998 и 2 800 треугольников, один материал, alpha-cutout, normal и packed mask 1K | 4 668 214 Б |
| [Concrete Floor 02](https://polyhaven.com/a/concrete_floor_02) | Rob Tuytel, CC0 1.0 | Поверхность из карт цвета, normal и packed mask 1K | 2 040 346 Б |

Исходное происхождение каждой модели Grab3D зафиксировано в LICENSE.txt рядом с OBJ. Геометрия Grab3D создана процедурно авторами библиотеки. В проекте сохранены UV и назначения материалов. Для полигона настроены материалы Universal Render Pipeline/Lit. Цветовые карты масштабированы до 1K, металлическость, AO и гладкость упакованы в красный, зелёный и альфа-каналы. Дорожный знак и световые опоры служат ориентирами. Фонари дневной сцены имеют готовую геометрию и выключенные источники света.

| Звук | Автор и лицензия | Использование | Размер |
|---|---|---|---:|
| [AMB Outside 1](https://opengameart.org/content/amb-outside-1) | Kresiek The Furry, CC0 1.0 | Наружный звуковой фон | 289 001 Б |
| [Ambient Bird Sounds](https://opengameart.org/content/ambient-bird-sounds) | isaiah658, CC0 1.0 | Птицы | 544 669 Б |
| [(defect) motor loop](https://opengameart.org/content/defect-motor-loop) | qubodup, CC0 1.0 | Источник пространственного звука аппарата и техники у ангара | 531 140 Б |
| [Interface Sounds](https://opengameart.org/content/interface-sounds) | Kenney, CC0 1.0 | Confirmation 002 и Error 004 | 20 562 Б |

Модели и карты расположены в Art/World, звуки в Settings/Resources/WorldAudio. CC0 допускает публикацию импортированных файлов и производных в открытом репозитории. [Сведения Grab3D](https://grab3d.com/about/) · [Лицензия Poly Haven](https://polyhaven.com/license) · [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)

## Phase 06

Интерактивные упражнения используют ранее атрибутированные модели ангара, автомобиля, дорожного знака, ограждений и звуковые записи. Два экземпляра ограждений сохраняют исходную геометрию и материалы, а их размещение управляется вариантом упражнения.

## Промышленно-логистический комплекс Phase 07

| Модель | Автор и лицензия | Треугольники, материалы URP Lit | Размер в проекте |
|---|---|---|---:|
| [Warehouse](https://grab3d.com/models/buildings/warehouse/) | Grab3D, CC0 1.0 | 32 456, 5 материалов | 5 320 867 Б |
| [Shipping Container](https://grab3d.com/models/city/shipping-container-proz/) | Grab3D, CC0 1.0 | 4 208, 1 материал | 1 905 763 Б |
| [Forklift](https://grab3d.com/models/vehicles/forklift/) | Grab3D, CC0 1.0 | 22 104, 6 материалов | 3 006 147 Б |
| [Semi Truck](https://grab3d.com/models/vehicles/semi-truck/) | Grab3D, CC0 1.0 | 49 550, 7 материалов | 6 570 744 Б |

В Art/World сохранены геометрия, UV и локальные LICENSE.txt из архивов. Совпадающие материалы объединены, карты цвета и нормалей уменьшены до 1K. Для URP гладкость записана в альфа-канал карты metallic. В размер входят OBJ, MTL, карты и файл лицензии.

| Ресурс | Автор и лицензия | Импорт |
|---|---|---|
| [Overcast Soil (Pure Sky)](https://polyhaven.com/a/overcast_soil_puresky) | Sergej Majboroda, обработка Jarod Guest, CC0 1.0 | HDRI 1K, 1 195 816 Б |
| [Industrial Sunset (Pure Sky)](https://polyhaven.com/a/industrial_sunset_puresky) | Sergej Majboroda, обработка Jarod Guest, CC0 1.0 | HDRI 1K, 1 158 432 Б |
| [100 CC0 SFX #2](https://opengameart.org/content/100-cc0-sfx-2) | rubberduck, CC0 1.0 | Construction Site → IndustrialYard.ogg, 170 609 Б. Machine 02 → Equipment.ogg, 123 685 Б |

CC0 1.0 позволяет включать оригинальные файлы и производные в публичный GitHub. [Текст CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)

## Phase 13 · библиотека окружения

\`WorldKit\` использует ранее учтённые модели Grab3D, жилой дом, дерево и сервисный автомобиль из существующего полигона. Префабы ссылаются на те же импортированные меши и материалы. Меш \`open-hangar-shell.asset\` производный от CC0 Aircraft Hangar Grab3D. При запекании из него исключены сабмеши дверей, назначение остальных материалов сохранено. Текстура пола использует ранее импортированный Concrete Floor 02 Poly Haven. Кольца, кромки, опоры, тоннель, рельеф и ручей созданы для проекта. Звук ветра и промышленного двора воспроизводится из существующей CC0 библиотеки.

## Phase 14

[Реестр моделей и карт Phase 14](docs/ASSET_LICENSES.md) фиксирует источники, CC0 и обработку в Blender.

## Phase 14.1 · AeroTrain Open Region

[Реестр Phase 14.1](docs/ASSET_LICENSES.md#phase-141--aerotrain-open-region) перечисляет 25 источников моделей и четыре набора карт Poly Haven с лицензией CC0 1.0, а также атрибуцию голубей и записи реки. Ночная и дневная сцены используют уже учтённые HDRI и звуковые записи.

## Phase 14.2 · детали открытого региона

CC0 1.0. Двенадцать моделей Poly Haven включают две ступени хвойного яруса, подлесок, уличные и рабочие детали. Одиннадцать пакетов Grab3D включают варианты домов, фермерскую застройку, инвентарь и бабочку. Ссылки на каждую модель и авторы приведены в [реестре Phase 14.2](docs/ASSET_LICENSES.md#phase-142--детали-открытого-региона). Лицензии Grab3D входят в папки исходных моделей.


## Обновление полёта от 14 декабря 2026 года

В оформлении берега и квартала повторно использованы модели растительности и камней из перечисленных выше библиотек. Новых сторонних 3D-моделей нет. Фон меню `OpenRegion/Launch.png` создан для проекта средствами OpenAI Image Generation и используется только как двухмерная иллюстрация интерфейса. Превью `OpenRegion/Preview.jpg` получено из игрового кадра AeroTrain VR.

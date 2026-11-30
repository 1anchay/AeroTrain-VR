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

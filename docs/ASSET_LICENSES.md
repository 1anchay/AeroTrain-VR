# Реестр ресурсов Phase 14

Poly Haven распространяет перечисленные модели и карты под CC0 1.0. Лицензия допускает использование в приложении и публикацию исходных файлов и производных в открытом репозитории. [Лицензия Poly Haven](https://polyhaven.com/license) · [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)

| Ресурс | Авторы | Использование |
|---|---|---|
| [Namaqualand Boulder 05](https://polyhaven.com/a/namaqualand_boulder_05) | Jenelle van Heerden, Dario Barresi | Камни на краю полосы и в природной зоне |
| [Utility Box 02](https://polyhaven.com/a/utility_box_02) | James Ray Cock | Электрощиты в технических зонах |
| [Dandelion 01](https://polyhaven.com/a/dandelion_01) | Rob Tuytel, Rico Cilliers | Локальные группы растений |
| [Old Tyre](https://polyhaven.com/a/old_tyre) | MP | Следы эксплуатации у полосы и в ангаре |
| [Forest Ground 04](https://polyhaven.com/a/forest_ground_04) | Rob Tuytel, Rico Cilliers | Грунт, каменистые пятна и лесная подстилка |
| [Concrete Floor 02](https://polyhaven.com/a/concrete_floor_02) | Rob Tuytel | Бетон ремонтного поста |
| [Asphalt Track](https://polyhaven.com/a/asphalt_track) | Dimitrios Savva | Сухой и влажный асфальт |

В `Assets/_AeroTrain/Art/Phase14` сохранены импортированные модели и карты. glTF конвертированы в OBJ в Blender 4.4. Сохранены UV, валун упрощён до примерно 14 тысяч треугольников. Из набора одуванчиков выбраны три меньших варианта. Для материалов используются цвет, нормали и упакованная карта. Красный канал содержит металлическость, зелёный — AO, альфа — гладкость. Гладкость получена инвертированием исходной шероховатости. Цветовые карты читаются в sRGB, данные масок и нормалей — в линейном пространстве. У одуванчиков прозрачность объединена с цветовой картой.

Шейдеры грунта, воды и следов эксплуатации, силуэты дальних птиц и игровые кадры созданы в проекте. Происхождение переиспользованных зданий, пультов, HDRI и звуков зафиксировано в [THIRD_PARTY_ASSETS.md](../THIRD_PARTY_ASSETS.md).

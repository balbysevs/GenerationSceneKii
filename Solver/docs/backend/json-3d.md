# Обмен JSON в 3D

Генератор передаёт решателю сцены в формате JSON. Это один контракт для окна и консоли.
Форма документа проверена по
[SceneDtoMapper первой команды](https://github.com/balbysevs/GenerationSceneKii/blob/05616095b811eefa532b0eba4f2d16c143ea644a/SceneGenerator.Serialization/Mapping/SceneDtoMapper.cs).

## Исходная сцена

Полные примеры: [конечная сцена](../../examples/scene-3d.json) и
[бесконечная высота](../../examples/scene-3d-unbounded.json).
Эти демонстрационные файлы подготовлены вручную на основе формы контрольного экспорта 2D.

| Поле | Условие |
| --- | --- |
| schemaVersion | 1.0 для одного КИИ, 1.1 для нескольких |
| mode | "3D" |
| coordinateSystem | localCartesian, meters, east/north/up |
| bounds.min | x, y, z; z совпадает с отметкой земли |
| bounds.max | x, y; z — потолок, отсутствие z или null означает бесконечность |
| terrain | type: flat, elevation совпадает с bounds.min.z |
| objects | Все КИИ в начале, затем obstacle. Идентификаторы уникальны |
| geometry.type | polygonPrism |
| geometry.footprint.outer | Простой многоугольник без повторения первой вершины в конце |
| geometry.footprint.holes | Массив контуров дворов, может быть пустым |
| geometry.baseElevation | Отметка основания не ниже земли |
| geometry.height | Положительная конечная высота |
| radarPlacementZones | По одной зоне на каждую крышу КИИ, разрешены outerBoundary и center |

Размеры должны быть геометрически корректны; маленькие контрольные сцены допустимы.
Здания помещаются в границы и не пересекаются внутренностями.
Высота вышки отсчитывается от крыши КИИ, указанного в `objectId` радара. Покрытие оптимизируется по всем кандидатам вместе.

Бесконечность задаётся именно отсутствием bounds.max.z или null.
Строки "Infinity", "NaN", нулевая высота и потолок ниже крыши не подходят.
Поля x/y верхней границы обязательны.

Экспортёр первой команды записывает observationArea.type = terrainSurface,
excludeObjectFootprints = true, в том числе для 3D. Этот вариант принимается
для совместимости. В соответствии с согласованной задачей наш решатель **в 3D
наблюдает воздух**, а не поверхность земли. Также принимается явное описание:

```json
"observationArea": {
  "type": "airVolume",
  "extent": "sceneBounds",
  "excludeObjectVolumes": true
}
```

Исходное поле observationArea при экспорте не переписывается. Реальная модель расчёта
записывается отдельно: solver.observationModel = airVolumeExcludingBuildings.
Читатель результата должен использовать это описание для интерпретации покрытия.

Файлы с radars или solver — результаты, а не исходные сцены. Повторный импорт
результата как новой задачи отклоняется; пересчёт выполняется по исходному JSON.

## Настройки

[Полный пример](../../examples/solver-settings-3d.json):

```json
{
  "schemaVersion": "1.0",
  "mode": "3D",
  "radarCount": 2,
  "radius": 3000,
  "discretization": {
    "candidateStep": 1000,
    "coverageStep": 1000,
    "maxCandidatePositions": 10000,
    "maxGridCells": 1000000,
    "maxBitsetBytes": 268435456
  },
  "spatial": {
    "verticalCoverageStep": 10,
    "towerHeightStep": 15,
    "towerCostAt30Meters": 400000
  }
}
```

Количество радаров 1–10, радиус 3000–7000 м. Шаги — положительные конечные числа.
Раздел spatial и его поля необязательны для mode:3D: значения по умолчанию
100 м по Z, 10 м для высот вышек, 400000 ₽ за 30 м.
Цена неотрицательна, верхний технический предел — decimal.MaxValue / 10.
Неизвестные имена настроек и null вместо объекта отклоняются.

Необязательное поле `openSky: true` снимает потолок при расчёте исходной сцены
с заданным `bounds.max.z`. Экспорт сохраняет исходные границы и записывает
применённый параметр в `solver.settings.openSky`.
Загружаются также сохранённые ранее настройки с полями `verticalStep`, `towerStep`
и `towerPrice` верхнего уровня. При новом сохранении параметры пишутся в `spatial`.

Один SolverSettingsJson читает и записывает оба режима.
В C# возвращается SolverSettings2D с дополнительным свойством Spatial;
имя сохранено для совместимости. При сериализации Spatial != null задаёт mode:3D.
В сеансе режим расчёта определяется самой сценой: можно обработать смешанную серию.
2D игнорирует Spatial; 3D при Spatial == null применяет пространственные значения по умолчанию.

## Результат

ResultJsonWriter3D сохраняет исходные поля документа, в том числе неизвестные метаданные,
и добавляет radars и solver. Смысл полей сохраняется; исходные пробелы и форматирование
не обязаны сохраниться.

В radars каждый элемент содержит id, objectId, position:{x,y,z}, radius,
towerHeight и towerCost. Z — абсолютная отметка радара, towerHeight — высота
вышки над крышей. Идентификаторы уникальны даже при одинаковых позициях.

solver содержит:

- algorithm: branchAndBound, objective: coveredVolume3D;
- coverageModel: uniformVoxelCenters, radarModel: omnidirectionalSphere;
- observationModel: airVolumeExcludingBuildings;
- globallyOptimalForDiscreteModel: true и правила перекрытия лучей;
- towerCostModel: linearPerHeight, currency: RUB, totalTowerCost;
- settings — именно параметры этого расчёта;
- search — число кандидатов, посещённых узлов и отсечённых ветвей;
- coverage — размеры сетки, объёмы и границы.

coverage хранит columns, rows, layers, cellWidth, cellDepth, cellHeight, cellVolume,
lowerElevation и sampledUpperElevation. Это позволяет восстановить координаты центров.
coveredVolume — объединение покрытия, sampledObservableVolume — свободный объём
конечной расчётной сетки. При isUnbounded:true observableVolume и coveragePercent равны null.
Никаких невалидных JSON-чисел Infinity не записывается.

## Карты для отрисовки

При ResultJsonOptions.IncludeCoverageGrid = true добавляется solver.coverageGrid:

- encoding: base64-lsb0;
- indexOrder: x-y-z, rowDirection: south-to-north, layerDirection: bottom-to-top;
- excludedMask и coveredMask;
- radarMasks — пары radarId / coveredMask для каждого радара.

Индекс центра: i = (layer * rows + row) * columns + column.
Его бит находится в bytes[i / 8], маска 1 << (i % 8).
Хвостовые биты последнего байта равны нулю.
Каждая маска занимает ceil(columns * rows * layers / 8) байт до Base64.
Отсутствие coverageGrid означает, что карты не экспортировались.

Центр ячейки:

    X = bounds.min.x + (column + 0.5) * cellWidth
    Y = bounds.min.y + (row + 0.5) * cellDepth
    Z = lowerElevation + (layer + 0.5) * cellHeight

Для живого UI проще пользоваться CoverageMap3D в памяти: повторно разбирать JSON
или раскодировать Base64 не требуется.

## Пример чтения, расчёта и записи

```csharp
using RadarPlacement.Core;
using RadarPlacement.Serialization;

var source = await new SceneJsonReader3D().LoadAsync("examples/scene-3d.json");
var settings = await new SolverSettingsJson().LoadAsync("examples/solver-settings-3d.json");
var result = await Task.Run(() => new RadarPlacementSolver3D().Solve(
    source.Scene, settings.Radars, settings.Discretization, settings.Spatial));

await new ResultJsonWriter3D().SaveAsync(source, result, "Result/example-3d.solved.json",
    new ResultJsonOptions { IncludeCoverageGrid = true });
```

Передавайте писателю тот же документ, по которому рассчитывали результат.
Чужой экземпляр сцены отклоняется, даже если его координаты совпадают.
Существующий файл не заменяется без overwrite:true.
Запись идёт через временный файл; отмена не повреждает ранее готовый файл.

Чтение принимает UTF-8 с BOM и без него. Строгий JSON, ограничения размера/глубины,
повторные ключи и понятные пути ошибок работают так же, как [в 2D](json-2d.md).

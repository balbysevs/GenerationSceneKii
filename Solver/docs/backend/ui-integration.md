# Подключение Avalonia к готовому бэкенду

Окно Avalonia вызывает `SceneFileSolver` и сохраняет результаты через общие JSON-писатели.
Общая консоль тоже вызывает `SceneFileSolver`. Для отдельного интерфейса с собственным
сеансом доступны сервисы, описанные ниже.

## Ссылки и сборка зависимостей

UI подключает проекты `src/RadarPlacement.Services/RadarPlacement.Services.csproj` и
`src/RadarPlacement.Serialization/RadarPlacement.Serialization.csproj`. Core подключается транзитивно;
можно добавить явный ProjectReference для удобства. Ссылка на Console не требуется.

В точке запуска UI создайте один сеанс и один набор зависимостей:

```csharp
using RadarPlacement.Core;
using RadarPlacement.Features;
using RadarPlacement.Features.Repositories;
using RadarPlacement.Serialization;

var session = new ApplicationSession(Path.GetFullPath("."));
var documents = new SceneDocumentStore();

ISceneService scenes = new SceneService(
    new JsonSceneRepository(documents, new SceneJsonReader2D(), new SceneJsonReader3D()), session);
ISettingsService settings = new SettingsService(new JsonSettingsRepository(new SolverSettingsJson()));
IResultService results = new ResultService(
    new JsonResultRepository(documents, new ResultJsonWriter2D(), new ResultJsonWriter3D()), session);
IPlacementSolver solver = new PlacementSolver(new RadarPlacementSolver2D(), new RadarPlacementSolver3D());
IPlacementService placement = new PlacementService(solver, results);
```

Оба JSON-репозитория должны получить **один и тот же** documents.
Он сохраняет исходные JSON-поля для экспорта, не отдавая JSON в ядро и сервисы.
Передайте сервисы и IApplicationSession в ViewModel через конструктор.

## Загрузка и расчёт

```csharp
using var cancellation = new CancellationTokenSource();
await scenes.AddAsync(Path.GetFullPath("examples/scene-3d.json"), cancellation.Token);
session.SetSettings(await settings.LoadAsync(
    Path.GetFullPath("examples/solver-settings-3d.json"), cancellation.Token));

var selected = session.Scenes.ToArray();
var progress = new Progress<SolverProgress2D>(update =>
{
    // Обновить состояние ViewModel: update.Phase, update.VisitedSearchNodes и т. д.
});
string directory = results.CreateRunDirectory();
var summary = await placement.CalculateAsync(
    selected, session.Settings, directory, progress,
    update => { /* Показать состояние отдельной сцены серии. */ },
    cancellation.Token);
```

Свойства конкретного события прогресса перечислены в SolverProgress2D.cs.
Суффикс 2D у общих настроек, прогресса и состояния ячейки сохранён ради совместимости.
Режим определяет SceneSnapshot.Mode; SpatialSettings отвечает только за Z и стоимость.

PlacementService переносит вычислительное ядро в Task.Run. Не вызывайте .Result/.Wait()
из UI-потока. Progress создавайте на UI-потоке, чтобы он захватил SynchronizationContext.
При работе без такого контекста обработчики должны самостоятельно передавать изменения
интерфейсу. Один сеанс рассчитан на последовательные операции: блокируйте повторный запуск,
изменение списка и параметров до окончания текущей операции. Независимые экземпляры ядра
можно запускать параллельно с разными сценами.

Кнопка отмены вызывает cancellation.Cancel(). Для следующей операции нужен новый токен.
Сводка возвращает количество рассчитанных, сохранённых, ошибочных сцен и признак отмены.
Ошибка пересчёта оставляет прежний результат, сбой записи оставляет новый результат в памяти.
Не считайте наличие старого результата доказательством успеха последнего запуска.

## Что отображать

Каждый SceneEntry предоставляет:

| Свойство | Назначение |
| --- | --- |
| Document.Mode | "2D" или "3D" |
| Document.Scene | Только плоская геометрия; для 3D это свойство выбрасывает исключение |
| Document.SpatialScene | Scene3D или null для 2D |
| Document.Bounds / ObstacleCount / SceneId | Общие сведения для списка |
| Result / SpatialResult | Завершённый результат соответствующего режима |
| HasResult | Готов результат любого режима |
| UsesSettings(session.Settings) | Рассчитан ли результат с текущими параметрами |
| SavedPath / LastFailure | Состояние сохранения и последней попытки |

Для 3D рисуйте Building3D по Footprint, BaseElevation и Height.
Радар задаётся Position.X/Y/Z, а вышка идёт вертикально от крыши до Position.Z.
Стоимость установки — TowerCost, итог — TotalTowerCost.
В result.Spatial и result.Discretization находятся настройки самого результата.

CoverageMap3D позволяет рисовать выбранный слой:

```csharp
var entry = session.Scenes[0];
if (entry.SpatialResult is { } result)
{
    var map = result.Coverage;
    int layer = 0; // UI может менять от 0 до map.Layers - 1.
    for (int y = 0; y < map.Rows; y++)
    for (int x = 0; x < map.Columns; x++)
    {
        var center = map.GetCellCenter(x, y, layer);
        var state = map.GetCellState(x, y, layer);
        bool visibleByFirstRadar = map.IsCoveredByRadar(0, x, y, layer);
        // Передать center/state/visibleByFirstRadar в собственную отрисовку.
    }
}
```

X направлен вправо/на восток, Y — на север; преобразование экранной оси Y делает UI.
Слой 0 находится у земли. Карты показывают ту же модель, по которой найден оптимум.
Одна только сфера вокруг радара не показывает тени от зданий.

Если map.IsUnbounded, полный объём не ограничен, а процент null.
Не заменяйте его на 100% и не делите только на SampledObservableVolume,
выдавая полученный процент за долю всего неба.
Показывайте CoveredVolume и SampledUpperElevation как предел отображаемой сетки.

## Экспорт и параметры

Результаты автоматически сохраняются после расчёта. Для смены папки используйте
results.SetDirectory(path). Для включения битовых карт в последующие файлы —
results.ToggleCoverageGrid(). Текущее состояние: session.IncludeCoverageGrid.
Повторный экспорт без пересчёта: results.SaveManyAsync(...) в новой папке
results.CreateRunDirectory().

Настройки можно сформировать через with и передать session.SetSettings(...).
В Spatial задаются VerticalCoverageStep, TowerHeightStep и TowerCostAt30Meters.
Изменение настроек не меняет старые результаты: проверяйте UsesSettings.
Настройки сохраняются через settings.SaveAsync(...), без ручного написания JSON.

Не привязывайте UI к внутренним классам сетки и поиска.
Публичных моделей, сервисов, карт покрытия и событий достаточно для интерфейса.

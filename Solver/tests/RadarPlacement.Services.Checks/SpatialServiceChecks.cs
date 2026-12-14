using RadarPlacement.Features;
using static ServiceFixtures;

internal static class SpatialServiceChecks
{
    /// <summary>Проверяет внедрение ядра 3D, передачу параметров и запись соответствующего результата.</summary>
    internal static async Task Injection()
    {
        var f = new SpatialServiceFixture();
        using var token = new CancellationTokenSource();
        var summary = await f.Run(token.Token);
        Require(summary.Saved == 1 && f.Core.Calls == 1 && f.Core.Spatial == f.Settings.Spatial &&
            f.Core.Token == token.Token && f.Core.Progress is not null, "Потеряны параметры 3D.");
        Require(f.Entry.HasResult && f.Entry.Result is null && f.Entry.SpatialResult is not null &&
            ReferenceEquals(f.Repository.Written, f.Entry.SpatialResult), "Обход маршрута 3D.");
        Require(f.Entry.UsesSettings(f.Settings), "Свежий результат помечен устаревшим.");
        Require(!f.Entry.UsesSettings(f.Settings with { Spatial = f.Settings.Spatial! with { TowerHeightStep = 10 } }),
            "Не учтено изменение высот.");
        f.Core.Fail = true;
        var result = f.Entry.SpatialResult;
        string? saved = f.Entry.SavedPath;
        Require((await f.Run()).Failed == 1 && ReferenceEquals(result, f.Entry.SpatialResult) &&
            f.Entry.SavedPath == saved, "Пересчёт уничтожил старый 3D-результат.");
    }

    /// <summary>Проверяет сохранение после сбоя, добавление карты и отмену повторной записи.</summary>
    internal static async Task Saving()
    {
        var f = new SpatialServiceFixture();
        f.Repository.Fail = true;
        var summary = await f.Run();
        Require(summary.Calculated == 1 && summary.Saved == 0 && f.Entry.HasResult && f.Entry.SavedPath is null,
            "Потерян несохранённый расчёт.");
        f.Repository.Fail = false;
        f.Results.ToggleCoverageGrid();
        await f.Results.SaveAsync(f.Entry, "retry", default);
        Require(f.Core.Calls == 1 && f.Repository.IncludeGrid && f.Entry.SavedPath == "retry/spatial",
            "Повторная запись пересчитала сцену или потеряла карту.");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Throws<OperationCanceledException>(() => f.Results.SaveAsync(f.Entry, "cancelled", cancellation.Token));
        Require(f.Entry.SavedPath == "retry/spatial", "Отменённая запись заменила путь.");
    }

    /// <summary>Проверяет смешанную серию, отмену между сценами и успешный следующий запуск.</summary>
    internal static async Task MixedCancellation()
    {
        var f = new SpatialServiceFixture();
        var planar = Entry(f.Session, "planar");
        using var token = new CancellationTokenSource();
        var summary = await f.Placement.CalculateAsync(new[] { f.Entry, planar }, f.Settings, "mixed", new IgnoreProgress(),
            update => { if (update.Stage == BatchStage.Saved) token.Cancel(); }, token.Token);
        Require(summary.Cancelled && summary.Saved == 1 && !planar.HasResult && f.Entry.HasResult,
            "Отмена испортила смешанную серию.");
        var retried = await f.Placement.CalculateAsync(new[] { planar }, f.Settings, "retry", new IgnoreProgress(), _ => { }, default);
        Require(retried.Saved == 1 && planar.Result is not null && planar.SpatialResult is null &&
            f.Repository.PlanarWrites == 1 && f.Core.Calls == 1, "Неверный выбор ядра после отмены.");
    }
}

using RadarPlacement.Features;
using static ServiceFixtures;

internal static class BatchChecks
{
    internal static async Task CheckOldResult()
    {
        var session = Session();
        var entry = Entry(session);
        var store = new Results();
        var solver = new TestPlacementSolver();
        var service = new PlacementService(solver, new ResultService(store, session));
        await Run(service, [entry]);
        var result = entry.Result;
        string? saved = entry.SavedPath;
        solver.Fail = true;
        var summary = await Run(service, [entry]);
        Require(summary.Failed == 1 && ReferenceEquals(result, entry.Result) && saved == entry.SavedPath, "Потерян прежний результат.");
    }

    internal static async Task CheckSaveRecovery()
    {
        var session = Session();
        var entry = Entry(session);
        var store = new Results { Fail = true };
        var solver = new TestPlacementSolver();
        var results = new ResultService(store, session);
        var service = new PlacementService(solver, results);
        var summary = await Run(service, [entry]);
        Require(summary.Calculated == 1 && summary.Saved == 0 && entry.Result is not null && entry.SavedPath is null, "Потерян несохранённый результат.");
        store.Fail = false;
        await results.SaveAsync(entry, "retry", default);
        Require(entry.SavedPath is not null && solver.Calls == 1, "Повторное сохранение запустило расчёт.");
    }

    internal static async Task CheckBatchFailure()
    {
        var session = Session();
        var first = Entry(session, "bad");
        var second = Entry(session, "good");
        var solver = new TestPlacementSolver { FailFirst = true };
        var store = new Results();
        var summary = await Run(new PlacementService(solver, new ResultService(store, session)), [first, second]);
        Require(summary.Failed == 1 && summary.Saved == 1 && first.Result is null && second.Result is not null, "Серия остановилась после ошибки.");
    }

    internal static async Task CheckCancellation()
    {
        var session = Session();
        var first = Entry(session, "one");
        var second = Entry(session, "two");
        var solver = new TestPlacementSolver();
        var service = new PlacementService(solver, new ResultService(new Results(), session));
        using var cancel = new CancellationTokenSource();
        var summary = await Run(service, [first, second], update => { if (update.Stage == BatchStage.Saved) cancel.Cancel(); }, cancel.Token);
        Require(summary.Cancelled && first.SavedPath is not null && second.Result is null, "Неверное состояние после отмены.");
        Require((await Run(service, [second])).Saved == 1, "Не работает следующий запуск.");
    }
}

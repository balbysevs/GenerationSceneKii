using System.Text.Json;
using static ConsoleFixtures;

internal static class RecoveryChecks
{
    /// <summary>Проверяет возврат в меню после отмены и успешный повторный расчёт.</summary>
    internal static void CheckCancellationAndRetry()
    {
        using var h = new Harness(Lines("8", "4", "", "4", "", "0"));
        int starts = 0;
        h.Output.OnWrite = text =>
        {
            if (text.Contains("Подготовка сетки наблюдения", StringComparison.Ordinal) && ++starts == 1)
                Require(h.Cancellation.RequestCancellation(), "Нет активной операции для отмены.");
        };
        h.Run();
        Require(starts == 2 && h.App.Session.Scenes.Single().Result is not null, "После отмены должен работать повторный расчёт.");
        Require(Results(h.App.Session.OutputDirectory).Length == 1 && h.Text.Contains("Расчёт отменён", StringComparison.Ordinal), "Отменённый расчёт не должен сохранять частичный результат.");
        Require(!h.Cancellation.RequestCancellation(), "После операции токен должен освобождаться.");
    }

    /// <summary>Проверяет сохранность готовых файлов при отмене серии расчётов.</summary>
    internal static void CheckBatchCancellation()
    {
        using var h = new Harness(root => Lines("1", CopyScene(root, "one.json"), "1", CopyScene(root, "two.json"), "4", "", "0"));
        h.App.Session.SetSettings(ExampleSettings());
        int starts = 0;
        h.Output.OnWrite = text =>
        {
            if (text.Contains("Подготовка сетки наблюдения", StringComparison.Ordinal) && ++starts == 2) h.Cancellation.RequestCancellation();
        };
        h.Run();
        Require(h.App.Session.Scenes[0].SavedPath is not null && h.App.Session.Scenes[1].Result is null, "Состояния серии после отмены неверны.");
        Require(Results(h.App.Session.OutputDirectory).Length == 1, "Результат первой сцены должен остаться на диске.");
    }

    /// <summary>Проверяет повторное сохранение результата из памяти после ошибки записи.</summary>
    internal static void CheckSavingRecovery()
    {
        using var h = new Harness(Lines("8", "4", "", "6", "3", "", "0", "0"));
        string? blockedPath = null;
        h.Output.OnWrite = text =>
        {
            if (text.Contains("Оптимум дискретной модели найден", StringComparison.Ordinal) && blockedPath is null)
            {
                string run = Directory.GetDirectories(h.App.Session.OutputDirectory).Single();
                blockedPath = Path.Combine(run, "001-scene-2d.solved.json");
                File.WriteAllText(blockedPath, "sentinel"); // Имитируем конфликт файла между расчётом и сохранением.
            }
        };
        h.Run();
        Require(blockedPath is not null && File.ReadAllText(blockedPath) == "sentinel", "Существующий файл был перезаписан.");
        var entry = h.App.Session.Scenes.Single();
        Require(entry.Result is not null && entry.SavedPath is not null && entry.SavedPath != blockedPath, "Результат не удалось повторно сохранить.");
        using var saved = JsonDocument.Parse(File.ReadAllText(entry.SavedPath!));
        Require(saved.RootElement.GetProperty("radars").GetArrayLength() == 2 && h.Text.Contains("Результат остался в памяти", StringComparison.Ordinal), "Нет восстановления после ошибки сохранения.");
    }

    /// <summary>Проверяет обработку недоступного каталога вывода до начала расчёта.</summary>
    internal static void CheckOutputFailure()
    {
        using var h = new Harness(Lines("8", "4", "", "0"));
        File.WriteAllText(h.App.Session.OutputDirectory, "not a directory");
        Require(h.Run() == 0 && h.App.Session.Scenes.Single().Result is null, "Ошибка папки должна вернуть меню до расчёта.");
        Require(File.ReadAllText(h.App.Session.OutputDirectory) == "not a directory" && h.Text.Contains("Ошибка:", StringComparison.Ordinal), "Файл не должен заменяться папкой.");
    }
}

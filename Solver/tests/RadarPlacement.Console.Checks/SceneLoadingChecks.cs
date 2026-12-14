using static ConsoleFixtures;

internal static class SceneLoadingChecks
{
    /// <summary>Проверяет загрузку по пути с пробелами и кириллицей, повторный выбор и ошибку чтения.</summary>
    internal static void CheckFileLoading()
    {
        using var h = new Harness(root =>
        {
            string path = CopyScene(root, "моя сцена.json");
            File.WriteAllText(Path.Combine(root, "bad.json"), "{");
            return Lines("1", "\"" + path + "\"", "1", "моя сцена.json", "1", "bad.json", "0");
        });
        h.Run();
        Require(h.App.Session.Scenes.Count == 1, "Дубли/ошибки не должны создавать записи.");
        Require(h.Text.Contains("Уже в списке", StringComparison.Ordinal) && h.Text.Contains("Некорректный JSON", StringComparison.Ordinal), "Нет сообщений о проблемах загрузки.");
    }

    /// <summary>Проверяет обработку смешанного содержимого папки и ограничение поиска её верхним уровнем.</summary>
    internal static void CheckFolderLoading()
    {
        using var h = new Harness(root =>
        {
            string directory = Path.Combine(root, "scenes");
            CopyScene(directory, "one.json");
            CopyScene(directory, "two.JSON");
            CopyScene(Path.Combine(directory, "nested"), "not-loaded.json");
            File.WriteAllText(Path.Combine(directory, "bad.json"), "{}");
            File.WriteAllText(Path.Combine(directory, "note.txt"), "text");
            return Lines("2", directory, "2", directory, "0");
        });
        h.Run();
        Require(h.App.Session.Scenes.Count == 2, "Папка должна добавлять только два корректных файла без рекурсии и дублей.");
        Require(h.Text.Contains("добавлено 2", StringComparison.Ordinal) && h.Text.Contains("ошибок 1", StringComparison.Ordinal), "Нет сводки частичной загрузки.");
    }

    /// <summary>Проверяет удаление записей из сеанса с сохранением файлов на диске.</summary>
    internal static void CheckRemoval()
    {
        using var h = new Harness(Lines("8", "4", "", "7", "1", "0"));
        h.Run();
        Require(h.App.Session.Scenes.Count == 0 && Results(h.App.Session.OutputDirectory).Length == 1 && File.Exists(FixturePath()),
            "Удаление из сеанса должно сохранять файлы на диске.");
    }
}

using RadarPlacement.Features;

namespace RadarPlacement.ConsoleApp;

/// <summary>Загружает в сеанс отдельные сцены, папку со сценами или учебный пример.</summary>
internal sealed partial class SceneTransport(ConsoleContext context, ISceneService scenes, ISettingsService settingsService) : ConsoleFeature(context)
{
    internal async Task AddFileAsync()
    {
        string? path = _ui.ReadPath("Путь к JSON-сцене");
        if (path is null) return;
        using var operation = _cancellation.Begin();
        await AddSceneAsync(path, operation.Token);
    }

    private async Task AddSceneAsync(string path, CancellationToken token)
    {
        bool added = await scenes.AddAsync(path, token);
        ShowLoadedScene(path, added);
    }

    private void ShowLoadedScene(string path, bool added)
    {
        var entry = Session.FindScene(path)!;
        Session.CurrentScene = entry;
        if (!added)
        {
            _ui.Line("Уже в списке: " + ConsoleUi.Safe(path));
            return;
        }
        _ui.Line($"Добавлена сцена #{Session.Scenes.Count}: {ConsoleUi.Safe(entry.Document.SceneId)}; помех: {entry.Document.Scene.Obstacles.Count}.");
    }

    internal async Task AddDirectoryAsync()
    {
        string? directory = _ui.ReadPath("Папка со сценами (только JSON непосредственно в этой папке)");
        if (directory is null) return;
        using var operation = _cancellation.Begin();
        var summary = await scenes.LoadDirectoryAsync(directory, update =>
        {
            if (update.Error is null) ShowLoadedScene(update.Path, update.Added);
            else _ui.Line($"Не загружен {ConsoleUi.Safe(Path.GetFileName(update.Path))}: {ConsoleUi.Safe(update.Error.Message)}");
        }, operation.Token);
        _ui.Line($"Загрузка папки завершена: добавлено {summary.Added}, уже в списке {summary.Duplicates}, ошибок {summary.Errors}.");
        if (summary.Total == 0) _ui.Line("JSON-файлы не найдены. Подпапки автоматически не обходятся.");
    }

    internal async Task LoadDemoAsync()
    {
        using var operation = _cancellation.Begin();
        string scenePath = Path.Combine(_demoDirectory, "scene-2d.json");
        // Настройки читаем до изменения сеанса: неполный комплект примера не должен
        // оставлять пользователя с неожиданно изменившимися параметрами.
        var settings = await settingsService.LoadAsync(Path.Combine(_demoDirectory, "solver-settings-2d.json"), operation.Token);
        await AddSceneAsync(scenePath, operation.Token);
        Session.SetSettings(settings);
        _ui.Line("Пример готов: два радара, радиус 3000 м, шаг позиций 500 м, шаг покрытия 1000 м.");
        _ui.Line("Это грубая демонстрационная сетка. Для расчёта выберите пункт 4.");
    }
}

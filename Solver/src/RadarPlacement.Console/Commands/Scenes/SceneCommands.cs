using RadarPlacement.Features;

namespace RadarPlacement.ConsoleApp;

/// <summary>Загружает в сеанс отдельные сцены, папку со сценами или учебный пример.</summary>
internal sealed partial class SceneCommands : ConsoleFeature
{
    private readonly ISceneService _scenes;
    private readonly ISettingsService _settingsService;

    internal SceneCommands(ConsoleContext context, ISceneService scenes, ISettingsService settingsService) : base(context)
    {
        _scenes = scenes;
        _settingsService = settingsService;
    }

    /// <summary>Запрашивает путь к файлу и запускает загрузку сцены с поддержкой отмены.</summary>
    internal async Task AddFileAsync()
    {
        string? path = _ui.ReadPath("Путь к JSON-сцене");
        if (path is null) return;
        using var operation = _cancellation.Begin();
        await AddSceneAsync(path, operation.Token);
    }

    /// <summary>Передаёт путь сервису сцен и показывает результат добавления.</summary>
    private async Task AddSceneAsync(string path, CancellationToken token)
    {
        bool added = await _scenes.AddAsync(path, token);
        ShowLoadedScene(path, added);
    }

    /// <summary>Делает загруженную сцену текущей и сообщает, добавлена ли новая запись.</summary>
    private void ShowLoadedScene(string path, bool added)
    {
        var entry = Session.FindScene(path)!;
        Session.CurrentScene = entry;
        if (!added)
        {
            _ui.Line("Уже в списке: " + ConsoleUi.Safe(path));
            return;
        }
        _ui.Line($"Добавлена сцена #{Session.Scenes.Count}: {ConsoleUi.Safe(entry.Document.SceneId)}; помех: {entry.Document.ObstacleCount}.");
    }

    /// <summary>Запрашивает каталог и показывает результаты загрузки отдельных файлов и всей папки.</summary>
    internal async Task AddDirectoryAsync()
    {
        string? directory = _ui.ReadPath("Папка со сценами (только JSON непосредственно в этой папке)");
        if (directory is null) return;
        using var operation = _cancellation.Begin();
        var summary = await _scenes.LoadDirectoryAsync(directory, update =>
        {
            if (update.Error is null) ShowLoadedScene(update.Path, update.Added);
            else _ui.Line($"Не загружен {ConsoleUi.Safe(Path.GetFileName(update.Path))}: {ConsoleUi.Safe(update.Error.Message)}");
        }, operation.Token);
        _ui.Line($"Загрузка папки завершена: добавлено {summary.Added}, уже в списке {summary.Duplicates}, ошибок {summary.Errors}.");
        if (summary.Total == 0) _ui.Line("JSON-файлы не найдены. Подпапки автоматически не обходятся.");
    }

    /// <summary>Загружает учебную сцену и применяет настройки из комплекта примера.</summary>
    internal async Task LoadDemoAsync()
    {
        using var operation = _cancellation.Begin();
        string scenePath = Path.Combine(_demoDirectory, "scene-2d.json");
        // Настройки читаем до изменения сеанса: неполный комплект примера не должен
        // оставлять пользователя с неожиданно изменившимися параметрами.
        var settings = await _settingsService.LoadAsync(Path.Combine(_demoDirectory, "solver-settings-2d.json"), operation.Token);
        await AddSceneAsync(scenePath, operation.Token);
        Session.SetSettings(settings);
        _ui.Line("Пример готов: два радара, радиус 3000 м, шаг позиций 500 м, шаг покрытия 1000 м.");
        _ui.Line("Это грубая демонстрационная сетка. Для расчёта выберите пункт 4.");
    }
}

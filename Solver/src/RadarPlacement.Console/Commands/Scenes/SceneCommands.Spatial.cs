namespace RadarPlacement.ConsoleApp;

internal sealed partial class SceneCommands
{
    /// <summary>Загружает пространственный пример и его параметры для проверки полного пути через консоль.</summary>
    internal async Task LoadSpatialDemoAsync()
    {
        using var operation = _cancellation.Begin();
        var settings = await _settingsService.LoadAsync(Path.Combine(_demoDirectory, "solver-settings-3d.json"), operation.Token);
        await AddSceneAsync(Path.Combine(_demoDirectory, "scene-3d.json"), operation.Token);
        Session.SetSettings(settings);
        _ui.Line("Пример 3D загружен. Выберите пункт 4 для расчёта и пункт 5 для координат и стоимости.");
    }
}

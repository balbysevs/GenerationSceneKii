using RadarPlacement.Features;
using RadarPlacement.Serialization;

namespace RadarPlacement.ConsoleApp;

/// <summary>Управляет меню настроек и загрузкой или сохранением выбранных значений.</summary>
internal sealed partial class SettingsCommands : ConsoleFeature
{
    private readonly ISettingsService _settingsService;

    internal SettingsCommands(ConsoleContext context, ISettingsService settingsService) : base(context)
    {
        _settingsService = settingsService;
    }

    /// <summary>Ведёт диалог изменения, загрузки и сохранения настроек до возврата в главное меню.</summary>
    internal async Task SettingsMenuAsync()
    {
        while (true)
        {
            var settings = Session.Settings;
            ShowMenu();
            try
            {
                string choice = _ui.Read("Выберите параметр: ");
                _ui.BeginScreen("Изменение настроек");
                if (choice == "0") return;
                await EditSettingAsync(choice, settings);
            }
            catch (OperationCanceledException) { _ui.Line("Операция с настройками отменена."); }
            catch (Exception exception) when (ConsoleErrors.IsExpected(exception)) { _ui.Line("Ошибка: " + ConsoleUi.Safe(exception.Message)); }
            _ui.Pause();
        }
    }

    /// <summary>Применяет параметры к сеансу и сообщает о результатах, рассчитанных с другими настройками.</summary>
    private void SetSettings(SolverSettings2D settings)
    {
        Session.SetSettings(settings);
        _ui.Line("Настройки применены.");
        int oldResults = Session.Scenes.Count(s => s.HasResult && !s.UsesSettings(settings));
        if (oldResults > 0) _ui.Line($"Результатов с другими настройками: {oldResults}. Для обновления выберите расчёт в главном меню.");
    }

    /// <summary>Запрашивает путь и применяет настройки из выбранного JSON-файла.</summary>
    private async Task LoadSettingsAsync()
    {
        string? path = _ui.ReadPath("Путь к JSON-настройкам");
        if (path is null) return;
        using var operation = _cancellation.Begin();
        var settings = await _settingsService.LoadAsync(path, operation.Token);
        SetSettings(settings);
    }

    /// <summary>Запрашивает путь, подтверждает замену существующего файла и сохраняет настройки сеанса.</summary>
    private async Task SaveSettingsAsync()
    {
        string? path = _ui.ReadPath("Куда сохранить настройки", "solver-settings.json");
        if (path is null) return;
        bool overwrite = _settingsService.Exists(path);
        if (overwrite && !_ui.Confirm("Заменить существующий файл " + ConsoleUi.Safe(path) + "?")) return;
        using var operation = _cancellation.Begin();
        await _settingsService.SaveAsync(Session.Settings, path, overwrite, operation.Token);
        _ui.Line("Настройки сохранены: " + ConsoleUi.Safe(path));
    }

    /// <summary>Показывает текущие параметры радаров, сетки и доступные команды настройки.</summary>
    private void ShowMenu()
    {
        var settings = Session.Settings;
        var grid = settings.Discretization;
        _ui.BeginScreen("Настройки расчёта");
        _ui.Line("Настройки расчёта");
        _ui.Line($"1 — Количество радаров: {settings.Radars.RadarCount} (1–10)");
        _ui.Line($"2 — Радиус каждого: {ConsoleUi.Number(settings.Radars.Radius)} м (3000–7000)");
        _ui.Line($"3 — Шаг позиций на КИИ: {ConsoleUi.Number(grid.CandidateStep)} м");
        _ui.Line($"4 — Шаг покрытия: {ConsoleUi.Number(grid.CoverageStep)} м");
        _ui.Line($"5 — Лимиты: {grid.MaxCandidatePositions} позиций, {grid.MaxGridCells} ячеек, " +
            $"{ConsoleUi.Number(grid.MaxBitsetBytes / 1048576.0)} МиБ битовых буферов");
        _ui.Line("6 — Загрузить настройки из JSON");
        _ui.Line("7 — Сохранить настройки в JSON");
        _ui.Line("8 — Восстановить настройки по умолчанию");
        var spatial = settings.Spatial ?? new RadarPlacement.Core.Configuration.SpatialSettings();
        _ui.Line($"9 — 3D: шаг Z {ConsoleUi.Number(spatial.VerticalCoverageStep)} м; " +
            $"шаг вышек {ConsoleUi.Number(spatial.TowerHeightStep)} м; цена 30 м {spatial.TowerCostAt30Meters:N2} ₽");
        _ui.Line("0 — Назад");
    }
}

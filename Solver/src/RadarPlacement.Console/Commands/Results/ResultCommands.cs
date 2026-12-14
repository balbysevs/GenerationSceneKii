using RadarPlacement.Features;

namespace RadarPlacement.ConsoleApp;

/// <summary>Управляет настройками экспорта и повторным сохранением результатов.</summary>
internal sealed partial class ResultCommands : ConsoleFeature
{
    private readonly IResultService _results;
    private readonly SceneCommands _scenes;

    internal ResultCommands(ConsoleContext context, IResultService results, SceneCommands scenes) : base(context)
    {
        _results = results;
        _scenes = scenes;
    }

    /// <summary>Показывает меню выбора каталога, экспорта карт и повторного сохранения.</summary>
    internal async Task OutputMenuAsync()
    {
        while (true)
        {
            _ui.BeginScreen("Сохранение результатов");
            _ui.Line("Сохранение результатов");
            _ui.Line("1 — Папка: " + ConsoleUi.Safe(Session.OutputDirectory));
            _ui.Line("2 — Карты покрытия в JSON: " + (Session.IncludeCoverageGrid ? "включены" : "выключены") + " (переключить)");
            _ui.Line("3 — Сохранить имеющиеся результаты в новую папку запуска");
            _ui.Line("0 — Назад");
            try
            {
                string choice = _ui.Read("Выберите пункт: ");
                _ui.BeginScreen("Параметры сохранения");
                switch (choice)
                {
                    case "0": return;
                    case "1":
                        string? path = _ui.ReadPath("Папка результатов", Session.OutputDirectory);
                        if (path is null) break;
                        _results.SetDirectory(path);
                        _ui.Line("Папка результатов изменена. Она будет создана при сохранении.");
                        break;
                    case "2":
                        _results.ToggleCoverageGrid();
                        _ui.Line("Экспорт карт " + (Session.IncludeCoverageGrid ? "включён." : "выключен."));
                        break;
                    case "3": await SaveExistingResultsAsync(); break;
                    default: _ui.Line("Введите номер пункта от 0 до 3."); break;
                }
            }
            catch (OperationCanceledException) { _ui.Line("Сохранение отменено. Уже записанные файлы остаются на диске."); }
            catch (Exception exception) when (ConsoleErrors.IsExpected(exception)) { _ui.Line("Ошибка: " + ConsoleUi.Safe(exception.Message)); }
            _ui.Pause();
        }
    }

    /// <summary>Предлагает выбрать сцены и сохраняет уже рассчитанные результаты в новой папке запуска.</summary>
    private async Task SaveExistingResultsAsync()
    {
        var selected = _scenes.SelectScenes("Сохранить");
        var ready = selected.Where(s => s.HasResult).ToArray();
        if (selected.Length == 0) return;
        if (ready.Length == 0) { _ui.Line("У выбранных сцен ещё нет готовых результатов."); return; }
        _ui.BeginScreen("Сохранение результатов");
        using var operation = _cancellation.Begin();
        string directory = _results.CreateRunDirectory();
        _ui.Line("Новая папка сохранения: " + ConsoleUi.Safe(directory));
        var summary = await _results.SaveManyAsync(ready, directory, ShowSaveUpdate, operation.Token);
        _ui.Line($"Сохранено {summary.Saved}, ошибок {summary.Failed}, без результата {selected.Length - ready.Length}.");
    }

    /// <summary>Показывает ход повторного сохранения и отмечает запись со старыми настройками.</summary>
    private void ShowSaveUpdate(ResultSaveUpdate update)
    {
        var entry = update.Entry;
        Session.CurrentScene = entry;
        if (update.Error is not null)
            _ui.Line("Не удалось сохранить " + ConsoleUi.Safe(entry.Document.SceneId) + ": " + ConsoleUi.Safe(update.Error.Message));
        else if (update.Saved)
            _ui.Line("  Сохранено: " + ConsoleUi.Safe(entry.SavedPath!));
        else if (!entry.UsesSettings(Session.Settings))
            _ui.Line("Сохраняется прежний результат со своими настройками: " + ConsoleUi.Safe(entry.Document.SceneId));
    }
}

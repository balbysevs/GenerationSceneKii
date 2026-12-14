using RadarPlacement.Serialization;

namespace RadarPlacement.ConsoleApp;

internal sealed partial class SettingsCommands
{
    /// <summary>Обрабатывает выбранный пункт меню редактирования параметров расчёта.</summary>
    private async Task EditSettingAsync(string choice, SolverSettings2D settings)
    {
        var radars = settings.Radars;
        var grid = settings.Discretization;
        switch (choice)
        {
            case "1":
                int count = (int)_ui.ReadInteger("Количество радаров", radars.RadarCount, 1, 10);
                SetSettings(settings with { Radars = radars with { RadarCount = count } });
                break;
            case "2":
                double radius = _ui.ReadNumber("Радиус, м", radars.Radius, 3000, 7000);
                SetSettings(settings with { Radars = radars with { Radius = radius } });
                break;
            case "3":
                double candidateStep = _ui.ReadNumber("Шаг позиций, м (положительное число)", grid.CandidateStep, double.Epsilon, double.MaxValue);
                SetSettings(settings with { Discretization = grid with { CandidateStep = candidateStep } });
                break;
            case "4":
                double coverageStep = _ui.ReadNumber("Шаг покрытия, м (положительное число)", grid.CoverageStep, double.Epsilon, double.MaxValue);
                SetSettings(settings with { Discretization = grid with { CoverageStep = coverageStep } });
                break;
            case "5": EditResourceLimits(); break;
            case "6": await LoadSettingsAsync(); break;
            case "7": await SaveSettingsAsync(); break;
            case "8": SetSettings(new()); break;
            case "9": EditSpatialSettings(); break;
            default: _ui.Line("Введите номер пункта от 0 до 9."); break;
        }
    }

    /// <summary>Считывает все три лимита ресурсов и применяет их вместе после успешного ввода.</summary>
    private void EditResourceLimits()
    {
        var current = Session.Settings.Discretization;
        // Все три значения собираются локально. При EOF или ошибке старый набор остаётся целым.
        int positions = (int)_ui.ReadInteger("Максимум позиций", current.MaxCandidatePositions, 1, int.MaxValue);
        int cells = (int)_ui.ReadInteger("Максимум ячеек", current.MaxGridCells, 1, int.MaxValue);
        long bytes = _ui.ReadInteger("Максимум битовых буферов, байт (256 МиБ = 268435456)", current.MaxBitsetBytes, 1, long.MaxValue);
        SetSettings(Session.Settings with
        {
            Discretization = current with
            {
                MaxCandidatePositions = positions,
                MaxGridCells = cells,
                MaxBitsetBytes = bytes
            }
        });
    }
}

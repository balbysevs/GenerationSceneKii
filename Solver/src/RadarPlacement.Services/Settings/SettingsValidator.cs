using RadarPlacement.Serialization;
namespace RadarPlacement.Features;
/// <summary>Ошибка параметра расчёта с именем поля для отображения в интерфейсе или в диагностике JSON.</summary>
public sealed class SettingsValidationException : ArgumentException
{
    public string Field { get; }

    public SettingsValidationException(string field, string message) : base(message)
    {
        Field = field;
    }
}
public static class SettingsValidator
{
    /// <summary>Проверяет диапазоны радаров, шаги сетки и лимиты ресурсов, указывая поле с ошибкой.</summary>
    public static void Validate(SolverSettings2D settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Radars is null) throw new SettingsValidationException("", "Параметры радаров отсутствуют.");
        if (settings.Discretization is null) throw new SettingsValidationException("discretization", "Параметры дискретизации отсутствуют.");
        if (settings.Radars.RadarCount < 1 || settings.Radars.RadarCount > 10)
            throw new SettingsValidationException("radarCount", "Допускается от 1 до 10 радаров.");
        double radius = settings.Radars.Radius;
        if (!double.IsFinite(radius) || radius < 3000 || radius > 7000)
            throw new SettingsValidationException("radius", "Радиус должен быть от 3000 до 7000 метров включительно.");
        var grid = settings.Discretization;
        Positive(grid.CandidateStep, "discretization.candidateStep");
        Positive(grid.CoverageStep, "discretization.coverageStep");
        if (grid.MaxCandidatePositions < 1) throw new SettingsValidationException("discretization.maxCandidatePositions", "Лимит должен быть положительным.");
        if (grid.MaxGridCells < 1) throw new SettingsValidationException("discretization.maxGridCells", "Лимит должен быть положительным.");
        if (grid.MaxBitsetBytes < 1) throw new SettingsValidationException("discretization.maxBitsetBytes", "Лимит должен быть положительным.");
        if (settings.OpenSky && settings.Spatial is null)
            throw new SettingsValidationException("openSky", "Режим без верхней границы доступен в настройках 3D.");
        var spatial = settings.Spatial;
        if (spatial is not null)
        {
            Positive(spatial.VerticalCoverageStep, "spatial.verticalCoverageStep");
            Positive(spatial.TowerHeightStep, "spatial.towerHeightStep");
            if (spatial.TowerCostAt30Meters < 0 || spatial.TowerCostAt30Meters > decimal.MaxValue / 10)
                throw new SettingsValidationException("spatial.towerCostAt30Meters", "Некорректная цена вышки.");
        }
    }

    /// <summary>Проверяет, что числовой параметр по указанному пути положителен и конечен.</summary>
    private static void Positive(double value, string path)
    {
        if (!double.IsFinite(value) || value <= 0) throw new SettingsValidationException(path, "Требуется положительное конечное число.");
    }
}

using RadarPlacement.Serialization;
namespace RadarPlacement.Features;
public sealed class SettingsValidationException(string field, string message) : ArgumentException(message)
{
    public string Field { get; } = field;
}
public static class SettingsValidator
{
    public static void Validate(SolverSettings2D settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Radars is null) throw new SettingsValidationException("", "Параметры радаров отсутствуют.");
        if (settings.Discretization is null) throw new SettingsValidationException("discretization", "Параметры дискретизации отсутствуют.");
        if (settings.Radars.RadarCount is < 1 or > 10)
            throw new SettingsValidationException("radarCount", "Допускается от 1 до 10 радаров.");
        if (!double.IsFinite(settings.Radars.Radius) || settings.Radars.Radius is < 3000 or > 7000)
            throw new SettingsValidationException("radius", "Радиус должен быть от 3000 до 7000 метров включительно.");
        var grid = settings.Discretization;
        Positive(grid.CandidateStep, "discretization.candidateStep");
        Positive(grid.CoverageStep, "discretization.coverageStep");
        if (grid.MaxCandidatePositions < 1) throw new SettingsValidationException("discretization.maxCandidatePositions", "Лимит должен быть положительным.");
        if (grid.MaxGridCells < 1) throw new SettingsValidationException("discretization.maxGridCells", "Лимит должен быть положительным.");
        if (grid.MaxBitsetBytes < 1) throw new SettingsValidationException("discretization.maxBitsetBytes", "Лимит должен быть положительным.");
    }

    private static void Positive(double value, string path)
    {
        if (!double.IsFinite(value) || value <= 0) throw new SettingsValidationException(path, "Требуется положительное конечное число.");
    }
}

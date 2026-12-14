using System.Text.Json;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Читает и записывает шаги сетки и ограничения ресурсов внутри настроек решателя.</summary>
internal static class DiscretizationJson
{
    /// <summary>Читает шаги и лимиты сетки, подставляя значения по умолчанию для пропущенных полей.</summary>
    internal static DiscretizationSettings2D Read(JsonElement grid)
    {
        var defaults = new DiscretizationSettings2D();
        const string path = "$.discretization";
        JsonInput.OnlyProperties(grid, path, "candidateStep", "coverageStep", "maxCandidatePositions", "maxGridCells", "maxBitsetBytes");
        return new()
        {
            CandidateStep = OptionalNumber(grid, "candidateStep", defaults.CandidateStep),
            CoverageStep = OptionalNumber(grid, "coverageStep", defaults.CoverageStep),
            MaxCandidatePositions = OptionalPositiveInt(grid, "maxCandidatePositions", defaults.MaxCandidatePositions),
            MaxGridCells = OptionalPositiveInt(grid, "maxGridCells", defaults.MaxGridCells),
            MaxBitsetBytes = grid.TryGetProperty("maxBitsetBytes", out _) ? JsonInput.Integer(grid, "maxBitsetBytes", path) : defaults.MaxBitsetBytes
        };
    }

    /// <summary>Записывает шаги сетки и ограничения ресурсов в раздел discretization.</summary>
    internal static void Write(Utf8JsonWriter writer, DiscretizationSettings2D grid)
    {
        writer.WriteStartObject("discretization");
        writer.WriteNumber("candidateStep", grid.CandidateStep);
        writer.WriteNumber("coverageStep", grid.CoverageStep);
        writer.WriteNumber("maxCandidatePositions", grid.MaxCandidatePositions);
        writer.WriteNumber("maxGridCells", grid.MaxGridCells);
        writer.WriteNumber("maxBitsetBytes", grid.MaxBitsetBytes);
        writer.WriteEndObject();
    }

    /// <summary>Читает необязательное числовое поле или возвращает переданное значение по умолчанию.</summary>
    private static double OptionalNumber(JsonElement parent, string name, double fallback) =>
        parent.TryGetProperty(name, out _) ? JsonInput.Number(parent, name, "$.discretization") : fallback;

    /// <summary>Читает положительное целое поле в диапазоне Int32 или подставляет значение по умолчанию.</summary>
    private static int OptionalPositiveInt(JsonElement parent, string name, int fallback)
    {
        if (!parent.TryGetProperty(name, out _)) return fallback;
        long value = JsonInput.Integer(parent, name, "$.discretization");
        if (value is < 1 or > int.MaxValue) throw new RadarJsonException("$.discretization." + name, "Требуется положительное целое число Int32.");
        return (int)value;
    }
}

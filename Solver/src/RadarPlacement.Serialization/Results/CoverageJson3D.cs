using System.Text.Json;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Serialization;

/// <summary>Показатели объёмного покрытия и явные границы расчётной сетки.</summary>
internal static class CoverageJson3D
{
    /// <summary>Записывает объёмы в м³, шаги, размеры сетки и признак бесконечной области.</summary>
    internal static void Write(Utf8JsonWriter writer, CoverageMap3D map)
    {
        writer.WriteStartObject("coverage");
        writer.WriteString("volumeUnits", "cubicMeters");
        writer.WriteBoolean("isUnbounded", map.IsUnbounded);
        writer.WriteNumber("columns", map.Columns);
        writer.WriteNumber("rows", map.Rows);
        writer.WriteNumber("layers", map.Layers);
        writer.WriteNumber("lowerElevation", map.LowerElevation);
        writer.WriteNumber("sampledUpperElevation", map.SampledUpperElevation);
        writer.WriteNumber("cellWidth", map.CellWidth);
        writer.WriteNumber("cellDepth", map.CellDepth);
        writer.WriteNumber("cellHeight", map.CellHeight);
        writer.WriteNumber("cellVolume", map.CellVolume);
        writer.WriteNumber("sampledObservableCellCount", map.SampledObservableCellCount);
        writer.WriteNumber("coveredCellCount", map.CoveredCellCount);
        writer.WriteNumber("sampledObservableVolume", map.SampledObservableVolume);
        writer.WriteNumber("coveredVolume", map.CoveredVolume);
        if (map.ObservableVolume is double volume) writer.WriteNumber("observableVolume", volume);
        else writer.WriteNull("observableVolume");
        if (map.CoveragePercent is double percent) writer.WriteNumber("coveragePercent", percent);
        else writer.WriteNull("coveragePercent");
        writer.WriteEndObject();
    }
}

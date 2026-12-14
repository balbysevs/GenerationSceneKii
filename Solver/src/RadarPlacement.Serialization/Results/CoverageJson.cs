using System.Text.Json;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Serialization;

/// <summary>Записывает сводку покрытия и, по запросу, битовые карты ячеек.</summary>
internal static class CoverageJson
{
    /// <summary>Записывает размеры сетки, число ячеек, площади и долю покрытия в раздел coverage.</summary>
    internal static void WriteMetrics(Utf8JsonWriter writer, CoverageMap2D map)
    {
        writer.WriteStartObject("coverage");
        writer.WriteString("areaUnits", "squareMeters");
        writer.WriteNumber("columns", map.Columns);
        writer.WriteNumber("rows", map.Rows);
        writer.WriteNumber("cellWidth", map.CellWidth);
        writer.WriteNumber("cellHeight", map.CellHeight);
        writer.WriteNumber("cellArea", map.CellArea);
        writer.WriteNumber("observableCellCount", map.ObservableCellCount);
        writer.WriteNumber("coveredCellCount", map.CoveredCellCount);
        writer.WriteNumber("observableArea", map.ObservableArea);
        writer.WriteNumber("coveredArea", map.CoveredArea);
        if (map.CoveragePercent is double percent) writer.WriteNumber("coveragePercent", percent);
        else writer.WriteNull("coveragePercent");
        writer.WriteEndObject();
    }

    /// <summary>Записывает общие и индивидуальные карты ячеек в Base64 со ссылками на идентификаторы радаров.</summary>
    internal static void WriteGrid(Utf8JsonWriter writer, CoverageMap2D map, string[] ids, CancellationToken token)
    {
        var masks = CoverageGridMasks.FromMap(map, ids.Length, token);
        writer.WriteStartObject("coverageGrid");
        writer.WriteString("encoding", "base64-lsb0");
        writer.WriteString("indexOrder", "row-major");
        writer.WriteString("rowDirection", "south-to-north");
        writer.WriteBase64String("excludedMask", masks.Excluded);
        writer.WriteBase64String("coveredMask", masks.Covered);
        writer.WriteStartArray("radarMasks");
        for (int i = 0; i < ids.Length; i++)
        {
            writer.WriteStartObject();
            writer.WriteString("radarId", ids[i]);
            writer.WriteBase64String("coveredMask", masks.ByRadar[i]);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}

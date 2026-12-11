using System.Text.Json;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Serialization;

/// <summary>Записывает сводку покрытия и, по запросу, битовые карты ячеек.</summary>
internal static class CoverageJson
{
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

    internal static void WriteGrid(Utf8JsonWriter writer, CoverageMap2D map, string[] ids, CancellationToken token)
    {
        var (excluded, covered, individual) = BuildGridMasks(map, ids.Length, token);
        writer.WriteStartObject("coverageGrid");
        writer.WriteString("encoding", "base64-lsb0");
        writer.WriteString("indexOrder", "row-major");
        writer.WriteString("rowDirection", "south-to-north");
        writer.WriteBase64String("excludedMask", excluded);
        writer.WriteBase64String("coveredMask", covered);
        writer.WriteStartArray("radarMasks");
        for (int i = 0; i < ids.Length; i++)
        {
            writer.WriteStartObject();
            writer.WriteString("radarId", ids[i]);
            writer.WriteBase64String("coveredMask", individual[i]);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static (byte[] Excluded, byte[] Covered, byte[][] Individual) BuildGridMasks(CoverageMap2D map, int radarCount, CancellationToken token)
    {
        int cellCount = checked(map.Columns * map.Rows);
        int byteCount = (int)(((long)cellCount + 7) / 8);
        var excluded = new byte[byteCount];
        var covered = new byte[byteCount];
        var individual = Enumerable.Range(0, radarCount).Select(_ => new byte[byteCount]).ToArray();
        for (int row = 0; row < map.Rows; row++)
        {
            for (int column = 0; column < map.Columns; column++)
            {
                int index = row * map.Columns + column;
                if (index % 256 == 0) token.ThrowIfCancellationRequested();

                // В каждом байте восемь соседних ячеек. Первая занимает младший бит.
                int byteIndex = index / 8;
                byte bit = (byte)(1 << (index % 8));
                var state = map.GetCellState(column, row);
                if (state == CoverageCellState2D.Excluded) excluded[byteIndex] |= bit;
                if (state == CoverageCellState2D.Covered) covered[byteIndex] |= bit;
                for (int radar = 0; radar < radarCount; radar++)
                {
                    if (map.IsCoveredByRadar(radar, column, row)) individual[radar][byteIndex] |= bit;
                }
            }
        }
        return (excluded, covered, individual);
    }
}

using System.Text.Json;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Serialization;

/// <summary>Экспорт битовых карт объёма в порядке X, Y, Z.</summary>
internal static class CoverageGridJson3D
{
    /// <summary>Упаковывает состояния ячеек и покрытия отдельных радаров в Base64.</summary>
    internal static void Write(Utf8JsonWriter writer, CoverageMap3D map, string[] ids, CancellationToken token)
    {
        int cells = checked(map.Columns * map.Rows * map.Layers);
        int bytes = (int)(((long)cells + 7) / 8);
        var excluded = new byte[bytes];
        var covered = new byte[bytes];
        var individual = new byte[ids.Length][];
        for (int radar = 0; radar < individual.Length; radar++)
            individual[radar] = new byte[bytes];
        for (int index = 0; index < cells; index++)
        {
            if (index % 256 == 0) token.ThrowIfCancellationRequested();
            int x = index % map.Columns;
            int y = index / map.Columns % map.Rows;
            int z = index / (map.Columns * map.Rows);
            int byteIndex = index / 8;
            byte bit = (byte)(1 << (index % 8));
            var state = map.GetCellState(x, y, z);
            if (state == CoverageCellState2D.Excluded) excluded[byteIndex] |= bit;
            if (state == CoverageCellState2D.Covered) covered[byteIndex] |= bit;
            for (int radar = 0; radar < ids.Length; radar++)
                if (map.IsCoveredByRadar(radar, x, y, z)) individual[radar][byteIndex] |= bit;
        }
        writer.WriteStartObject("coverageGrid");
        writer.WriteString("encoding", "base64-lsb0");
        writer.WriteString("indexOrder", "x-y-z");
        writer.WriteString("rowDirection", "south-to-north");
        writer.WriteString("layerDirection", "bottom-to-top");
        writer.WriteBase64String("excludedMask", excluded);
        writer.WriteBase64String("coveredMask", covered);
        writer.WriteStartArray("radarMasks");
        for (int radar = 0; radar < ids.Length; radar++)
        {
            writer.WriteStartObject();
            writer.WriteString("radarId", ids[radar]);
            writer.WriteBase64String("coveredMask", individual[radar]);
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}

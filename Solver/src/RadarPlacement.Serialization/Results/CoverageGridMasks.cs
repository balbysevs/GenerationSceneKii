using RadarPlacement.Core.Results;

namespace RadarPlacement.Serialization;

/// <summary>Общие и индивидуальные карты, упакованные по восемь ячеек на байт для экспорта в JSON.</summary>
internal readonly record struct CoverageGridMasks(byte[] Excluded, byte[] Covered, byte[][] ByRadar)
{
    /// <summary>Упаковывает состояния ячеек и покрытие каждого радара в битовые массивы по строкам сетки.</summary>
    internal static CoverageGridMasks FromMap(CoverageMap2D map, int radarCount, CancellationToken token)
    {
        int cellCount = checked(map.Columns * map.Rows);
        int byteCount = (int)(((long)cellCount + 7) / 8);
        var excluded = new byte[byteCount];
        var covered = new byte[byteCount];
        var individual = new byte[radarCount][];
        for (int radar = 0; radar < individual.Length; radar++)
            individual[radar] = new byte[byteCount];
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
        return new(excluded, covered, individual);
    }
}

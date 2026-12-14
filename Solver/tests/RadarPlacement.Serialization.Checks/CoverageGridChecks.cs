using System.Text.Json;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;
using static JsonFixtures;

internal static class CoverageGridChecks
{
    /// <summary>Сверяет биты экспортированных масок с общей и индивидуальными картами ядра, включая хвост последнего байта.</summary>
    internal static void CheckGridExport()
    {
        var source = Read();
        var result = Solve(source);
        using var document = JsonDocument.Parse(new ResultJsonWriter2D().Serialize(source, result, new() { IncludeCoverageGrid = true, WriteIndented = false }));
        var root = document.RootElement;
        var grid = root.GetProperty("solver").GetProperty("coverageGrid");
        Require(grid.GetProperty("encoding").GetString() == "base64-lsb0", "Неверная кодировка.");
        var excluded = grid.GetProperty("excludedMask").GetBytesFromBase64();
        var covered = grid.GetProperty("coveredMask").GetBytesFromBase64();
        var individual = grid.GetProperty("radarMasks").EnumerateArray().Select(r => r.GetProperty("coveredMask").GetBytesFromBase64()).ToArray();
        int total = result.Coverage.Columns * result.Coverage.Rows;
        Require(covered.Length == (total + 7) / 8, "Неверная длина маски.");
        for (int i = 0; i < covered.Length * 8; i++)
        {
            if (i >= total)
            {
                Require(!HasBit(excluded, i) && !HasBit(covered, i) && individual.All(m => !HasBit(m, i)), "Хвостовые биты должны быть нулевыми.");
                continue;
            }
            int x = i % result.Coverage.Columns, y = i / result.Coverage.Columns;
            var state = result.Coverage.GetCellState(x, y);
            Require(HasBit(excluded, i) == (state == CoverageCellState2D.Excluded) && HasBit(covered, i) == (state == CoverageCellState2D.Covered), "Повреждена общая карта.");
            for (int radar = 0; radar < individual.Length; radar++)
                Require(HasBit(individual[radar], i) == result.Coverage.IsCoveredByRadar(radar, x, y), "Повреждена карта радара.");
        }
        for (int radar = 0; radar < individual.Length; radar++)
            Require(grid.GetProperty("radarMasks")[radar].GetProperty("radarId").GetString() == root.GetProperty("radars")[radar].GetProperty("id").GetString(), "Перепутаны идентификаторы масок.");
    }

    /// <summary>Читает бит указанной ячейки из экспортированной маски, начиная с младшего бита.</summary>
    private static bool HasBit(byte[] mask, int index) => (mask[index / 8] & (1 << (index % 8))) != 0;

    /// <summary>Проверяет запись null в поле процента, когда наблюдаемых ячеек нет.</summary>
    internal static void CheckEmptyCoverage()
    {
        var source = Read();
        var settings = Settings() with { Discretization = Settings().Discretization with { CoverageStep = 20000 } };
        var result = Solve(source, settings);
        using var document = JsonDocument.Parse(new ResultJsonWriter2D().Serialize(source, result, new() { IncludeCoverageGrid = true }));
        Require(document.RootElement.GetProperty("solver").GetProperty("coverage").GetProperty("coveragePercent").ValueKind == JsonValueKind.Null,
            "Неопределённый процент должен быть null.");
    }
}

using System.Text.Json;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;
using static JsonFixtures;

internal static class SpatialOutputChecks
{
    /// <summary>Проверяет контракт результата, стоимость, исходные поля и связь со сценой.</summary>
    internal static void Result()
    {
        var reader = new SceneJsonReader3D();
        var node = SpatialJsonFixtures.Node();
        node["custom"] = "сохранить";
        var doc = reader.Parse(node.ToJsonString());
        var result = SpatialJsonFixtures.Solve(doc);
        var writer = new ResultJsonWriter3D();
        string json = writer.Serialize(doc, result, new() { IncludeCoverageGrid = true });
        using var parsed = JsonDocument.Parse(json);
        var root = parsed.RootElement;
        Require(root.GetProperty("custom").GetString() == "сохранить", "Потеряны исходные поля.");
        Require(root.GetProperty("objects").GetRawText().Length > 0 && root.GetProperty("radars").GetArrayLength() == 2, "Потеряны объекты.");
        var solver = root.GetProperty("solver");
        Require(solver.GetProperty("objective").GetString() == "coveredVolume3D", "Неверная целевая функция.");
        Require(solver.GetProperty("totalTowerCost").GetDecimal() == result.TotalTowerCost, "Неверная стоимость.");
        for (int i = 0; i < result.Radars.Count; i++)
        {
            var radar = root.GetProperty("radars")[i];
            Require(radar.GetProperty("position").GetProperty("z").GetDouble() == result.Radars[i].Position.Z, "Z потерян.");
            Require(radar.GetProperty("towerHeight").GetDouble() == result.Radars[i].TowerHeight, "Высота вышки потеряна.");
            Require(radar.GetProperty("objectId").GetString() == doc.KiiObjectId, "Ссылка на КИИ неверна.");
        }
        CheckMasks(solver.GetProperty("coverageGrid"), result);
        Throws<ArgumentException>(() => writer.Serialize(reader.Parse(node.ToJsonString()), result));
        Throws<RadarJsonException>(() => reader.Parse(json));
    }

    /// <summary>Сверяет все биты трёхмерных масок, включая нулевой хвост последнего байта.</summary>
    private static void CheckMasks(JsonElement grid, RadarPlacementResult3D result)
    {
        var map = result.Coverage;
        var excluded = grid.GetProperty("excludedMask").GetBytesFromBase64();
        var covered = grid.GetProperty("coveredMask").GetBytesFromBase64();
        var individual = grid.GetProperty("radarMasks").EnumerateArray().Select(m => m.GetProperty("coveredMask").GetBytesFromBase64()).ToArray();
        int count = map.Columns * map.Rows * map.Layers;
        Require(grid.GetProperty("indexOrder").GetString() == "x-y-z", "Неверный порядок осей.");
        Require(covered.Length == (count + 7) / 8, "Неверный размер маски.");
        for (int i = 0; i < covered.Length * 8; i++)
        {
            if (i >= count)
            {
                Require(!Bit(excluded, i) && !Bit(covered, i) && individual.All(m => !Bit(m, i)), "Ненулевой хвост.");
                continue;
            }
            int x = i % map.Columns;
            int y = i / map.Columns % map.Rows;
            int z = i / (map.Columns * map.Rows);
            Require(Bit(excluded, i) == (map.GetCellState(x, y, z) == CoverageCellState2D.Excluded), "Ошибка исключённой ячейки.");
            Require(Bit(covered, i) == (map.GetCellState(x, y, z) == CoverageCellState2D.Covered), "Ошибка общего покрытия.");
            for (int radar = 0; radar < individual.Length; radar++)
                Require(Bit(individual[radar], i) == map.IsCoveredByRadar(radar, x, y, z), "Ошибка маски радара.");
        }
    }

    /// <summary>Читает младшие биты экспортированного байта.</summary>
    private static bool Bit(byte[] bytes, int index) => (bytes[index / 8] & (1 << (index % 8))) != 0;
}

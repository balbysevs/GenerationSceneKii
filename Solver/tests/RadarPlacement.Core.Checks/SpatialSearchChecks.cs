using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using static CoreFixtures;

internal static class SpatialSearchChecks
{
    /// <summary>Сравнивает полный объёмный расчёт с перебором всех сочетаний на 30 малых сценах.</summary>
    internal static void Exhaustive()
    {
        var random = new Random(3091);
        for (int trial = 0; trial < 30; trial++)
        {
            var scene = new Scene3D(R(0, 0, 8, 8), new(R(1, 1, 3, 3), 0, 2),
                new[] { new Building3D(R(4, 1, 5, 4), 0, random.Next(1, 7)) }, upperElevation: 8);
            int count = 1 + trial % 3;
            var result = SpatialFixtures.Solve(scene, count, random.Next(2, 9));
            var map = result.Coverage;
            var masks = new ulong[result.CandidatePositions.Count][];
            int cells = map.Columns * map.Rows * map.Layers;
            for (int candidate = 0; candidate < masks.Length; candidate++)
            {
                masks[candidate] = new ulong[(cells + 63) / 64];
                for (int index = 0; index < cells; index++)
                {
                    var target = map.GetCellCenter(index % map.Columns, index / map.Columns % map.Rows,
                        index / (map.Columns * map.Rows));
                    if (Visibility3D.CanObserve(scene, result.CandidatePositions[candidate], target, result.RadarSettings.Radius))
                        masks[candidate][index / 64] |= 1UL << (index % 64);
                }
            }
            Require(result.Coverage.CoveredCellCount == ExhaustiveCoverage.BruteForce(masks, count),
                $"Нет глобального максимума в сцене {trial}.");
        }
    }

    /// <summary>Проверяет выбор ненулевой высоты, подсчёт цены и точное число установок.</summary>
    internal static void Towers()
    {
        var scene = new Scene3D(R(0, 0, 2, 2), new(R(.5, .5, 1.5, 1.5), 0, 1), upperElevation: 40);
        var result = SpatialFixtures.Solve(scene, 1, 5,
            new() { CandidateStep = 10, CoverageStep = 1 }, new() { TowerHeightStep = 10, VerticalCoverageStep = 1 });
        Require(result.Radars[0].TowerHeight > 0, "Поиск не использует высоту для увеличения объёма.");
        Require(result.TotalTowerCost == result.Radars.Sum(r => r.TowerCost), "Стоимость посчитана неверно.");
        var many = SpatialFixtures.Solve(count: 10);
        Require(many.Radars.Count == 10 && many.IsGloballyOptimalForDiscreteModel, "Количество установок нарушено.");
        Require(many.Radars.All(r => r.Position.Z == many.Scene.CriticalInfrastructure.RoofElevation + r.TowerHeight), "Высота отсчитана не от крыши.");
        // 33.2 - 3.2 в double чуть больше 30: допустимая вышка не должна отклоняться.
        var fractionalRoof = new Scene3D(R(0, 0, 2, 2), new(R(.5, .5, 1.5, 1.5), 0, 3.2), upperElevation: 40);
        var fractional = SpatialFixtures.Solve(fractionalRoof, 10);
        Require(fractional.Radars.Any(r => r.TowerHeight == 30) &&
            fractional.Radars.All(r => r.TowerHeight is >= 0 and <= 30), "Погрешность высоты вышки не обработана.");
    }
}

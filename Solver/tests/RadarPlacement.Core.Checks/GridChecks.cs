using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Results;
using static CoreFixtures;

internal static class GridChecks
{
    /// <summary>Проверяет размеры ячеек и центры сетки при смещении сцены и неполном шаге.</summary>
    internal static void CheckGridGeometry()
    {
        var scene = new Scene2D(R(-7, 13, 3, 20), R(-3, 15, -1, 17));
        var result = Solve(scene, 1, 100, coverageStep: 3);
        var map = result.Coverage;
        Require(map.Columns == 4 && map.Rows == 3, "Число строк/столбцов должно округляться вверх.");
        Near(map.CellWidth, 2.5);
        Near(map.CellHeight, 7.0 / 3);
        Near(map.CellArea * map.Columns * map.Rows, 70);
        Near(map.GetCellCenter(0, 0).X, -5.75);
        Near(map.GetCellCenter(0, 0).Y, 13 + 7.0 / 6);
        Throws<ArgumentOutOfRangeException>(() => map.GetCellCenter(-1, 0));
        Throws<ArgumentOutOfRangeException>(() => map.GetCellState(0, map.Rows));
        Throws<ArgumentOutOfRangeException>(() => map.IsCoveredByRadar(1, 0, 0));
    }

    /// <summary>Сверяет индивидуальные карты радаров с общим покрытием и подсчётом площади.</summary>
    internal static void CheckCoverageMap()
    {
        var scene = Example();
        var result = Solve(scene, 3, 5, 1);
        int observed = 0, covered = 0, individualSum = 0;
        for (int row = 0; row < result.Coverage.Rows; row++)
            for (int column = 0; column < result.Coverage.Columns; column++)
            {
                Point2D point = result.Coverage.GetCellCenter(column, row);
                bool free = scene.IsObservable(point);
                bool any = false;
                if (free) observed++;
                for (int radar = 0; radar < result.Radars.Count; radar++)
                {
                    bool visible = Visibility2D.CanObserve(scene, result.Radars[radar].Position, point, result.Radars[radar].Radius);
                    Require(result.Coverage.IsCoveredByRadar(radar, column, row) == visible, "Ошибка индивидуальной карты.");
                    if (visible) individualSum++;
                    any |= visible;
                }
                if (any) covered++;
                var expected = !free ? CoverageCellState2D.Excluded : any ? CoverageCellState2D.Covered : CoverageCellState2D.Uncovered;
                Require(result.Coverage.GetCellState(column, row) == expected, "Ошибка объединённой карты.");
            }
        Require(covered == result.Coverage.CoveredCellCount && observed == result.Coverage.ObservableCellCount, "Ошибка подсчёта ячеек.");
        Require(individualSum > covered, "Проверочная сцена должна содержать перекрытие покрытий.");
        Near(result.Coverage.CoveragePercent!.Value, 100.0 * covered / observed);
    }

    /// <summary>Проверяет установку требуемого числа радаров, когда различных позиций меньше.</summary>
    internal static void CheckRepeatedPositions()
    {
        var result = Solve(Example(), 10, 4, 100);
        Require(result.CandidatePositions.Count == 5 && result.Radars.Count == 10, "Должно быть 10 установок на пяти позициях.");
        Require(result.Radars.Select(r => r.Position).Distinct().Count() == 5, "Должны быть использованы все пять позиций.");
        Require(result.Coverage.CoveredCellCount == Solve(Example(), 5, 4, 100).Coverage.CoveredCellCount, "Дубли не увеличивают покрытие.");
    }

    /// <summary>Проверяет нулевую наблюдаемую площадь и неопределённый процент покрытия пустой выборки.</summary>
    internal static void CheckEmptyGrid()
    {
        var scene = new Scene2D(R(0, 0, 10, 10), R(4, 4, 6, 6));
        var result = Solve(scene, 3, 10, coverageStep: 100);
        Require(result.Coverage.ObservableCellCount == 0 && result.Coverage.CoveredCellCount == 0, "Единственный центр должен быть исключён.");
        Require(result.Coverage.CoveragePercent is null && result.Radars.Count == 3, "Неверный результат пустой сетки.");
    }
}

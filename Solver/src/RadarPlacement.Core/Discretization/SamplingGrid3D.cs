using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;

namespace RadarPlacement.Core.Discretization;

/// <summary>Равномерная объёмная сетка. Индекс возрастает по X, затем Y, затем Z.</summary>
internal sealed class SamplingGrid3D
{
    internal Scene3D Scene { get; }
    internal int Columns { get; }
    internal int Rows { get; }
    internal int Layers { get; }
    internal int CellCount { get; }
    internal ulong[] ObservableMask { get; }
    internal int ObservableCount { get; }
    internal int WordCount => ObservableMask.Length;
    internal double UpperElevation { get; }
    internal double CellWidth => Scene.Bounds.Width / Columns;
    internal double CellDepth => Scene.Bounds.Height / Rows;
    internal double CellHeight => (UpperElevation - Scene.GroundElevation) / Layers;
    internal double CellVolume => CellWidth * CellDepth * CellHeight;

    /// <summary>Ограничивает бесконечное небо пределом достижимости и проверяет ресурсы до выделения масок.</summary>
    internal SamplingGrid3D(Scene3D scene, DiscretizationSettings2D grid, SpatialSettings spatial,
        double radius, int candidates, int radars, CancellationToken token)
    {
        Scene = scene;
        // Выше самой высокой допустимой установки плюс радиус не видит ни один кандидат.
        // Отбрасываем только заведомо недостижимый воздух, не уменьшая максимум покрытия.
        UpperElevation = scene.UpperElevation ?? scene.CriticalInfrastructure.RoofElevation + SpatialSettings.MaximumTowerHeight + radius;
        double height = UpperElevation - scene.GroundElevation;
        if (!double.IsFinite(UpperElevation) || !double.IsFinite(height) || height <= 0)
            throw new ArgumentException("Расчётная высота выходит за диапазон double.");
        Columns = GridMath.Divisions(scene.Bounds.Width, grid.CoverageStep, grid.MaxGridCells);
        // Равное деление всей длины не оставляет узких крайних ячеек: каждый бит имеет
        // одинаковый вес (м³), поэтому максимизация числа битов максимизирует объём.
        Rows = GridMath.Divisions(scene.Bounds.Height, grid.CoverageStep, grid.MaxGridCells);
        Layers = GridMath.Divisions(height, spatial.VerticalCoverageStep, grid.MaxGridCells);
        long plane = (long)Columns * Rows;
        if (plane > grid.MaxGridCells || plane * Layers > grid.MaxGridCells)
            throw new DiscretizationLimitExceededException("Объёмная сетка превышает MaxGridCells. Увеличьте шаги покрытия.");
        CellCount = (int)(plane * Layers);
        int words = (int)(((long)CellCount + 63) / 64);
        GridMath.CheckMemoryLimit(grid, candidates, radars, words);
        GridMath.CheckPrecision(scene.Bounds.MinX, scene.Bounds.Width, Columns);
        GridMath.CheckPrecision(scene.Bounds.MinY, scene.Bounds.Height, Rows);
        GridMath.CheckPrecision(scene.GroundElevation, height, Layers);
        if (!double.IsFinite(CellVolume * CellCount) || CellVolume <= 0)
            throw new ArgumentException("Объём ячейки или сетки выходит за диапазон double.");
        ObservableMask = new ulong[words];
        ObservableCount = FillObservableMask(token);
    }

    /// <summary>Возвращает центр ячейки по сквозному индексу.</summary>
    internal Point3D GetCenter(int index)
    {
        int column = index % Columns;
        int row = index / Columns % Rows;
        int layer = index / (Columns * Rows);
        return new(Scene.Bounds.MinX + Scene.Bounds.Width * ((column + 0.5) / Columns),
            Scene.Bounds.MinY + Scene.Bounds.Height * ((row + 0.5) / Rows),
            Scene.GroundElevation + (UpperElevation - Scene.GroundElevation) * ((layer + 0.5) / Layers));
    }

    /// <summary>Проверяет маску свободного воздуха.</summary>
    internal bool IsObservable(int index) => (ObservableMask[index / 64] & (1UL << (index % 64))) != 0;

    /// <summary>Исключает объёмы зданий и подсчитывает доступные для наблюдения центры.</summary>
    private int FillObservableMask(CancellationToken token)
    {
        int count = 0;
        for (int cell = 0; cell < CellCount; cell++)
        {
            if (cell % 256 == 0) token.ThrowIfCancellationRequested();
            if (!Scene.IsObservable(GetCenter(cell))) continue;
            ObservableMask[cell / 64] |= 1UL << (cell % 64);
            count++;
        }
        return count;
    }
}

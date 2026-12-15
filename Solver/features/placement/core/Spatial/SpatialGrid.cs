using RadarPlacement.Core.Discretization;

namespace RadarPlacement.Core.Spatial;

internal sealed class SpatialGrid
{
    private readonly double _minX;
    private readonly double _minY;
    internal double Ground { get; }
    internal double UpperLimit { get; }
    internal int Columns { get; }
    internal int Rows { get; }
    internal int Layers { get; }
    internal int CellCount { get; }
    internal double CellWidth { get; }
    internal double CellLength { get; }
    internal double CellHeight { get; }
    internal double CellVolume => CellWidth * CellLength * CellHeight;
    internal int WordCount => Observable.Length;
    internal ulong[] Observable { get; }
    internal int ObservableCount { get; }

    internal SpatialGrid(SpatialScene scene, SpatialDiscretization settings, double radius,
        int candidates, int radarCount, CancellationToken token)
    {
        var horizontal = settings.Horizontal;
        _minX = scene.Bounds.MinX;
        _minY = scene.Bounds.MinY;
        Ground = scene.Ground;
        UpperLimit = scene.Ceiling ?? (scene.Roofs.Max(b => b.Roof) + SpatialRadar.MaximumTowerHeight + radius);
        double height = UpperLimit - Ground;
        Columns = GridMath.Divisions(scene.Bounds.Width, horizontal.CoverageStep, horizontal.MaxGridCells);
        Rows = GridMath.Divisions(scene.Bounds.Height, horizontal.CoverageStep, horizontal.MaxGridCells);
        Layers = GridMath.Divisions(height, settings.VerticalStep, horizontal.MaxGridCells);
        long plane = (long)Columns * Rows;
        if (plane > horizontal.MaxGridCells / Layers)
            throw new DiscretizationLimitExceededException($"Сетка {Columns} × {Rows} × {Layers} превышает лимит " +
                $"{horizontal.MaxGridCells:N0} ячеек. Увеличьте шаг сетки в плане или по высоте.");
        CellCount = (int)(plane * Layers);
        int words = (int)(((long)CellCount + 63) / 64);
        long bytes = (2L * candidates + Math.Min(radarCount, candidates) + 4) * words * sizeof(ulong);
        if (bytes > horizontal.MaxBitsetBytes)
            throw new DiscretizationLimitExceededException("3D-расчёт превышает лимит памяти. Увеличьте шаги дискретизации.");

        CellWidth = scene.Bounds.Width / Columns;
        CellLength = scene.Bounds.Height / Rows;
        CellHeight = height / Layers;
        CheckAxis(_minX, CellWidth, Columns);
        CheckAxis(_minY, CellLength, Rows);
        CheckAxis(Ground, CellHeight, Layers);
        if (!double.IsFinite(CellVolume * CellCount) || CellVolume <= 0)
            throw new ArgumentException("Размер ячеек выходит за пределы численной точности.");

        Observable = new ulong[words];
        int count = 0;
        for (int index = 0; index < CellCount; index++)
        {
            if ((index & 255) == 0) token.ThrowIfCancellationRequested();
            if (!scene.IsFree(GetCenter(index))) continue;
            Observable[index >> 6] |= 1UL << (index & 63);
            count++;
        }
        ObservableCount = count;
    }

    internal SpatialPoint GetCenter(int index) => new(
        _minX + CellWidth * (index % Columns + 0.5),
        _minY + CellLength * (index / Columns % Rows + 0.5),
        Ground + CellHeight * (index / Columns / Rows + 0.5));

    private static void CheckAxis(double start, double step, int divisions)
    {
        if (start + step / 2 <= start || start + step * (divisions - 0.5) >= start + step * divisions)
            throw new ArgumentException("Шаг ячейки слишком мал для точности координат сцены.");
    }
}

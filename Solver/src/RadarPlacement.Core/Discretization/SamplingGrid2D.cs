using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;

namespace RadarPlacement.Core.Discretization;

/// <summary>Внутренняя сетка; один бит соответствует одной ячейке, строка за строкой снизу вверх.</summary>
internal sealed class SamplingGrid2D
{
    internal Rectangle2D Bounds { get; }
    internal int Columns { get; }
    internal int Rows { get; }
    internal int CellCount { get; }
    internal int WordCount => ObservableMask.Length;
    internal double CellWidth => Bounds.Width / Columns;
    internal double CellHeight => Bounds.Height / Rows;
    internal double CellArea => Bounds.Area / CellCount;
    internal ulong[] ObservableMask { get; }
    internal int ObservableCount { get; }

    /// <summary>Делит сцену на равные ячейки, проверяет точность и память и отмечает наблюдаемые центры.</summary>
    internal SamplingGrid2D(Scene2D scene, DiscretizationSettings2D settings,
        int candidateCount, int radarCount, CancellationToken cancellationToken)
    {
        Bounds = scene.Bounds;
        Columns = GridMath.Divisions(Bounds.Width, settings.CoverageStep, settings.MaxGridCells);
        Rows = GridMath.Divisions(Bounds.Height, settings.CoverageStep, settings.MaxGridCells);
        long total = (long)Columns * Rows;
        if (total > settings.MaxGridCells)
            throw new DiscretizationLimitExceededException(
                $"Требуется {total} ячеек, лимит — {settings.MaxGridCells}. Увеличьте CoverageStep или лимит.");
        CellCount = (int)total;
        int words = (int)((total + 63) / 64);

        GridMath.CheckMemoryLimit(settings, candidateCount, radarCount, words);

        GridMath.CheckPrecision(Bounds.MinX, Bounds.Width, Columns);
        GridMath.CheckPrecision(Bounds.MinY, Bounds.Height, Rows);
        if (CellArea <= 0)
            throw new ArgumentException("Площадь ячейки слишком мала для double.");

        ObservableMask = new ulong[words];
        ObservableCount = FillObservableMask(scene, cancellationToken);
    }

    /// <summary>Возвращает координаты центра по сквозному индексу ячейки, начиная с нижней строки.</summary>
    internal Point2D GetCenter(int index) => new(
        Bounds.MinX + Bounds.Width * (((index % Columns) + 0.5) / Columns),
        Bounds.MinY + Bounds.Height * (((index / Columns) + 0.5) / Rows));

    /// <summary>Проверяет по маске сетки, лежит ли центр ячейки на свободной территории.</summary>
    internal bool IsObservable(int index) => (ObservableMask[index >> 6] & (1UL << (index & 63))) != 0;

    /// <summary>Отмечает центры вне зданий и возвращает число отмеченных ячеек.</summary>
    private int FillObservableMask(Scene2D scene, CancellationToken cancellationToken)
    {
        int observable = 0;
        for (int cell = 0; cell < CellCount; cell++)
        {
            if ((cell & 255) == 0) cancellationToken.ThrowIfCancellationRequested();
            if (!scene.IsObservable(GetCenter(cell))) continue;
            ObservableMask[cell >> 6] |= 1UL << (cell & 63);
            observable++;
        }
        return observable;
    }
}

using RadarPlacement.Core.Discretization;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;

namespace RadarPlacement.Core.Optimization;

/// <summary>Для каждой позиции отмечает ячейки, видимые в пределах радиуса радара.</summary>
internal static class VisibilityMasks2D
{
    /// <summary>Строит для каждой позиции битовую маску видимых центров и сообщает о ходе расчёта.</summary>
    internal static ulong[][] Compute(Scene2D scene, IReadOnlyList<Point2D> candidates, SamplingGrid2D grid,
        double radius, IProgress<SolverProgress2D>? progress, CancellationToken cancellationToken)
    {
        // Один кандидат — одна битовая маска. Бит установлен только для свободной,
        // находящейся в радиусе и не закрытой помехами контрольной точки.
        var masks = new ulong[candidates.Count][];
        progress?.Report(new(SolverPhase2D.ComputingVisibility, 0, candidates.Count, 0, 0));
        int reportEvery = Math.Max(1, candidates.Count / 100);
        for (int candidate = 0; candidate < candidates.Count; candidate++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var mask = new ulong[grid.WordCount];
            for (int cell = 0; cell < grid.CellCount; cell++)
            {
                if ((cell & 255) == 0) cancellationToken.ThrowIfCancellationRequested();
                if (grid.IsObservable(cell) && Visibility2D.IsVisibleUnchecked(scene,
                        candidates[candidate], grid.GetCenter(cell), radius))
                    mask[cell >> 6] |= 1UL << (cell & 63);
            }
            masks[candidate] = mask;
            if ((candidate + 1) % reportEvery == 0 || candidate == candidates.Count - 1)
                progress?.Report(new(SolverPhase2D.ComputingVisibility, candidate + 1, candidates.Count, 0, 0));
        }

        return masks;
    }
}

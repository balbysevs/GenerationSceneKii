using RadarPlacement.Core.Discretization;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;

namespace RadarPlacement.Core.Optimization;

/// <summary>Битовые маски видимости центров объёмной сетки для всех вариантов установки.</summary>
internal static class VisibilityMasks3D
{
    /// <summary>Проверяет сферическую дальность и луч до свободных центров с прогрессом и отменой.</summary>
    internal static ulong[][] Compute(Scene3D scene, IReadOnlyList<Point3D> candidates, SamplingGrid3D grid,
        double radius, IProgress<SolverProgress2D>? progress, CancellationToken token)
    {
        var masks = new ulong[candidates.Count][];
        progress?.Report(new(SolverPhase2D.ComputingVisibility, 0, candidates.Count, 0, 0));
        int reportEvery = Math.Max(1, candidates.Count / 100);
        for (int candidate = 0; candidate < candidates.Count; candidate++)
        {
            token.ThrowIfCancellationRequested();
            var mask = new ulong[grid.WordCount];
            for (int cell = 0; cell < grid.CellCount; cell++)
            {
                if (cell % 256 == 0) token.ThrowIfCancellationRequested();
                if (grid.IsObservable(cell) &&
                    Visibility3D.IsVisibleUnchecked(scene, candidates[candidate], grid.GetCenter(cell), radius))
                    mask[cell / 64] |= 1UL << (cell % 64);
            }
            masks[candidate] = mask;
            if ((candidate + 1) % reportEvery == 0 || candidate == candidates.Count - 1)
                progress?.Report(new(SolverPhase2D.ComputingVisibility, candidate + 1, candidates.Count, 0, 0));
        }
        return masks;
    }
}

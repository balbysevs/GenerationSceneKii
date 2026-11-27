using static RadarPlacement.Core.Optimization.CoverageMask;

namespace RadarPlacement.Core.Optimization;

/// <summary>Подбирает начальную расстановку для точного поиска, добавляя позицию с наибольшим приростом.</summary>
internal static class GreedyCoverage
{
    /// <summary>
    /// Заполняет массив выбранных позиций и возвращает число покрытых ячеек.
    /// Для объединения масок использует пустой рабочий буфер, выделенный поиском.
    /// </summary>
    internal static int FillSelection(CoverageCandidates candidates, int[] selection, ulong[] union,
        CancellationToken cancellationToken)
    {
        var used = new bool[candidates.Count];
        int coveredCount = 0;
        for (int slot = 0; slot < selection.Length; slot++)
        {
            int best = -1;
            int largestGain = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (used[i]) continue;
                int gain = CountNew(candidates[i], union);
                if (gain <= largestGain) continue;
                best = i;
                largestGain = gain;
            }
            used[best] = true;
            selection[slot] = best;
            coveredCount += largestGain;
            UnionInto(union, candidates[best], union);
        }
        return coveredCount;
    }
}

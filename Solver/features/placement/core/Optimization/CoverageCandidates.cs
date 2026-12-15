using static RadarPlacement.Core.Optimization.CoverageMask;

namespace RadarPlacement.Core.Optimization;

/// <summary>Упорядочивает позиции по покрытию и оценивает возможный прирост оставшейся ветви.</summary>
internal sealed class CoverageCandidates
{
    private readonly ulong[][] _masks;
    private readonly int[] _originalIndices;
    private readonly ulong[][] _suffixUnion;
    private readonly CancellationToken _cancellationToken;

    internal CoverageCandidates(ulong[][] masks, CancellationToken cancellationToken)
    {
        _cancellationToken = cancellationToken;
        _originalIndices = SortByCoverage(masks, cancellationToken);
        _masks = _originalIndices.Select(i => masks[i]).ToArray();
        _suffixUnion = BuildSuffixUnions();
    }

    internal int Count => _masks.Length;
    internal ulong[] this[int index] => _masks[index];
    internal int OriginalIndex(int index) => _originalIndices[index];

    private static int[] SortByCoverage(ulong[][] masks, CancellationToken cancellationToken)
    {
        var counts = new int[masks.Length];
        for (int i = 0; i < masks.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            counts[i] = CoverageMask.Count(masks[i]);
        }

        // При равном покрытии сохраняем исходный порядок для воспроизводимости.
        return Enumerable.Range(0, masks.Length)
            .OrderByDescending(i => counts[i]).ThenBy(i => i).ToArray();
    }

    private ulong[][] BuildSuffixUnions()
    {
        // suffix[i] — всё, что могут покрыть кандидаты начиная с i.
        var suffix = new ulong[_masks.Length + 1][];
        suffix[^1] = new ulong[_masks[0].Length];
        for (int i = _masks.Length - 1; i >= 0; i--)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            suffix[i] = new ulong[_masks[0].Length];
            UnionInto(suffix[i + 1], _masks[i], suffix[i]);
        }
        return suffix;
    }

    /// <summary>
    /// Проверяет, допускают ли верхние оценки улучшение рекорда. Параметр gainToBeat
    /// равен разнице между лучшим найденным покрытием и покрытием текущей ветви.
    /// </summary>
    internal bool CanImprove(int start, int slots, ulong[] union, int gainToBeat)
    {
        // Даже все оставшиеся кандидаты вместе должны улучшать найденный результат.
        int upperByUnion = CountNew(_suffixUnion[start], union);
        if (upperByUnion <= gainToBeat) return false;

        return SumLargestGains(start, slots, union) > gainToBeat;
    }

    private long SumLargestGains(int start, int slots, ulong[] union)
    {
        // Берём slots наибольших добавок к текущему покрытию. Их пересечения
        // учитываются несколько раз, поэтому сумма безопасно завышает оценку.
        Span<int> largestGains = stackalloc int[slots];
        largestGains.Clear();
        for (int i = start; i < _masks.Length; i++)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            int gain = CountNew(_masks[i], union);
            for (int j = 0; j < slots; j++)
            {
                if (gain <= largestGains[j]) continue;
                int displaced = largestGains[j];
                largestGains[j] = gain;
                gain = displaced;
            }
        }

        long sum = 0;
        foreach (int gain in largestGains) sum += gain;
        return sum;
    }
}

using static RadarPlacement.Core.Optimization.CoverageMask;

namespace RadarPlacement.Core.Optimization;

/// <summary>Упорядочивает позиции по покрытию и оценивает возможный прирост оставшейся ветви.</summary>
internal sealed class CoverageCandidates
{
    private readonly ulong[][] _masks;
    private readonly int[] _originalIndices;
    private readonly ulong[][] _suffixUnion;
    private readonly CancellationToken _cancellationToken;

    /// <summary>Сортирует позиции по покрытию и заранее строит объединения масок для оценки ветвей.</summary>
    internal CoverageCandidates(ulong[][] masks, CancellationToken cancellationToken)
    {
        _cancellationToken = cancellationToken;
        _originalIndices = SortByCoverage(masks, cancellationToken);
        _masks = new ulong[masks.Length][];
        for (int i = 0; i < _originalIndices.Length; i++)
            _masks[i] = masks[_originalIndices[i]];
        _suffixUnion = BuildSuffixUnions();
    }

    internal int Count => _masks.Length;
    internal ulong[] this[int index] => _masks[index];

    /// <summary>Переводит индекс из порядка поиска в исходную нумерацию позиций.</summary>
    internal int OriginalIndex(int index) => _originalIndices[index];

    /// <summary>Возвращает индексы по убыванию числа видимых ячеек, сохраняя исходный порядок при равенстве.</summary>
    private static int[] SortByCoverage(ulong[][] masks, CancellationToken cancellationToken)
    {
        var counts = new int[masks.Length];
        var indices = new int[masks.Length];
        for (int i = 0; i < masks.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            counts[i] = CoverageMask.Count(masks[i]);
            indices[i] = i;
        }

        // При равном покрытии сохраняем исходный порядок для воспроизводимости.
        Array.Sort(indices, (first, second) =>
        {
            int byCoverage = counts[second].CompareTo(counts[first]);
            if (byCoverage != 0)
                return byCoverage;
            return first.CompareTo(second);
        });
        return indices;
    }

    /// <summary>Строит для каждой позиции объединение покрытий от неё до конца отсортированного списка.</summary>
    private ulong[][] BuildSuffixUnions()
    {
        // suffix[i] — всё, что могут покрыть кандидаты начиная с i.
        var suffix = new ulong[_masks.Length + 1][];
        suffix[_masks.Length] = new ulong[_masks[0].Length];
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

    /// <summary>Суммирует наибольшие приросты для свободных мест, получая верхнюю оценку дополнительного покрытия.</summary>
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

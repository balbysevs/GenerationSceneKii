using static RadarPlacement.Core.Optimization.CoverageMask;

namespace RadarPlacement.Core.Optimization;

/// <summary>
/// Точное решение конечной задачи максимального покрытия методом ветвей и границ.
/// Кандидат — битовая маска видимых ячеек. Объединение масок — побитовое ИЛИ.
/// Благодаря одинаковой площади ячеек максимизация числа единиц равносильна максимизации площади.
/// </summary>
internal sealed class MaximumCoverageSearch
{
    private readonly CoverageCandidates _candidates;
    private readonly ulong[][] _workingUnion;
    private readonly int _selectionSize;
    private readonly int _observableCount;
    private readonly CancellationToken _cancellationToken;
    private readonly Action<long, int>? _report;
    private readonly int[] _currentSelection;
    private readonly int[] _bestSelection;
    private int _bestCount;
    private long _visited;
    private long _pruned;

    /// <summary>Готовит порядок кандидатов и рабочие буферы для выбора заданного числа позиций.</summary>
    internal MaximumCoverageSearch(ulong[][] masks, int selectionSize, int observableCount,
        CancellationToken cancellationToken, Action<long, int>? report = null)
    {
        _cancellationToken = cancellationToken;
        cancellationToken.ThrowIfCancellationRequested();
        _selectionSize = selectionSize;
        _observableCount = observableCount;
        _report = report;

        _candidates = new CoverageCandidates(masks, cancellationToken);
        _currentSelection = new int[selectionSize];
        _bestSelection = new int[selectionSize];
        int words = masks[0].Length;
        _workingUnion = new ulong[selectionSize + 1][];
        for (int depth = 0; depth < _workingUnion.Length; depth++)
            _workingUnion[depth] = new ulong[words];
    }

    /// <summary>Находит максимум дискретного покрытия и возвращает исходные индексы позиций и статистику поиска.</summary>
    internal SearchResult Run()
    {
        _bestCount = GreedyCoverage.FillSelection(_candidates, _bestSelection, _workingUnion[0], _cancellationToken);
        _report?.Invoke(0, _bestCount);
        _cancellationToken.ThrowIfCancellationRequested();

        // Полное покрытие уже доказывает оптимальность жадного решения.
        if (_bestCount < _observableCount)
        {
            Array.Clear(_workingUnion[0]);
            Search(start: 0, depth: 0, coveredCount: 0);
        }
        _cancellationToken.ThrowIfCancellationRequested();
        var originalIndices = new int[_bestSelection.Length];
        for (int i = 0; i < _bestSelection.Length; i++)
            originalIndices[i] = _candidates.OriginalIndex(_bestSelection[i]);
        Array.Sort(originalIndices);
        return new SearchResult(originalIndices, _bestCount, _visited, _pruned);
    }

    /// <summary>Перебирает продолжения текущей расстановки и отсекает ветвь, если её верхняя оценка не превышает рекорд.</summary>
    private void Search(int start, int depth, int coveredCount)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        _visited++;
        if (_visited % 1024 == 0) _report?.Invoke(_visited, _bestCount);
        if (depth == _selectionSize)
        {
            UpdateBestSelection(coveredCount);
            return;
        }

        int slots = _selectionSize - depth;
        var union = _workingUnion[depth];
        if (!_candidates.CanImprove(start, slots, union, _bestCount - coveredCount))
        {
            _pruned++;
            return;
        }

        // Возрастающие индексы перечисляют каждое сочетание ровно один раз.
        // Последняя допустимая первая позиция оставляет достаточно кандидатов для остальных слотов.
        for (int i = start; i <= _candidates.Count - slots; i++)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            if (_bestCount == _observableCount) return;
            _currentSelection[depth] = i;
            var nextUnion = _workingUnion[depth + 1];
            UnionInto(union, _candidates[i], nextUnion);
            int nextCount = coveredCount + CountNew(_candidates[i], union);
            Search(i + 1, depth + 1, nextCount);
        }
    }

    /// <summary>Сохраняет полностью выбранную расстановку и сообщает о прогрессе, когда покрытие превосходит рекорд.</summary>
    private void UpdateBestSelection(int coveredCount)
    {
        if (coveredCount <= _bestCount) return;
        _bestCount = coveredCount;
        Array.Copy(_currentSelection, _bestSelection, _selectionSize);
        _report?.Invoke(_visited, _bestCount);
    }
}

/// <summary>Выбранные исходные индексы, число покрытых ячеек и счётчики обхода дерева поиска.</summary>
internal sealed record SearchResult(int[] Indices, int CoveredCount, long VisitedNodes, long PrunedNodes);

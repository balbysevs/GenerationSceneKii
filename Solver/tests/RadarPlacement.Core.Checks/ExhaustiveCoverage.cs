internal static class ExhaustiveCoverage
{
    /// <summary>Находит эталонный максимум покрытия полным перебором сочетаний позиций.</summary>
    internal static int BruteForce(ulong[][] masks, int count) =>
        BestCompletion(masks, new int[count], start: 0, depth: 0);

    /// <summary>Достраивает текущее сочетание и возвращает лучшее покрытие среди его продолжений.</summary>
    private static int BestCompletion(ulong[][] masks, int[] selected, int start, int depth)
    {
        if (depth == selected.Length) return UnionSize(masks, selected);

        int best = 0;
        int remaining = selected.Length - depth;
        for (int candidate = start; candidate <= masks.Length - remaining; candidate++)
        {
            selected[depth] = candidate;
            int covered = BestCompletion(masks, selected, candidate + 1, depth + 1);
            best = Math.Max(best, covered);
        }
        return best;
    }

    /// <summary>Считает различные ячейки, покрытые хотя бы одной из выбранных масок.</summary>
    internal static int UnionSize(ulong[][] masks, int[] indices)
    {
        var cells = new HashSet<int>();
        foreach (int index in indices)
            for (int word = 0; word < masks[index].Length; word++)
                for (int bit = 0; bit < 64; bit++)
                    if ((masks[index][word] & (1UL << bit)) != 0) cells.Add(word * 64 + bit);
        return cells.Count;
    }
}

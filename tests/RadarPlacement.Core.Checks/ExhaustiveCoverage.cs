internal static class ExhaustiveCoverage
{
    // Эталон намеренно не использует оптимизатор, его оценки, PopCount или объединение ulong.
    // Он перебирает все сочетания, собирая номера видимых ячеек в обычный HashSet<int>.
    internal static int BruteForce(ulong[][] masks, int count)
    {
        int best = 0;
        var selected = new int[count];
        void Enumerate(int start, int depth)
        {
            if (depth == count)
            {
                best = Math.Max(best, UnionSize(masks, selected));
                return;
            }
            for (int i = start; i <= masks.Length - (count - depth); i++)
            {
                selected[depth] = i;
                Enumerate(i + 1, depth + 1);
            }
        }
        Enumerate(0, 0);
        return best;
    }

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

using System.Numerics;

namespace RadarPlacement.Core.Optimization;

/// <summary>Битовые операции над покрытиями: один установленный бит — одна видимая ячейка.</summary>
internal static class CoverageMask
{
    internal static int Count(ulong[] mask)
    {
        int count = 0;
        foreach (ulong word in mask) count += BitOperations.PopCount(word);
        return count;
    }

    internal static int CountNew(ulong[] candidate, ulong[] current)
    {
        int count = 0;
        for (int i = 0; i < candidate.Length; i++)
            count += BitOperations.PopCount(candidate[i] & ~current[i]);
        return count;
    }

    // Допускается запись в один из входных массивов: поиск переиспользует буферы.
    internal static void UnionInto(ulong[] first, ulong[] second, ulong[] destination)
    {
        for (int i = 0; i < first.Length; i++) destination[i] = first[i] | second[i];
    }
}

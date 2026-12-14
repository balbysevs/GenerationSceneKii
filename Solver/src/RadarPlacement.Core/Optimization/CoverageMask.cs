using System.Numerics;

namespace RadarPlacement.Core.Optimization;

/// <summary>Битовые операции над покрытиями: один установленный бит — одна видимая ячейка.</summary>
internal static class CoverageMask
{
    /// <summary>Считает установленные биты, по одному на каждую покрытую ячейку.</summary>
    internal static int Count(ulong[] mask)
    {
        int count = 0;
        foreach (ulong word in mask) count += BitOperations.PopCount(word);
        return count;
    }

    /// <summary>Считает ячейки кандидата, которые ещё отсутствуют в текущем покрытии.</summary>
    internal static int CountNew(ulong[] candidate, ulong[] current)
    {
        int count = 0;
        for (int i = 0; i < candidate.Length; i++)
            count += BitOperations.PopCount(candidate[i] & ~current[i]);
        return count;
    }

    /// <summary>Записывает объединение двух покрытий в указанный буфер, в том числе поверх входной маски.</summary>
    internal static void UnionInto(ulong[] first, ulong[] second, ulong[] destination)
    {
        for (int i = 0; i < first.Length; i++) destination[i] = first[i] | second[i];
    }
}

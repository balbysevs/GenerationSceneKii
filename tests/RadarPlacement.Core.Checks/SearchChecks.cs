using RadarPlacement.Core.Optimization;
using static CoreFixtures;
using static ExhaustiveCoverage;

internal static class SearchChecks
{
    internal static void CheckGreedyCounterexample()
    {
        // A покрывает 5 точек, B и C — по 4. Жадно выбирается A, затем C: всего 7.
        // Глобальное решение B+C покрывает 8. Ещё две точки недостижимы вообще.
        ulong[][] masks = [[0b00011111], [0b00100111], [0b11011000]];
        var result = new MaximumCoverageSearch(masks, 2, 10, default).Run();
        Require(result.CoveredCount == 8 && result.Indices.SequenceEqual(new[] { 1, 2 }), "Не найден глобальный максимум B+C.");
        Require(result.VisitedNodes > 0, "Контрпример должен потребовать точного поиска.");
    }

    internal static void CheckRandomSearch()
    {
        var random = new Random(81371);
        for (int trial = 0; trial < 200; trial++)
        {
            int cells = random.Next(1, 91); // Часть случаев пересекает границу машинного слова в 64 бита.
            int candidates = random.Next(5, 11);
            int count = random.Next(1, 5);
            var masks = new ulong[candidates][];
            for (int i = 0; i < candidates; i++)
            {
                masks[i] = new ulong[(cells + 63) / 64];
                for (int cell = 0; cell < cells; cell++)
                    if (random.Next(4) == 0) masks[i][cell / 64] |= 1UL << (cell % 64);
            }
            var result = new MaximumCoverageSearch(masks, count, cells, default).Run();
            int expected = BruteForce(masks, count);
            Require(result.CoveredCount == expected, $"Задача {trial}: ожидалось {expected}, получено {result.CoveredCount}.");
            Require(result.Indices.Length == count && result.Indices.Distinct().Count() == count, "Неверное количество разных кандидатов.");
            Require(UnionSize(masks, result.Indices) == expected, "Выбранные индексы не соответствуют значению цели.");
        }
    }

    internal static void CheckDegenerateMasks()
    {
        ulong[][] masks = [[0], [3], [3], [0], [4]];
        for (int count = 1; count <= masks.Length; count++)
            Require(new MaximumCoverageSearch(masks, count, 8, default).Run().CoveredCount == BruteForce(masks, count),
                "Ошибка при одинаковых/пустых покрытиях.");
        Require(new MaximumCoverageSearch([[0]], 1, 0, default).Run().Indices.Single() == 0, "Единственный пустой кандидат.");
    }
}

using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Discretization;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Core.Optimization;
using RadarPlacement.Core.Results;

namespace RadarPlacement.Core;

/// <summary>
/// Основная точка входа ядра: подготовка конечной модели, расчёт видимости и точная оптимизация.
/// Не читает файлы, не печатает в консоль, не использует Avalonia.
/// Экземпляр не хранит состояние расчёта; независимые вызовы могут выполняться параллельно.
/// </summary>
public sealed class RadarPlacementSolver2D : IRadarPlacementSolver2D
{
    /// <summary>
    /// Находит глобальный максимум числа покрытых ячеек среди сгенерированных позиций.
    /// Каждая ячейка имеет одинаковую площадь, поэтому это также максимум дискретной площади.
    /// Область КИИ не наблюдается, но КИИ не перекрывает видимость остальной сцены.
    /// </summary>
    /// <param name="scene">Проверенная неизменяемая сцена с крышами КИИ.</param>
    /// <param name="radarSettings">Число радаров и общий радиус.</param>
    /// <param name="discretization">Шаги и лимиты; null использует значения по умолчанию.</param>
    /// <param name="progress">Необязательный получатель стадий и промежуточных показателей.</param>
    /// <param name="cancellationToken">Отмена прекращает расчёт исключением, без выдачи неоптимального результата.</param>
    /// <returns>Ровно заданное число установок и карта покрытия с доказанным дискретным максимумом.</returns>
    /// <exception cref="OperationCanceledException">Получен запрос отмены.</exception>
    /// <exception cref="DiscretizationLimitExceededException">Модель превышает заданные лимиты ресурсов.</exception>
    /// <remarks>
    /// Метод синхронный и вычислительно тяжёлый. Оконное приложение должно запускать его
    /// через Task.Run, передавая CancellationToken и при необходимости Progress&lt;SolverProgress2D&gt;.
    /// В худшем случае рассматриваются C(M, K) сочетаний: точный поиск может быть долгим.
    /// </remarks>
    public RadarPlacementResult2D Solve(Scene2D scene, RadarSettings2D radarSettings,
        DiscretizationSettings2D? discretization = null, IProgress<SolverProgress2D>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(radarSettings);
        radarSettings.Validate();
        DiscretizationSettings2D settings = discretization ?? new DiscretizationSettings2D();
        settings.Validate();
        cancellationToken.ThrowIfCancellationRequested();

        var positions = CandidatePositionGenerator2D.GenerateAll(scene.Roofs,
            settings.CandidateStep, settings.MaxCandidatePositions);
        IReadOnlyList<Point2D> candidates = positions.Select(p => p.Point).ToArray();
        var owners = positions.Select(p => p.Roof).ToArray();
        progress?.Report(new SolverProgress2D(SolverPhase2D.PreparingGrid, 0, candidates.Count, 0, 0));
        var grid = new SamplingGrid2D(scene, settings, candidates.Count, radarSettings.RadarCount, cancellationToken);

        ulong[][] masks = VisibilityMasks2D.Compute(scene, candidates, grid, radarSettings.Radius, progress, cancellationToken);

        // Повторение позиции не добавляет покрытия. Поэтому достаточно оптимизировать
        // min(K, M) различных кандидатов. При K > M затем добавим совпадающие установки;
        // это сохраняет максимум и выполняет требование о точном количестве радаров.
        int distinctCount = Math.Min(radarSettings.RadarCount, candidates.Count);
        var search = new MaximumCoverageSearch(masks, distinctCount, grid.ObservableCount,
            cancellationToken, (visited, best) => progress?.Report(
                new SolverProgress2D(SolverPhase2D.Searching, candidates.Count, candidates.Count, visited, best)));
        SearchResult searchResult = search.Run();

        RadarPlacementResult2D result = CreateResult(scene, radarSettings, settings, candidates, owners, grid, masks, searchResult);
        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(new SolverProgress2D(SolverPhase2D.Completed, candidates.Count, candidates.Count,
            searchResult.VisitedNodes, searchResult.CoveredCount));
        return result;
    }

    /// <summary>Собирает установки и карты покрытия по выбранным индексам, повторяя позиции при нехватке кандидатов.</summary>
    private static RadarPlacementResult2D CreateResult(Scene2D scene, RadarSettings2D radarSettings,
        DiscretizationSettings2D settings, IReadOnlyList<Point2D> candidates, IReadOnlyList<int> owners, SamplingGrid2D grid,
        ulong[][] masks, SearchResult search)
    {
        var radars = new PlacedRadar2D[radarSettings.RadarCount];
        var selectedMasks = new ulong[radars.Length][];
        var combined = new ulong[grid.WordCount];

        for (int i = 0; i < radars.Length; i++)
        {
            int candidate = search.Indices[i % search.Indices.Length];
            radars[i] = new PlacedRadar2D(candidates[candidate], radarSettings.Radius) { RoofIndex = owners[candidate] };
            selectedMasks[i] = masks[candidate];
            CoverageMask.UnionInto(combined, masks[candidate], combined);
        }

        var coverage = new CoverageMap2D(grid, combined, selectedMasks, search.CoveredCount);

        return new RadarPlacementResult2D(scene, radarSettings, settings, radars, candidates,
            coverage, search.VisitedNodes, search.PrunedNodes);
    }
}

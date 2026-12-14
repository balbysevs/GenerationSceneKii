using System.Text.Json;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>
/// Экспортирует исходную сцену с дополнительными полями radars и solver.
/// Сохраняет все исходные поля и объекты, включая неизвестные метаданные.
/// Версия схемы генератора не меняется; версия нашего расширения находится в solver.schemaVersion.
/// </summary>
public sealed class ResultJsonWriter2D
{
    /// <summary>
    /// Формирует JSON результата. Результат должен быть получен вызовом Solve для того же
    /// экземпляра source.Scene: это предотвращает ошибочное соединение геометрии одной сцены
    /// с идентификаторами и метаданными другой. Карты покрытия добавляются по настройке options.
    /// </summary>
    public string Serialize(SceneDocument2D source, RadarPlacementResult2D result,
        ResultJsonOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(result);
        if (!ReferenceEquals(source.Scene, result.Scene))
            throw new ArgumentException("Результат должен быть рассчитан для source.Scene этого документа.", nameof(result));
        var settings = new SolverSettings2D { Radars = result.RadarSettings, Discretization = result.Discretization };
        SolverSettingsJson.Validate(settings);
        var actual = options ?? new();
        cancellationToken.ThrowIfCancellationRequested();
        string[] radarIds = RadarArrayJson.CreateIds(source, result.Radars.Count);
        return JsonOutput.Serialize(writer =>
        {
            writer.WriteStartObject();
            foreach (var property in source.OriginalJson.EnumerateObject()) property.WriteTo(writer);
            RadarArrayJson.Write(writer, source.KiiObjectId, radarIds, result);
            WriteSolver(writer, result, settings, radarIds, actual.IncludeCoverageGrid, cancellationToken);
            writer.WriteEndObject();
            cancellationToken.ThrowIfCancellationRequested();
        }, actual.WriteIndented);
    }

    /// <summary>Сохраняет результат в UTF-8-файл. Существующие файлы по умолчанию не заменяются.</summary>
    public void Save(SceneDocument2D source, RadarPlacementResult2D result, string path,
        ResultJsonOptions? options = null, bool overwrite = false) =>
        SaveAsync(source, result, path, options, overwrite).GetAwaiter().GetResult();

    /// <summary>Сохраняет полностью сформированный результат через временный файл, с поддержкой отмены.</summary>
    public Task SaveAsync(SceneDocument2D source, RadarPlacementResult2D result, string path,
        ResultJsonOptions? options = null, bool overwrite = false, CancellationToken cancellationToken = default) =>
        JsonFiles.WriteAsync(path, Serialize(source, result, options, cancellationToken), overwrite, cancellationToken);

    /// <summary>Записывает параметры решателя, статистику поиска, показатели покрытия и запрошенную карту ячеек.</summary>
    private static void WriteSolver(Utf8JsonWriter writer, RadarPlacementResult2D result, SolverSettings2D settings,
        string[] radarIds, bool includeCoverageGrid, CancellationToken cancellationToken)
    {
        writer.WriteStartObject("solver");
        writer.WriteString("schemaVersion", "1.0");
        writer.WriteString("algorithm", "branchAndBound");
        writer.WriteString("objective", "coveredArea2D");
        writer.WriteString("coverageModel", "uniformCellCenters");
        writer.WriteBoolean("globallyOptimalForDiscreteModel", result.IsGloballyOptimalForDiscreteModel);
        writer.WriteBoolean("kiiBlocksVisibility", false);
        writer.WriteBoolean("obstaclesBlockVisibility", true);
        writer.WriteBoolean("obstacleBoundaryBlocksVisibility", true);
        writer.WriteBoolean("coLocatedRadarsAllowed", true);
        writer.WritePropertyName("settings");
        SolverSettingsJson.Write(writer, settings);
        writer.WriteStartObject("search");
        writer.WriteNumber("candidateCount", result.CandidatePositions.Count);
        writer.WriteNumber("visitedNodes", result.VisitedSearchNodes);
        writer.WriteNumber("prunedNodes", result.PrunedSearchNodes);
        writer.WriteEndObject();
        CoverageJson.WriteMetrics(writer, result.Coverage);
        if (includeCoverageGrid) CoverageJson.WriteGrid(writer, result.Coverage, radarIds, cancellationToken);
        writer.WriteEndObject();
    }
}

using System.Text.Json;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Добавляет к исходной 3D-сцене радары, объёмное покрытие и стоимость вышек.</summary>
public sealed class ResultJsonWriter3D
{
    /// <summary>Экспортирует результат только для того экземпляра сцены, из которого он был получен.</summary>
    public string Serialize(SceneDocument3D source, RadarPlacementResult3D result,
        ResultJsonOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(result);
        bool overrideCeiling = source.Scene.UpperElevation is not null && result.Scene.UpperElevation is null &&
            ReferenceEquals(source.Scene.WithOpenSky(), result.Scene);
        if (!ReferenceEquals(source.Scene, result.Scene) && !overrideCeiling)
            throw new ArgumentException("Результат относится к другой сцене.");
        var settings = new SolverSettings2D
        { Radars = result.RadarSettings, Discretization = result.Discretization, Spatial = result.Spatial, OpenSky = overrideCeiling };
        SolverSettingsJson.Validate(settings);
        var actual = options ?? new();
        cancellationToken.ThrowIfCancellationRequested();
        string[] ids = RadarArrayJson.CreateIds(source.OriginalJson, result.Radars.Count);
        return JsonOutput.Serialize(writer =>
        {
            writer.WriteStartObject();
            foreach (var property in source.OriginalJson.EnumerateObject()) property.WriteTo(writer);
            RadarArrayJson3D.Write(writer, source.KiiObjectId, ids, result);
            WriteSolver(writer, result, settings, ids, actual, cancellationToken);
            writer.WriteEndObject();
            cancellationToken.ThrowIfCancellationRequested();
        }, actual.WriteIndented);
    }

    /// <summary>Записывает целый раздел solver: параметры, показатели и необязательные карты.</summary>
    private static void WriteSolver(Utf8JsonWriter writer, RadarPlacementResult3D result, SolverSettings2D settings,
        string[] ids, ResultJsonOptions options, CancellationToken token)
    {
        writer.WriteStartObject("solver");
        writer.WriteString("schemaVersion", "1.0");
        writer.WriteString("algorithm", "branchAndBound");
        writer.WriteString("objective", "coveredVolume3D");
        writer.WriteString("coverageModel", "uniformVoxelCenters");
        writer.WriteString("observationModel", "airVolumeExcludingBuildings");
        writer.WriteString("radarModel", "omnidirectionalSphere");
        writer.WriteBoolean("globallyOptimalForDiscreteModel", true);
        writer.WriteBoolean("kiiBlocksVisibility", false);
        writer.WriteBoolean("obstaclesBlockVisibility", true);
        writer.WriteBoolean("obstacleBoundaryBlocksVisibility", true);
        writer.WriteBoolean("coLocatedRadarsAllowed", true);
        writer.WriteString("towerCostModel", "linearPerHeight");
        writer.WriteString("currency", "RUB");
        writer.WriteNumber("totalTowerCost", result.TotalTowerCost);
        writer.WritePropertyName("settings");
        SolverSettingsJson.Write(writer, settings);
        writer.WriteStartObject("search");
        writer.WriteNumber("candidateCount", result.CandidatePositions.Count);
        writer.WriteNumber("visitedNodes", result.VisitedSearchNodes);
        writer.WriteNumber("prunedNodes", result.PrunedSearchNodes);
        writer.WriteEndObject();
        CoverageJson3D.Write(writer, result.Coverage);
        if (options.IncludeCoverageGrid) CoverageGridJson3D.Write(writer, result.Coverage, ids, token);
        writer.WriteEndObject();
    }

    /// <summary>Сохраняет UTF-8 с явным разрешением перезаписи.</summary>
    public void Save(SceneDocument3D source, RadarPlacementResult3D result, string path,
        ResultJsonOptions? options = null, bool overwrite = false) =>
        SaveAsync(source, result, path, options, overwrite).GetAwaiter().GetResult();

    /// <summary>Публикует полностью записанный JSON через временный файл с поддержкой отмены.</summary>
    public Task SaveAsync(SceneDocument3D source, RadarPlacementResult3D result, string path,
        ResultJsonOptions? options = null, bool overwrite = false, CancellationToken cancellationToken = default) =>
        JsonFiles.WriteAsync(path, Serialize(source, result, options, cancellationToken), overwrite, cancellationToken);
}

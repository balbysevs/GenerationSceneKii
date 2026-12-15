using System.Text.Json;
using RadarPlacement.Core.Spatial;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Дополняет исходную 3D-сцену размещением, вышками и объёмом покрытия.</summary>
public sealed class SpatialResultJsonWriter
{
    public Task SaveAsync(SpatialSceneDocument source, SpatialPlacementResult result, string path, bool includeGrid,
        CancellationToken token = default) =>
        JsonFiles.WriteAsync(path, Serialize(source, result, includeGrid, token), overwrite: false, token);

    public string Serialize(SpatialSceneDocument source, SpatialPlacementResult result, bool includeGrid = false,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(result);
        if (!ReferenceEquals(source.Scene, result.Scene))
            throw new ArgumentException("Результат рассчитан для другой сцены.", nameof(result));
        token.ThrowIfCancellationRequested();
        var ids = RadarArrayJson.CreateIds(source.OriginalJson, result.Radars.Count);
        return JsonOutput.Serialize(writer =>
        {
            writer.WriteStartObject();
            foreach (var property in source.OriginalJson.EnumerateObject()) property.WriteTo(writer);
            writer.WriteStartArray("radars");
            for (int index = 0; index < result.Radars.Count; index++)
            {
                var radar = result.Radars[index];
                writer.WriteStartObject();
                writer.WriteString("id", ids[index]);
                writer.WriteString("objectId", radar.ObjectId ?? source.KiiId);
                writer.WriteStartObject("position");
                writer.WriteNumber("x", radar.Position.X);
                writer.WriteNumber("y", radar.Position.Y);
                writer.WriteNumber("z", radar.Position.Z);
                writer.WriteEndObject();
                writer.WriteNumber("radius", radar.Radius);
                writer.WriteNumber("towerHeight", radar.TowerHeight);
                writer.WriteNumber("towerCost", radar.TowerCost);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            WriteSummary(writer, result, includeGrid, token);
            writer.WriteEndObject();
        }, indented: true);
    }

    private static void WriteSummary(Utf8JsonWriter writer, SpatialPlacementResult result, bool includeGrid,
        CancellationToken token)
    {
        var coverage = result.Coverage;
        writer.WriteStartObject("solver");
        writer.WriteString("schemaVersion", "1.0");
        writer.WriteString("mode", "3D");
        writer.WriteBoolean("globallyOptimalForDiscreteModel", true);
        writer.WriteBoolean("openSky", result.Scene.Ceiling is null);
        writer.WriteNumber("towerCost", result.TowerCost);
        writer.WriteStartObject("settings");
        writer.WriteNumber("radarCount", result.RadarSettings.RadarCount);
        writer.WriteNumber("radius", result.RadarSettings.Radius);
        writer.WriteNumber("candidateStep", result.Discretization.Horizontal.CandidateStep);
        writer.WriteNumber("horizontalStep", result.Discretization.Horizontal.CoverageStep);
        writer.WriteNumber("verticalStep", result.Discretization.VerticalStep);
        writer.WriteNumber("towerStep", result.Discretization.TowerStep);
        writer.WriteNumber("towerPrice", result.Discretization.TowerPrice);
        writer.WriteEndObject();
        writer.WriteStartObject("coverage");
        writer.WriteNumber("coveredCellCount", coverage.CoveredCellCount);
        writer.WriteNumber("coveredVolume", coverage.CoveredVolume);
        WriteNullableNumber(writer, "observableVolume", coverage.ObservableVolume);
        WriteNullableNumber(writer, "coveragePercent", coverage.CoveragePercent);
        writer.WriteEndObject();
        if (includeGrid) WriteGrid(writer, coverage, token);
        writer.WriteEndObject();
    }

    private static void WriteGrid(Utf8JsonWriter writer, SpatialCoverage coverage, CancellationToken token)
    {
        writer.WriteStartObject("coverageGrid");
        writer.WriteNumber("columns", coverage.Columns);
        writer.WriteNumber("rows", coverage.Rows);
        writer.WriteNumber("layers", coverage.Layers);
        writer.WriteNumber("upperLimit", coverage.UpperLimit);
        writer.WriteStartArray("coveredCellIndices");
        foreach (int index in coverage.CoveredIndices())
        {
            token.ThrowIfCancellationRequested();
            writer.WriteNumberValue(index);
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteNullableNumber(Utf8JsonWriter writer, string key, double? value)
    {
        if (value is double number) writer.WriteNumber(key, number);
        else writer.WriteNull(key);
    }
}

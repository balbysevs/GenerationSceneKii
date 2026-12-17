using System.Text.Json.Serialization;

namespace SceneGenerator.Serialization.Dto;

public sealed record SceneSourceDto
{
    [JsonPropertyName("type")]
    public required string Type { get; init; }

    [JsonPropertyName("latitude"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Latitude { get; init; }
    [JsonPropertyName("longitude"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Longitude { get; init; }
    [JsonPropertyName("elapsedSeconds"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ElapsedSeconds { get; init; }

    [JsonPropertyName("seed")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Seed { get; init; } = null;

    [JsonPropertyName("sequenceIndex")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? SequenceIndex { get; init; } = null;

}

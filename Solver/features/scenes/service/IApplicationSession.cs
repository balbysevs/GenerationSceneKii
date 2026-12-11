using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

/// <summary>Состояние сеанса и проверяемые операции, доступные transport.</summary>
public interface IApplicationSession
{
    IReadOnlyList<SceneEntry> Scenes { get; }
    SceneEntry? CurrentScene { get; set; }
    SolverSettings2D Settings { get; }
    string OutputDirectory { get; }
    bool IncludeCoverageGrid { get; }
    SceneEntry? FindScene(string fullPath);
    int GetSceneNumber(SceneEntry entry);
    void SetSettings(SolverSettings2D settings);
}

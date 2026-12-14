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

    /// <summary>Находит запись загруженной сцены по полному пути или возвращает null.</summary>
    SceneEntry? FindScene(string fullPath);

    /// <summary>Возвращает номер сцены для отображения пользователю, начиная с единицы, либо ноль для отсутствующей записи.</summary>
    int GetSceneNumber(SceneEntry entry);

    /// <summary>Проверяет и применяет параметры для последующих расчётов.</summary>
    void SetSettings(SolverSettings2D settings);
}

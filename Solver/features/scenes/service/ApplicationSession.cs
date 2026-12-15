using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

/// <summary>
/// Состояние одного сеанса консоли. Изменение настроек не уничтожает прошлые результаты:
/// они остаются доступны с пометкой, что рассчитаны с другими параметрами.
/// Файлы на диске при изменении списка сцен никогда не удаляются.
/// </summary>
public sealed class ApplicationSession : IApplicationSession
{
    private readonly List<SceneEntry> _scenes = [];
    public IReadOnlyList<SceneEntry> Scenes { get; }
    /// <summary>Последняя загруженная, выбранная или обрабатываемая сцена для постоянной сводки.</summary>
    public SceneEntry? CurrentScene { get; set; }
    public SolverSettings2D Settings { get; private set; } = new();
    public string OutputDirectory { get; internal set; }
    public bool IncludeCoverageGrid { get; internal set; }

    public ApplicationSession(string workingDirectory)
    {
        Scenes = _scenes.AsReadOnly();
        OutputDirectory = Path.Combine(workingDirectory, "Result");
    }

    public void SetSettings(SolverSettings2D settings)
    {
        SettingsValidator.Validate(settings);
        Settings = settings;
    }

    public SceneEntry? FindScene(string fullPath) =>
        _scenes.Find(scene => string.Equals(scene.SourcePath, fullPath, StringComparison.OrdinalIgnoreCase));

    public int GetSceneNumber(SceneEntry entry) => _scenes.IndexOf(entry) + 1;

    internal void AddScene(SceneEntry entry) => _scenes.Add(entry);

    internal void RemoveScenes(IEnumerable<SceneEntry> entries)
    {
        foreach (var entry in entries.ToArray()) _scenes.Remove(entry);
        if (CurrentScene is not null && !_scenes.Contains(CurrentScene))
            CurrentScene = _scenes.FirstOrDefault();
    }
}

/// <summary>Снимок загруженного файла и последний успешно завершённый расчёт этой сцены.</summary>
public sealed class SceneEntry(string sourcePath, SceneSnapshot document)
{
    public string SourcePath { get; } = sourcePath;
    public SceneSnapshot Document { get; } = document;
    public RadarPlacementResult2D? Result { get; internal set; }
    public string? SavedPath { get; internal set; }
    public string? LastFailure { get; internal set; }
    public TimeSpan CalculationTime { get; internal set; }

    internal void CompleteCalculation(RadarPlacementResult2D result, TimeSpan elapsed)
    {
        Result = result;
        CalculationTime = elapsed;
        SavedPath = null;
        LastFailure = null;
    }

    public bool UsesSettings(SolverSettings2D settings) => Result is not null &&
        Result.RadarSettings == settings.Radars && Result.Discretization == settings.Discretization;
}

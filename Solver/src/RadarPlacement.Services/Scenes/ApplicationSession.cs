using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

/// <summary>
/// Состояние одного сеанса консоли. Изменение настроек не уничтожает прошлые результаты:
/// они остаются доступны с пометкой, что рассчитаны с другими параметрами.
/// Файлы на диске при изменении списка сцен никогда не удаляются.
/// </summary>
public sealed class ApplicationSession : IApplicationSession
{
    private readonly List<SceneEntry> _scenes = new List<SceneEntry>();
    public IReadOnlyList<SceneEntry> Scenes { get; }
    /// <summary>Последняя загруженная, выбранная или обрабатываемая сцена для постоянной сводки.</summary>
    public SceneEntry? CurrentScene { get; set; }
    public SolverSettings2D Settings { get; private set; } = new();
    public string OutputDirectory { get; internal set; }
    public bool IncludeCoverageGrid { get; internal set; }

    /// <summary>Создаёт пустой сеанс с каталогом Result внутри рабочей папки.</summary>
    public ApplicationSession(string workingDirectory)
    {
        Scenes = _scenes.AsReadOnly();
        OutputDirectory = Path.Combine(workingDirectory, "Result");
    }

    /// <summary>Проверяет новые параметры расчёта и сохраняет их в сеансе.</summary>
    public void SetSettings(SolverSettings2D settings)
    {
        SettingsValidator.Validate(settings);
        Settings = settings;
    }

    /// <summary>Находит загруженную сцену по пути без учёта регистра или возвращает null.</summary>
    public SceneEntry? FindScene(string fullPath) =>
        _scenes.Find(scene => string.Equals(scene.SourcePath, fullPath, StringComparison.OrdinalIgnoreCase));

    /// <summary>Возвращает номер сцены в списке начиная с единицы, либо ноль для отсутствующей записи.</summary>
    public int GetSceneNumber(SceneEntry entry) => _scenes.IndexOf(entry) + 1;

    /// <summary>Добавляет загруженную сцену в конец списка сеанса.</summary>
    internal void AddScene(SceneEntry entry) => _scenes.Add(entry);

    /// <summary>Убирает выбранные записи и при необходимости переводит выбор на первую оставшуюся сцену.</summary>
    internal void RemoveScenes(IEnumerable<SceneEntry> entries)
    {
        foreach (var entry in entries.ToArray()) _scenes.Remove(entry);
        if (CurrentScene is not null && !_scenes.Contains(CurrentScene))
            CurrentScene = _scenes.FirstOrDefault();
    }
}

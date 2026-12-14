using RadarPlacement.Features;
using RadarPlacement.Core.Results;

sealed class InjectedSaver : IResultSaver
{
    public int Calls { get; private set; }
    public RadarPlacementResult2D? Result { get; private set; }

    /// <summary>Запоминает переданный результат и отмечает запись сцены тестовым путём сохранения.</summary>
    public Task<string> SaveAsync(SceneEntry entry, string directory, CancellationToken token)
    {
        Calls++;
        Result = entry.Result;
        entry.SavedPath = "in-memory-result";
        return Task.FromResult(entry.SavedPath);
    }
}

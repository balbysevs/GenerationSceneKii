using RadarPlacement.Core;
using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

public interface IPlacementService
{
    /// <summary>Рассчитывает выбранные сцены, сохраняет результаты и возвращает сводку по серии.</summary>
    Task<BatchSummary> CalculateAsync(SceneEntry[] entries, SolverSettings2D settings, string directory,
        IProgress<SolverProgress2D> progress, Action<BatchUpdate> notify, CancellationToken token);
}

using RadarPlacement.Core;
using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

public interface IPlacementService
{
    Task<BatchSummary> CalculateAsync(SceneEntry[] entries, SolverSettings2D settings, string directory,
        IProgress<SolverProgress2D> progress, Action<BatchUpdate> notify, CancellationToken token);
}

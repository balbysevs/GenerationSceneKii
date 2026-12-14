using RadarPlacement.Features;
using RadarPlacement.Features.Repositories;
using RadarPlacement.Core;
using RadarPlacement.Serialization;
namespace RadarPlacement.ConsoleApp;

internal static class Bootstrap
{
    /// <summary>Создаёт консольное приложение и связывает сервисы с решателем, JSON-репозиториями и общим сеансом.</summary>
    internal static ConsoleApplication CreateApplication(TextReader input, TextWriter output, string workingDirectory,
        string demoDirectory, OperationCancellation cancellation, IConsoleTerminal? terminal = null)
    {
        var session = new ApplicationSession(Path.GetFullPath(workingDirectory));
        var documents = new SceneDocumentStore();
        ISceneService scenes = new SceneService(new JsonSceneRepository(documents, new SceneJsonReader2D(), new SceneJsonReader3D()), session);
        ISettingsService settings = new SettingsService(new JsonSettingsRepository(new SolverSettingsJson()));
        IResultService results = new ResultService(new JsonResultRepository(documents, new ResultJsonWriter2D(), new ResultJsonWriter3D()), session);
        IPlacementSolver solver = new PlacementSolver(new RadarPlacementSolver2D(), new RadarPlacementSolver3D());
        IPlacementService placement = new PlacementService(solver, results);
        return new(input, output, workingDirectory, demoDirectory, cancellation,
            session, scenes, settings, results, placement, terminal);
    }
}

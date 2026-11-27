using RadarPlacement.Features;
using RadarPlacement.Features.Repositories;
using RadarPlacement.Core;
using RadarPlacement.Serialization;
namespace RadarPlacement.ConsoleApp;

internal static class Bootstrap
{
    internal static ConsoleApplication CreateApplication(TextReader input, TextWriter output, string workingDirectory,
        string demoDirectory, OperationCancellation cancellation, IConsoleTerminal? terminal = null)
    {
        var session = new ApplicationSession(Path.GetFullPath(workingDirectory));
        var documents = new SceneDocumentStore();
        ISceneService scenes = new SceneService(new JsonSceneRepository(documents, new SceneJsonReader2D()), session);
        ISettingsService settings = new SettingsService(new JsonSettingsRepository(new SolverSettingsJson()));
        IResultService results = new ResultService(new JsonResultRepository(documents, new ResultJsonWriter2D()), session);
        IPlacementSolver solver = new PlacementSolver(new RadarPlacementSolver2D());
        IPlacementService placement = new PlacementService(solver, results);
        return new(input, output, workingDirectory, demoDirectory, cancellation,
            session, scenes, settings, results, placement, terminal);
    }
}

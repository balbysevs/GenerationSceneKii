using RadarPlacement.Serialization;

internal static class ConsoleFixtures
{
    internal static string Lines(params string[] input) => string.Join(Environment.NewLine, input) + Environment.NewLine;
    internal static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    internal static string FixturePath() => Path.Combine(AppContext.BaseDirectory, "Fixtures", "scene-2d.json");
    internal static SolverSettings2D ExampleSettings() => new SolverSettingsJson().Load(Path.Combine(AppContext.BaseDirectory, "Fixtures", "solver-settings-2d.json"));
    internal static string CopyScene(string directory, string file = "scene.json")
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, file);
        File.Copy(FixturePath(), path);
        return path;
    }
    internal static string[] Results(string directory) => Directory.Exists(directory)
        ? Directory.GetFiles(directory, "*.solved.json", SearchOption.AllDirectories) : [];
}

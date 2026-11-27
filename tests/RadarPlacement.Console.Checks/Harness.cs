using RadarPlacement.ConsoleApp;

internal sealed class Harness : IDisposable
{
    private readonly string _base = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "TestArtifacts"));
    internal string Root { get; }
    internal HookWriter Output { get; } = new();
    internal string Text => Output.ToString();
    internal OperationCancellation Cancellation { get; } = new();
    internal ConsoleApplication App { get; }
    internal Harness(string input, IConsoleTerminal? terminal = null) : this(_ => input, terminal) { }
    internal Harness(Func<string, string> createInput, IConsoleTerminal? terminal = null)
    {
        Root = Path.Combine(_base, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        App = Bootstrap.CreateApplication(new StringReader(createInput(Root)), Output, Root,
            Path.Combine(AppContext.BaseDirectory, "Fixtures"), Cancellation, terminal);
    }
    internal int Run(params string[] args) => App.RunAsync(args).GetAwaiter().GetResult();
    public void Dispose()
    {
        Cancellation.Dispose();
        Output.Dispose();
        string resolved = Path.GetFullPath(Root);
        if (!resolved.StartsWith(_base + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Путь очистки вышел за пределы тестового каталога.");
        Directory.Delete(resolved, recursive: true);
    }
}

internal sealed class TestWorkspace : IDisposable
{
    private readonly string _base = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "TestArtifacts"));
    internal string Root { get; }

    internal TestWorkspace()
    {
        Root = Path.Combine(_base, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public void Dispose()
    {
        string path = Path.GetFullPath(Root);
        if (!path.StartsWith(_base + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Путь очистки вышел за пределы тестового каталога.");
        Directory.Delete(path, recursive: true);
    }
}

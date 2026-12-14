internal sealed class TestDirectory : IDisposable
{
    private readonly string _root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "TestArtifacts"));
    public string Path { get; }

    /// <summary>Создаёт отдельный временный каталог для файлов текущей проверки.</summary>
    public TestDirectory()
    {
        Path = System.IO.Path.Combine(_root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    /// <summary>Удаляет временный каталог и созданные проверкой файлы.</summary>
    public void Dispose()
    {
        // Удаляем только уникальную папку, созданную этим тестом внутри собственного каталога.
        string fullPath = System.IO.Path.GetFullPath(Path);
        if (!fullPath.StartsWith(_root + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Путь очистки вышел за пределы тестового каталога.");
        Directory.Delete(fullPath, recursive: true);
    }
}

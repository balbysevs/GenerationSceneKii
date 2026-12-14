using System.Text;
using System.Text.Json;
using RadarPlacement.Serialization;
using static JsonFixtures;

internal static class FileChecks
{
    /// <summary>Проверяет синхронное и асинхронное чтение UTF-8, в том числе с меткой BOM.</summary>
    internal static void CheckFileReading()
    {
        using var temp = new TestDirectory();
        string path = Path.Combine(temp.Path, "сцена.json");
        File.WriteAllText(path, Fixture(), new UTF8Encoding(true));
        var reader = new SceneJsonReader2D();
        Require(reader.Load(path).SceneId == reader.LoadAsync(path).GetAwaiter().GetResult().SceneId, "Результат синхронного/асинхронного чтения различается.");
        Require(reader.Parse("\uFEFF" + Fixture()).SceneId == "generator-compatibility-2d", "BOM строки должен приниматься.");
    }

    /// <summary>Проверяет диагностику повреждённой кодировки, отсутствующего файла и превышения размера.</summary>
    internal static void CheckFileErrors()
    {
        using var temp = new TestDirectory();
        string path = Path.Combine(temp.Path, "broken.json");
        var reader = new SceneJsonReader2D();
        Throws<FileNotFoundException>(() => reader.Load(path));
        File.WriteAllBytes(path, new byte[] { 0xFF, 0xFE, 0xFF });
        Throws<RadarJsonException>(() => reader.Load(path));
        File.WriteAllText(path, Fixture());
        Throws<RadarJsonException>(() => reader.Load(path, new() { MaxBytes = 100 }));
    }

    /// <summary>Проверяет сохранение, явную перезапись и очистку временных файлов.</summary>
    internal static void CheckFileSaving()
    {
        using var temp = new TestDirectory();
        string path = Path.Combine(temp.Path, "nested", "settings.json");
        var codec = new SolverSettingsJson();
        codec.Save(Settings(), path);
        Require(codec.Load(path) == Settings(), "Настройки не восстановились из файла.");
        string before = File.ReadAllText(path);
        Throws<IOException>(() => codec.Save(Settings(3), path));
        Require(File.ReadAllText(path) == before, "Существующий файл был изменён без overwrite.");
        codec.SaveAsync(Settings(3), path, overwrite: true).GetAwaiter().GetResult();
        Require(codec.LoadAsync(path).GetAwaiter().GetResult() == Settings(3), "Явная перезапись не выполнена.");
        var source = Read();
        var result = Solve(source);
        string resultPath = Path.Combine(temp.Path, "result.json");
        var writer = new ResultJsonWriter2D();
        writer.Save(source, result, resultPath);
        Throws<IOException>(() => writer.Save(source, result, resultPath));
        writer.SaveAsync(source, result, resultPath, new() { IncludeCoverageGrid = true }, overwrite: true).GetAwaiter().GetResult();
        Require(!Directory.EnumerateFiles(temp.Path, "*.tmp", SearchOption.AllDirectories).Any(), "Остались временные файлы.");
        byte[] bytes = File.ReadAllBytes(resultPath);
        Require(!(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF), "Запись должна быть UTF-8 без BOM.");
    }

    /// <summary>Проверяет отмену чтения и записи и сохранность ранее записанного результата.</summary>
    internal static void CheckCancellation()
    {
        using var temp = new TestDirectory();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        string path = Path.Combine(temp.Path, "unchanged.json");
        File.WriteAllText(path, "unchanged");
        Throws<OperationCanceledException>(() => new SceneJsonReader2D().LoadAsync(path, cancellationToken: cancellation.Token).GetAwaiter().GetResult());
        Throws<OperationCanceledException>(() => new SolverSettingsJson().SaveAsync(Settings(), path, true, cancellation.Token).GetAwaiter().GetResult());
        var source = Read();
        var result = Solve(source);
        Throws<OperationCanceledException>(() => new ResultJsonWriter2D().SaveAsync(source, result, path, overwrite: true, cancellationToken: cancellation.Token).GetAwaiter().GetResult());
        Require(File.ReadAllText(path) == "unchanged", "Отмена повредила существующий файл.");
        Require(!Directory.EnumerateFiles(temp.Path, "*.tmp").Any(), "Отмена оставила временный файл.");
    }
}

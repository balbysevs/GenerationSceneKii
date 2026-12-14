using RadarPlacement.Serialization;

internal static class ConsoleFixtures
{
    /// <summary>Объединяет ответы пользователя в поток строк для тестового диалога.</summary>
    internal static string Lines(params string[] input) => string.Join(Environment.NewLine, input) + Environment.NewLine;

    /// <summary>Завершает проверку с указанным сообщением при ложном условии.</summary>
    internal static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>Возвращает путь к исходному примеру сцены в каталоге тестовой сборки.</summary>
    internal static string FixturePath() => Path.Combine(AppContext.BaseDirectory, "Fixtures", "scene-2d.json");

    /// <summary>Загружает параметры расчёта из файла учебного примера.</summary>
    internal static SolverSettings2D ExampleSettings() => new SolverSettingsJson().Load(Path.Combine(AppContext.BaseDirectory, "Fixtures", "solver-settings-2d.json"));

    /// <summary>Копирует пример сцены в тестовый каталог и возвращает путь к копии.</summary>
    internal static string CopyScene(string directory, string file = "scene.json")
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, file);
        File.Copy(FixturePath(), path);
        return path;
    }

    /// <summary>Находит сохранённые результаты в каталоге проверки и его подпапках.</summary>
    internal static string[] Results(string directory) => Directory.Exists(directory)
        ? Directory.GetFiles(directory, "*.solved.json", SearchOption.AllDirectories) : Array.Empty<string>();
}

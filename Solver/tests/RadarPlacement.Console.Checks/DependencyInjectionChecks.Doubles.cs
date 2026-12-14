using RadarPlacement.Core;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Features;
using RadarPlacement.Serialization;
using static ConsoleFixtures;

internal static partial class DependencyInjectionChecks
{
    /// <summary>Тестовая служба загрузки, добавляющая подготовленную сцену в переданный сеанс.</summary>
    private sealed class Scenes : ISceneService
    {
        private readonly ApplicationSession _session;

        public Scenes(ApplicationSession session)
        {
            _session = session;
        }

        public int Added { get; private set; }

        /// <summary>Добавляет тестовую сцену в сеанс и учитывает вызов команды загрузки.</summary>
        public Task<bool> AddAsync(string path, CancellationToken token)
        {
            Added++;
            var scene = new Scene2D(new Rectangle2D(0, 0, 10, 10), new Rectangle2D(4, 4, 6, 6));
            _session.AddScene(new SceneEntry(path, new SceneSnapshot(scene, "injected-scene")));
            return Task.FromResult(true);
        }

        /// <summary>Завершает тест исключением при неожиданной попытке загрузки папки.</summary>
        public Task<SceneLoadSummary> LoadDirectoryAsync(string directory, Action<SceneLoadUpdate> notify, CancellationToken token) =>
            throw new NotSupportedException();

        /// <summary>Завершает тест исключением при неожиданной попытке удаления сцены.</summary>
        public void Remove(IEnumerable<SceneEntry> entries) => throw new NotSupportedException();
    }

    private sealed class Settings : ISettingsService
    {
        public SolverSettings2D Value { get; } = new() { Radars = new() { RadarCount = 2, Radius = 4000 } };
        public int Loads { get; private set; }
        public int Saves { get; private set; }
        public int ExistenceChecks { get; private set; }

        /// <summary>Учитывает загрузку и возвращает подготовленные для проверки настройки.</summary>
        public Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken)
        {
            Loads++;
            return Task.FromResult(Value);
        }

        /// <summary>Сверяет параметры с ожидаемыми и учитывает вызов сохранения.</summary>
        public Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken)
        {
            Require(settings == Value, "При сохранении потеряны загруженные настройки.");
            Saves++;
            return Task.CompletedTask;
        }

        /// <summary>Учитывает проверку наличия файла и возвращает false.</summary>
        public bool Exists(string path) { ExistenceChecks++; return false; }
    }

    private sealed class Results : IResultService
    {
        public int Directories { get; private set; }

        /// <summary>Учитывает запрос новой папки и возвращает тестовый путь.</summary>
        public string CreateRunDirectory() { Directories++; return "in-memory-run"; }

        /// <summary>Завершает тест исключением при неожиданном переключении экспорта карт.</summary>
        public void ToggleCoverageGrid() => throw new NotSupportedException();

        /// <summary>Завершает тест исключением при неожиданной смене каталога.</summary>
        public void SetDirectory(string path) => throw new NotSupportedException();

        /// <summary>Завершает тест исключением при неожиданном запросе сохранения отдельной сцены.</summary>
        public Task<string> SaveAsync(SceneEntry entry, string directory, CancellationToken token) => throw new NotSupportedException();

        /// <summary>Завершает тест исключением при неожиданном запросе пакетного сохранения.</summary>
        public Task<ResultSaveSummary> SaveManyAsync(SceneEntry[] entries, string directory, Action<ResultSaveUpdate> notify,
            CancellationToken token) => throw new NotSupportedException();
    }

    private sealed class Placement : IPlacementService
    {
        public int Calls { get; private set; }
        public SceneEntry? Entry { get; private set; }
        public SolverSettings2D? Settings { get; private set; }
        public string? Directory { get; private set; }
        public CancellationToken Token { get; private set; }

        /// <summary>Запоминает параметры запроса на расчёт для последующей проверки вызова.</summary>
        public Task<BatchSummary> CalculateAsync(SceneEntry[] entries, SolverSettings2D settings, string directory,
            IProgress<SolverProgress2D> progress, Action<BatchUpdate> notify, CancellationToken token)
        {
            Calls++;
            Entry = entries.Single();
            Settings = settings;
            Directory = directory;
            Token = token;
            return Task.FromResult(new BatchSummary(0, 0, 0, false));
        }
    }
}

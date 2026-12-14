using RadarPlacement.Features;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;
using RadarPlacement.Serialization;

internal static class ServiceFixtures
{
    /// <summary>Завершает проверку с указанным сообщением, если условие ложно.</summary>
    internal static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    /// <summary>Проверяет, что асинхронная операция завершается исключением ожидаемого типа.</summary>
    internal static async Task Throws<T>(Func<Task> run) where T : Exception
    {
        try { await run(); } catch (T) { return; }
        throw new InvalidOperationException("Ожидалось " + typeof(T).Name);
    }

    /// <summary>Создаёт снимок небольшой сцены с заданным идентификатором.</summary>
    internal static SceneSnapshot Snapshot(string id = "scene") => new(new Scene2D(new Rectangle2D(0, 0, 10, 10), new Rectangle2D(4, 4, 6, 6)), id);

    /// <summary>Возвращает настройки грубой сетки для быстрого расчёта в тестах.</summary>
    internal static SolverSettings2D Settings() => new() { Discretization = new() { CandidateStep = 5, CoverageStep = 5 } };

    /// <summary>Создаёт пустой тестовый сеанс с текущей рабочей папкой.</summary>
    internal static ApplicationSession Session() => new(Environment.CurrentDirectory);

    /// <summary>Добавляет тестовый снимок в сеанс и возвращает созданную запись.</summary>
    internal static SceneEntry Entry(ApplicationSession session, string id = "scene")
    {
        var entry = new SceneEntry(id, Snapshot(id));
        session.AddScene(entry);
        return entry;
    }

    /// <summary>Запускает расчёт серии с тестовыми настройками и передаёт обработчику события серии.</summary>
    internal static Task<BatchSummary> Run(IPlacementService service, SceneEntry[] entries, Action<BatchUpdate>? notify = null, CancellationToken token = default) =>
        service.CalculateAsync(entries, Settings(), "virtual-run", new IgnoreProgress(), notify ?? (_ => { }), token);
}

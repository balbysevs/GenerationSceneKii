using RadarPlacement.Features;
using RadarPlacement.Core;
using static ServiceFixtures;

internal static class ServiceBoundaryChecks
{
    /// <summary>Проверяет зависимости сервисной сборки и ядра и типы зависимостей в конструкторах сервисов.</summary>
    internal static Task CheckArchitecture()
    {
        var services = typeof(SettingsService).Assembly;
        var references = services.GetReferencedAssemblies().Select(a => a.Name).ToArray();
        Require(!references.Contains("RadarPlacement.Serialization") && !references.Contains("RadarPlacement.Console") &&
            !references.Contains("System.Text.Json") && !references.Contains("System.Console"), "Сервис зависит от адаптера.");
        var core = typeof(RadarPlacementSolver2D).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
        Require(!core.Any(n => n?.StartsWith("RadarPlacement.", StringComparison.Ordinal) == true), "Ядро зависит от внешнего слоя.");
        Require(services.GetTypes().All(t => !t.Name.EndsWith("Transport", StringComparison.Ordinal) && !t.Name.StartsWith("Json", StringComparison.Ordinal)), "Адаптер попал в сервисную сборку.");
        foreach (var implementation in new[] { typeof(SceneService), typeof(SettingsService), typeof(ResultService), typeof(PlacementService), typeof(PlacementSolver) })
        {
            foreach (var parameter in implementation.GetConstructors().SelectMany(c => c.GetParameters()))
            {
                // ApplicationSession хранит состояние самого сервисного слоя.
                if (parameter.ParameterType == typeof(ApplicationSession)) continue;
                Require(parameter.ParameterType.IsInterface, implementation.Name + " зависит от реализации " + parameter.ParameterType.Name);
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>Проверяет передачу входных данных внедрённому решателю и результата внедрённому сервису сохранения.</summary>
    internal static async Task CheckInjectedCalculation()
    {
        var session = Session();
        var entry = Entry(session);
        var settings = Settings();
        var expected = new RadarPlacementSolver2D().Solve(entry.Document.Scene, settings.Radars, settings.Discretization);
        var core = new InjectedCore(expected);
        var saver = new InjectedSaver();
        IPlacementService service = new PlacementService(new PlacementSolver(core), saver);
        using var cancellation = new CancellationTokenSource();
        var summary = await Run(service, new[] { entry }, token: cancellation.Token);
        Require(core.Calls == 1 && ReferenceEquals(core.Scene, entry.Document.Scene) && core.Settings == settings.Radars &&
            core.Discretization == settings.Discretization && core.Token == cancellation.Token && core.Progress is not null,
            "Адаптер обошёл внедрённое ядро или потерял параметры.");
        Require(summary.Saved == 1 && saver.Calls == 1 && ReferenceEquals(saver.Result, expected) &&
            ReferenceEquals(entry.Result, expected) && entry.SavedPath == "in-memory-result", "Расчёт обошёл внедрённый контракт сохранения.");
    }
}

using System.Reflection;
using RadarPlacement.ConsoleApp;
using RadarPlacement.Features;
using static ConsoleFixtures;

internal static partial class DependencyInjectionChecks
{
    /// <summary>Проверяет зависимости консоли от интерфейсов сервисов и отсутствие прямого обращения к репозиториям.</summary>
    internal static void Boundaries()
    {
        var services = typeof(ISceneService).Assembly;
        var transports = new[] { typeof(ConsoleApplication), typeof(ConsoleContext), typeof(SceneCommands),
            typeof(SettingsCommands), typeof(ResultCommands), typeof(PlacementCommands) };
        foreach (var transport in transports)
        {
            var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            var dependencies = transport.GetConstructors(flags).SelectMany(c => c.GetParameters()).Select(p => p.ParameterType)
                .Concat(transport.GetFields(flags).Select(f => f.FieldType));
            foreach (var dependency in dependencies)
            {
                if (dependency.Assembly == services)
                    Require(dependency.IsInterface, transport.Name + " зависит от реализации " + dependency.Name);
                Require(dependency.Assembly.GetName().Name != "RadarPlacement.Serialization",
                    transport.Name + " обращается к репозиторию напрямую.");
            }
        }
    }

    /// <summary>Проверяет, что команды меню передают данные и токен отмены предоставленным сервисам.</summary>
    internal static void InjectedServices()
    {
        var session = new ApplicationSession(Environment.CurrentDirectory);
        var scenes = new Scenes(session);
        var settings = new Settings();
        var results = new Results();
        var placement = new Placement();
        using var cancellation = new OperationCancellation();
        using var input = new StringReader(string.Join(Environment.NewLine,
            "1", "virtual-scene.json", "3", "6", "virtual-settings.json", "7", "saved-settings.json", "0", "4", "1", "0"));
        using var output = new StringWriter();
        var app = new ConsoleApplication(input, output, Environment.CurrentDirectory, "unused-demo", cancellation,
            session, scenes, settings, results, placement);
        Require(app.RunAsync(Array.Empty<string>()).GetAwaiter().GetResult() == 0, "Меню завершилось с ошибкой.");
        Require(scenes.Added == 1 && settings.Loads == 1 && settings.Saves == 1 && settings.ExistenceChecks == 1,
            "Меню обошло внедрённые сервисы сцен или настроек.");
        Require(results.Directories == 1 && placement.Calls == 1 && ReferenceEquals(placement.Entry, session.Scenes[0]) &&
            placement.Settings == settings.Value && placement.Directory == "in-memory-run" && placement.Token.CanBeCanceled,
            "Расчёт не получил зависимости, данные или токен из меню.");
        Require(!output.ToString().Contains("Ошибка:", StringComparison.Ordinal), "Меню скрыто обработало ошибку зависимости.");
    }
}

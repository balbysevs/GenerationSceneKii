using RadarPlacement.Features;

namespace RadarPlacement.ConsoleApp;

internal sealed partial class ConsoleApplication
{
    private readonly ConsoleUi _ui;
    private readonly string _workingDirectory;
    private readonly SceneCommands _sceneTransport;
    private readonly SettingsCommands _settingsTransport;
    private readonly ResultCommands _resultTransport;
    private readonly PlacementCommands _placementTransport;
    internal IApplicationSession Session { get; }

    /// <summary>Связывает ввод, вывод и сеанс с обработчиками команд консоли.</summary>
    internal ConsoleApplication(TextReader input, TextWriter output, string workingDirectory,
        string demoDirectory, OperationCancellation cancellation, IApplicationSession session,
        ISceneService scenes, ISettingsService settings, IResultService results, IPlacementService placement, IConsoleTerminal? terminal = null)
    {
        _workingDirectory = Path.GetFullPath(workingDirectory);
        Session = session;
        _ui = new(input, output, _workingDirectory, terminal, BuildHeader);
        var context = new ConsoleContext(_ui, cancellation, session, Path.GetFullPath(demoDirectory));
        _sceneTransport = new(context, scenes, settings);
        _settingsTransport = new(context, settings);
        _resultTransport = new(context, results, _sceneTransport);
        _placementTransport = new(context, placement, results, _sceneTransport);
    }

    /// <summary>Обрабатывает аргументы запуска, открывает справку или меню и возвращает код завершения.</summary>
    internal async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 1 && args[0] is "--help" or "-h" or "/?")
        {
            MainMenu.ShowHelp(_ui, _workingDirectory);
            return 0;
        }
        if (args.Length != 0)
        {
            _ui.Line("Неизвестные аргументы. Запустите без аргументов для меню или с --help для справки.");
            return 2;
        }
        _ui.Line("RadarPlacement — размещение радаров, режимы 2D/3D");
        _ui.Line("Рабочая папка: " + ConsoleUi.Safe(_workingDirectory));
        _ui.Line("Для первого знакомства выберите 8 — готовый пример, затем 4 — расчёт.");
        try
        {
            await RunMenuAsync();
            return 0;
        }
        catch (EndOfInputException)
        {
            _ui.Line("Ввод завершён. Выход из программы.");
            if (Session.Scenes.Any(s => s.HasResult && s.SavedPath is null))
                _ui.Line("Несохранённые результаты этого сеанса не записаны на диск.");
            return 0;
        }
    }

    /// <summary>Выполняет выбранные команды до выхода и возвращает пользователя в меню после обрабатываемой ошибки.</summary>
    private async Task RunMenuAsync()
    {
        while (true)
        {
            MainMenu.Show(_ui);
            try
            {
                string choice = _ui.Read("Выберите пункт: ");
                _ui.BeginScreen(MainMenu.TitleFor(choice));
                switch (choice)
                {
                    case "1": await _sceneTransport.AddFileAsync(); break;
                    case "2": await _sceneTransport.AddDirectoryAsync(); break;
                    case "3": await _settingsTransport.SettingsMenuAsync(); continue;
                    case "4": await _placementTransport.CalculateAsync(); break;
                    case "5": _resultTransport.ViewResults(); continue;
                    case "6": await _resultTransport.OutputMenuAsync(); continue;
                    case "7": _sceneTransport.RemoveScenes(); break;
                    case "8": await _sceneTransport.LoadDemoAsync(); break;
                    case "10": await _sceneTransport.LoadSpatialDemoAsync(); break;
                    case "9": case "?": case "help": MainMenu.ShowHelp(_ui, _workingDirectory); break;
                    case "0":
                        if (Session.Scenes.Any(s => s.HasResult && s.SavedPath is null) &&
                            !_ui.Confirm("Есть несохранённые результаты в памяти. Выйти?")) break;
                        _ui.Line("Работа завершена. Сохранённые файлы остаются на диске.");
                        return;
                    default: _ui.Line("Введите номер пункта от 0 до 10."); break;
                }
            }
            catch (OperationCanceledException)
            {
                _ui.Line("Операция отменена. Ранее загруженные сцены и готовые результаты сохранены в сеансе.");
            }
            catch (Exception exception) when (ConsoleErrors.IsExpected(exception))
            {
                _ui.Line("Ошибка: " + ConsoleUi.Safe(exception.Message));
            }
            _ui.Pause();
        }
    }
}

using RadarPlacement.ConsoleApp;
using static ConsoleFixtures;

internal static class ScreenChecks
{
    internal static void PagingAndInput()
    {
        var terminal = new RecordingTerminal { Size = (42, 12) };
        var ui = new ConsoleUi(TextReader.Null, TextWriter.Null, terminal);
        ui.BeginScreen("Длинный список");
        for (int i = 0; i < 25; i++) ui.Line($"Элемент {i:D2}");
        for (int i = 0; i < 12; i++) terminal.Key(ConsoleKey.PageDown);
        terminal.Key(ConsoleKey.PageUp);
        terminal.Key(ConsoleKey.PageDown);
        string input = "C:\\папка\\" + new string('я', 180) + ".json";
        terminal.Text(input);
        terminal.Key(ConsoleKey.LeftArrow);
        terminal.Key(ConsoleKey.Backspace);
        terminal.Text("o");
        terminal.Key(ConsoleKey.End);
        terminal.Key(ConsoleKey.Enter);
        int keys = 0;
        terminal.OnRead = () => { if (++keys == 4) terminal.Size = (35, 10); };
        Require(ui.Read("Введите значение") == input, "Редактирование длинного ввода потеряло символы.");
        Require(terminal.Frames.Any(f => f.Contains("Элемент 24") && f.Contains("PgUp/PgDn")),
            "Последняя страница списка недоступна.");
        Require(terminal.Frames.All(f => f.StartsWith("── Длинный список")), "Заголовок исчез при прокрутке.");
        foreach (var size in new[] { (1, 1), (15, 4), (80, 24) })
        {
            terminal.Size = size;
            terminal.Lines("");
            ui.Pause();
        }
    }

    internal static void Progress()
    {
        var terminal = new RecordingTerminal();
        var ui = new ConsoleUi(TextReader.Null, TextWriter.Null, terminal);
        ui.BeginScreen("Генерация");
        ui.Progress("Сохранено сцен: 1");
        ui.Progress("Сохранено сцен: 2");
        Require(terminal.Frames[^1].Contains("Сохранено сцен: 2") &&
            !terminal.Frames[^1].Contains("Сохранено сцен: 1"), "Отчёты накапливаются вместо замены.");
    }
}

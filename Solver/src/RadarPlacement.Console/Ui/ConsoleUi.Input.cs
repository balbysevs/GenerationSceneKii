using System.Text;

namespace RadarPlacement.ConsoleApp;

internal sealed partial class ConsoleUi
{
    /// <summary>
    /// Не даёт следующему меню мгновенно стереть результат или ошибку.
    /// Дополнительное нажатие требуется только в настоящем оконном терминале.
    /// </summary>
    internal void Pause()
    {
        if (_terminal is not null) ReadScreen("Enter — продолжить", pause: true);
    }

    /// <summary>
    /// Ввод редактируется в одной строке: длинный путь сдвигается по горизонтали,
    /// не вытесняя сводку за верхнюю границу окна. PgUp/PgDn листают содержимое экрана.
    /// Отрисовка синхронная; фоновые отчёты не остаются в очереди после завершения расчёта.
    /// </summary>
    private string ReadScreen(string prompt, bool pause = false)
    {
        var value = new StringBuilder();
        int cursor = 0, page = 0;
        while (true)
        {
            int pages;
            lock (_writeLock) pages = Draw(new ScreenInput(prompt, value.ToString(), cursor, pause), page);
            page = Math.Clamp(page, 0, pages - 1);
            if (_terminal!.ReadKey() is not { } key) continue;
            switch (key.Key)
            {
                case ConsoleKey.PageUp: page = Math.Max(0, page - 1); break;
                case ConsoleKey.PageDown: page = Math.Min(pages - 1, page + 1); break;
                case ConsoleKey.Enter: return value.ToString().Trim();
                case ConsoleKey.Z when key.Modifiers.HasFlag(ConsoleModifiers.Control): throw new EndOfInputException();
                default:
                    if (!pause) EditInput(value, key, ref cursor);
                    break;
            }
        }
    }

    /// <summary>Изменяет текст и положение курсора по введённому символу или клавише редактирования.</summary>
    private static void EditInput(StringBuilder value, ConsoleKeyInfo key, ref int cursor)
    {
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow: cursor = Math.Max(0, cursor - 1); break;
            case ConsoleKey.RightArrow: cursor = Math.Min(value.Length, cursor + 1); break;
            case ConsoleKey.Home: cursor = 0; break;
            case ConsoleKey.End: cursor = value.Length; break;
            case ConsoleKey.Backspace when cursor > 0: value.Remove(--cursor, 1); break;
            case ConsoleKey.Delete when cursor < value.Length: value.Remove(cursor, 1); break;
            case ConsoleKey.Escape: value.Clear(); cursor = 0; break;
            default:
                if (!char.IsControl(key.KeyChar)) value.Insert(cursor++, key.KeyChar);
                break;
        }
    }
}

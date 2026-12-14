namespace RadarPlacement.ConsoleApp;

/// <summary>
/// Минимальная граница между диалогом и настоящим окном консоли.
/// В проверках терминал заменяется объектом, который хранит кадры и выдаёт нажатия клавиш.
/// Перенаправленные потоки вообще не используют этот интерфейс.
/// </summary>
internal interface IConsoleTerminal
{
    (int Width, int Height) Size { get; }

    /// <summary>Выводит строки кадра и устанавливает курсор в указанную позицию.</summary>
    void Draw(ConsoleFrame frame);

    /// <summary>Возвращает нажатую клавишу или null, чтобы диалог мог обновить экран.</summary>
    ConsoleKeyInfo? ReadKey();
}

/// <summary>Готовый экран и необязательное положение курсора ввода; координаты отсчитываются от окна.</summary>
internal sealed record ConsoleFrame(string[] Lines, int? CursorColumn = null, int? CursorRow = null);

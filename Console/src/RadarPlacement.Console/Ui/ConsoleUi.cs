using System.Globalization;

namespace RadarPlacement.ConsoleApp;

/// <summary>
/// Диалог с двумя способами вывода: сменяемые экраны в терминале и обычные строки
/// при перенаправлении потоков.
/// Построение кадров находится в соседней части класса ConsoleUi.Screen.cs.
/// </summary>
internal sealed partial class ConsoleUi
{
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly IConsoleTerminal? _terminal;

    internal ConsoleUi(TextReader input, TextWriter output, IConsoleTerminal? terminal = null)
    {
        _input = input;
        _output = output;
        _terminal = terminal;
    }

    private readonly object _writeLock = new();
    internal static CultureInfo Russian { get; } = CultureInfo.GetCultureInfo("ru-RU");

    /// <summary>Добавляет строку на текущий экран или записывает её в перенаправленный вывод.</summary>
    internal void Line(string text = "")
    {
        lock (_writeLock)
        {
            if (_terminal is null) _output.WriteLine(text);
            else { _body.Add(Safe(text)); Draw(tail: true); }
        }
    }

    /// <summary>Показывает приглашение и читает строку, убирая пробелы по краям.</summary>
    internal string Read(string prompt)
    {
        if (_terminal is not null) return ReadScreen(prompt);
        lock (_writeLock) { _output.Write(prompt); _output.Flush(); }
        // EOF — обычное завершение, в том числе посередине подменю. Повторять запрос
        // при закрытом потоке бессмысленно: это создало бы бесконечный цикл.
        return _input.ReadLine()?.Trim() ?? throw new EndOfInputException();
    }

    /// <summary>Форматирует число с двумя десятичными знаками по русским правилам.</summary>
    internal static string Number(double value) => value.ToString("N2", Russian);

    /// <summary>Форматирует процент покрытия или поясняет, почему он не определён.</summary>
    internal static string Percentage(double? value) => value is double number
        ? Number(number) + "%" : "процент не определён (нет наблюдаемых центров ячеек)";

    /// <summary>Заменяет управляющие символы пробелами перед выводом текста в терминал.</summary>
    internal static string Safe(string text) => string.Concat(text.Select(c => char.IsControl(c) ? ' ' : c));
}

internal sealed class EndOfInputException : Exception
{
}

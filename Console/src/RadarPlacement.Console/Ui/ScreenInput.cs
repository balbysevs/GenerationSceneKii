namespace RadarPlacement.ConsoleApp;

/// <summary>Приглашение, редактируемый текст и курсор для нижней части экрана.</summary>
internal readonly record struct ScreenInput(string Prompt, string Value, int Cursor, bool Pause)
{
    /// <summary>Добавляет подсказки и видимую часть строки ввода, затем вычисляет позицию курсора в готовом кадре.</summary>
    internal ConsoleFrame FinishFrame(List<string> lines, int width, int height, int footerRows, string navigation)
    {
        if (footerRows >= 3) lines.Add(ConsoleUi.Clip(navigation, width));
        if (footerRows >= 2) lines.Add(ConsoleUi.Clip(Prompt, width));
        // Позиция курсора должна оставаться внутри строки, в том числе при вставке длинного пути.
        int offset = Math.Max(0, Cursor - Math.Max(0, width - 3));
        string inputLine = Pause ? (footerRows == 1 ? Prompt : "") : "> " + Value[offset..];
        int inputRow = lines.Count;
        lines.Add(ConsoleUi.Clip(inputLine, width));
        return new ConsoleFrame(lines.Take(height).ToArray(),
            Pause ? null : Math.Min(width - 1, 2 + Cursor - offset),
            Pause ? null : Math.Min(height - 1, inputRow));
    }
}

using RadarPlacement.ConsoleApp;

internal sealed class RecordingTerminal : IConsoleTerminal
{
    private readonly Queue<ConsoleKeyInfo> _keys = new();
    public (int Width, int Height) Size { get; set; } = (100, 28);
    internal List<string> Frames { get; } = new List<string>();
    internal Action<string>? OnDraw { get; set; }
    internal Action? OnRead { get; set; }
    internal int Remaining => _keys.Count;

    /// <summary>Проверяет границы кадра и курсора, запоминает изменения экрана и уведомляет наблюдателя.</summary>
    public void Draw(ConsoleFrame frame)
    {
        if (frame.Lines.Length > Size.Height || frame.Lines.Any(line => line.Length > Size.Width) ||
            frame.CursorColumn is int column && (column < 0 || column >= Size.Width) ||
            frame.CursorRow is int row && (row < 0 || row >= Size.Height))
            throw new InvalidOperationException("Кадр/курсор вышел за границы окна.");
        string text = string.Join('\n', frame.Lines);
        if (Frames.Count == 0 || Frames[^1] != text) Frames.Add(text);
        OnDraw?.Invoke(text);
    }

    /// <summary>Берёт следующее тестовое нажатие из очереди или сигнализирует о конце ввода.</summary>
    public ConsoleKeyInfo? ReadKey()
    {
        OnRead?.Invoke();
        return _keys.Count > 0 ? _keys.Dequeue() : throw new EndOfInputException();
    }

    /// <summary>Добавляет одно нажатие указанной клавиши в очередь ввода.</summary>
    internal void Key(ConsoleKey key) => _keys.Enqueue(new('\0', key, false, false, false));

    /// <summary>Добавляет символы строки в очередь как последовательность нажатий.</summary>
    internal void Text(string text)
    {
        foreach (char c in text) _keys.Enqueue(new(c, (ConsoleKey)0, false, false, false));
    }

    /// <summary>Ставит в очередь строки ввода с нажатием Enter после каждой.</summary>
    internal void Lines(params string[] lines)
    {
        foreach (string line in lines) { Text(line); Key(ConsoleKey.Enter); }
    }
}

internal sealed class HookWriter : StringWriter
{
    internal Action<string>? OnWrite { get; set; }

    /// <summary>Записывает текст в буфер и передаёт его обработчику теста.</summary>
    public override void Write(string? value) { base.Write(value); if (value is not null) OnWrite?.Invoke(value); }

    /// <summary>Записывает строку с переводом строки и один раз уведомляет обработчик о её содержимом.</summary>
    public override void WriteLine(string? value)
    {
        // Не вызываем base.WriteLine(value), который может повторно обратиться к Write
        // и вызвать обработчик дважды. Сигнал наблюдения соответствует ровно одной строке.
        base.Write(value);
        base.Write(Environment.NewLine);
        if (value is not null) OnWrite?.Invoke(value);
    }
}

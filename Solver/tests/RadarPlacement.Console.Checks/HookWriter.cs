internal sealed class HookWriter : StringWriter
{
    internal Action<string>? OnWrite { get; set; }
    public override void Write(string? value) { base.Write(value); if (value is not null) OnWrite?.Invoke(value); }
    public override void WriteLine(string? value)
    {
        // Не вызываем base.WriteLine(value), который может повторно обратиться к Write
        // и вызвать обработчик дважды. Сигнал наблюдения соответствует ровно одной строке.
        base.Write(value);
        base.Write(Environment.NewLine);
        if (value is not null) OnWrite?.Invoke(value);
    }
}

namespace RadarPlacement.ConsoleApp;

/// <summary>
/// Передаёт Ctrl+C только текущей операции. Каждый запуск получает новый токен:
/// отменённый расчёт не делает невозможным следующий. Lock защищает от гонки сигнала и Dispose.
/// </summary>
internal sealed class OperationCancellation : IDisposable
{
    private readonly object _gate = new();
    private CancellationTokenSource? _current;

    /// <summary>Открывает область отмены для новой операции и выдаёт её токен.</summary>
    internal Lease Begin()
    {
        lock (_gate)
        {
            if (_current is not null) throw new InvalidOperationException("Операция уже выполняется.");
            _current = new CancellationTokenSource();
            return new Lease(this, _current);
        }
    }

    /// <summary>Запрашивает отмену активной операции и возвращает false, если операция отсутствует.</summary>
    internal bool RequestCancellation()
    {
        lock (_gate)
        {
            if (_current is null) return false;
            _current.Cancel();
            return true;
        }
    }

    /// <summary>Завершает область указанной операции и освобождает её источник отмены.</summary>
    private void End(CancellationTokenSource source)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_current, source)) return;
            _current = null;
            source.Dispose();
        }
    }

    /// <summary>Освобождает активный источник отмены при закрытии приложения.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _current?.Dispose();
            _current = null;
        }
    }

    /// <summary>Область using отмечает точное время, когда Ctrl+C означает отмену операции.</summary>
    internal sealed class Lease : IDisposable
    {
        private readonly OperationCancellation _owner;
        private readonly CancellationTokenSource _source;

        internal Lease(OperationCancellation owner, CancellationTokenSource source)
        {
            _owner = owner;
            _source = source;
            Token = source.Token;
        }

        internal CancellationToken Token { get; }

        /// <summary>Закрывает область отмены при выходе из блока using.</summary>
        public void Dispose() => _owner.End(_source);
    }
}

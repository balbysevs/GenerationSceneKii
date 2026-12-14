using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

/// <summary>Чтение и запись настроек в выбранном хранилище.</summary>
public interface ISettingsRepository
{
    /// <summary>Читает сохранённые настройки по указанному пути.</summary>
    Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken);

    /// <summary>Сохраняет настройки с учётом флага перезаписи и запроса отмены.</summary>
    Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken);

    /// <summary>Проверяет наличие сохранённых настроек по указанному пути.</summary>
    bool Exists(string path);
}

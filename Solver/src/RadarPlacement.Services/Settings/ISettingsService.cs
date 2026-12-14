using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

public interface ISettingsService
{
    /// <summary>Загружает и проверяет параметры расчёта.</summary>
    Task<SolverSettings2D> LoadAsync(string path, CancellationToken cancellationToken);

    /// <summary>Проверяет и сохраняет настройки, учитывая разрешение на перезапись.</summary>
    Task SaveAsync(SolverSettings2D settings, string path, bool overwrite, CancellationToken cancellationToken);

    /// <summary>Сообщает, существует ли файл настроек по указанному пути.</summary>
    bool Exists(string path);
}

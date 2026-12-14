using RadarPlacement.Core.Results;

namespace RadarPlacement.Features;

/// <summary>Хранение результатов расчёта и подготовка каталогов для их записи.</summary>
public interface IResultRepository
{
    /// <summary>Создаёт в указанном каталоге отдельную папку для результатов одного запуска.</summary>
    string CreateRunDirectory(string outputDirectory);

    /// <summary>Проверяет допустимость пути к каталогу результатов.</summary>
    void ValidateDirectory(string path);

    /// <summary>Записывает результат со ссылкой на исходную сцену и возвращает путь к файлу.</summary>
    Task<string> SaveAsync(SceneSnapshot scene, RadarPlacementResult2D result, string sourcePath, int number,
        string directory, bool includeCoverageGrid, CancellationToken cancellationToken);

    /// <summary>Записывает объёмный расчёт и стоимость вышек.</summary>
    Task<string> SaveAsync(SceneSnapshot scene, RadarPlacementResult3D result, string sourcePath, int number,
        string directory, bool includeCoverageGrid, CancellationToken cancellationToken) =>
        throw new NotSupportedException("Экспорт 3D не подключён.");
}

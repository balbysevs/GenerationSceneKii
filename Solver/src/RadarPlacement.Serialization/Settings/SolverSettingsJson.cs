using RadarPlacement.Features;
using System.Text.Json;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>
/// Чтение и запись собственного формата настроек решателя версии 1.0.
/// Имена полей чувствительны к регистру; неизвестные настройки отклоняются,
/// чтобы опечатка не привела к незаметному применению значения по умолчанию.
/// </summary>
public sealed class SolverSettingsJson
{
    /// <summary>
    /// Читает настройки. schemaVersion, mode, radarCount и radius обязательны.
    /// Объект discretization и его отдельные поля можно опустить: применяются настройки ядра по умолчанию.
    /// </summary>
    public SolverSettings2D Parse(string json, JsonReadLimits? limits = null)
    {
        var root = StrictJsonDocument.Parse(json, limits);
        string mode = JsonInput.String(root, "mode", "$");
        if (mode != "2D" && mode != "3D") throw new RadarJsonException("$.mode", "Ожидается 2D или 3D.");
        if (mode == "3D")
            JsonInput.OnlyProperties(root, "$", "schemaVersion", "mode", "radarCount", "radius", "discretization", "spatial",
                "openSky", "verticalStep", "towerStep", "towerPrice");
        else
            JsonInput.OnlyProperties(root, "$", "schemaVersion", "mode", "radarCount", "radius", "discretization");
        JsonInput.Expect(root, "schemaVersion", "1.0", "$");
        long count = JsonInput.Integer(root, "radarCount", "$");
        if (count < 1 || count > 10) throw new RadarJsonException("$.radarCount", "Допускается от 1 до 10 радаров.");
        var grid = root.TryGetProperty("discretization", out var discretization)
            ? DiscretizationJson.Read(discretization) : new DiscretizationSettings2D();
        bool openSky = mode == "3D" && SpatialSettingsJson.ReadOpenSky(root);
        var settings = new SolverSettings2D
        {
            Spatial = mode == "3D" ? SpatialSettingsJson.Read(root, openSky) : null,
            OpenSky = openSky,
            Radars = new() { RadarCount = (int)count, Radius = JsonInput.Number(root, "radius", "$") },
            Discretization = grid
        };
        Validate(settings);
        return settings;
    }

    /// <summary>Проверяет настройки приложения, в том числе созданные программно или заполненные через UI.</summary>
    public static void Validate(SolverSettings2D settings)
    {
        try
        {
            SettingsValidator.Validate(settings);
        }
        catch (SettingsValidationException error)
        {
            string path = error.Field.Length == 0 ? "$" : "$." + error.Field;
            throw new RadarJsonException(path, error.Message, error);
        }
    }

    /// <summary>Создаёт JSON с явно записанными настройками, включая все значения по умолчанию.</summary>
    public string Serialize(SolverSettings2D settings, bool indented = true)
    {
        Validate(settings);
        return JsonOutput.Serialize(writer => Write(writer, settings), indented);
    }

    /// <summary>Синхронно загружает настройки из UTF-8-файла.</summary>
    public SolverSettings2D Load(string path, JsonReadLimits? limits = null) => LoadAsync(path, limits).GetAwaiter().GetResult();

    /// <summary>Асинхронно загружает настройки с ограничением размера и отменой.</summary>
    public async Task<SolverSettings2D> LoadAsync(string path, JsonReadLimits? limits = null, CancellationToken cancellationToken = default)
    {
        string json = await JsonFiles.ReadAsync(path, limits, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        var result = Parse(json, limits);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    /// <summary>Сохраняет настройки в UTF-8. По умолчанию существующий файл не заменяется.</summary>
    public void Save(SolverSettings2D settings, string path, bool overwrite = false) => SaveAsync(settings, path, overwrite).GetAwaiter().GetResult();

    /// <summary>Асинхронно сохраняет проверенные настройки через временный файл в той же папке.</summary>
    public Task SaveAsync(SolverSettings2D settings, string path, bool overwrite = false, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return JsonFiles.WriteAsync(path, Serialize(settings), overwrite, cancellationToken);
    }

    /// <summary>Записывает версию формата, режим, параметры радаров и дискретизации в открытый JSON-поток.</summary>
    internal static void Write(Utf8JsonWriter writer, SolverSettings2D settings)
    {
        writer.WriteStartObject();
        writer.WriteString("schemaVersion", "1.0");
        writer.WriteString("mode", settings.Spatial is null ? "2D" : "3D");
        writer.WriteNumber("radarCount", settings.Radars.RadarCount);
        writer.WriteNumber("radius", settings.Radars.Radius);
        DiscretizationJson.Write(writer, settings.Discretization);
        if (settings.Spatial is not null) SpatialSettingsJson.Write(writer, settings.Spatial);
        if (settings.OpenSky) writer.WriteBoolean("openSky", true);
        writer.WriteEndObject();
    }
}

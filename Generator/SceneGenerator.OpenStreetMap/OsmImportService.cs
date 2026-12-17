namespace SceneGenerator.OpenStreetMap;

/// <summary>Координирует загрузку и разбор данных через переданный поставщик OSM.</summary>
public sealed class OsmImportService(IOsmDataProvider provider)
{
    /// <summary>Загружает данные, разбирает геометрию вне вызывающего потока и проверяет, что здания сохранённого проекта восстановлены.</summary>
    public Task<OsmImportDocument> LoadAsync(OsmImportOptions options, CancellationToken cancellationToken = default) =>
        LoadAsync(options, cancellationToken, null);

    public Task<OsmImportDocument> LoadAsync(OsmImportOptions options, CancellationToken cancellationToken,
        IProgress<string>? progress)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        return Task.Run(async () =>
        {
            var data = provider is OverpassDataProvider online
                ? await online.LoadAsync(options, cancellationToken, progress)
                : await provider.LoadAsync(options, cancellationToken);
            progress?.Report("Разбор контуров и высот зданий…");
            var document = new OsmBuildingParser().Parse(data, data.SavedProject?.Options ?? options, cancellationToken);
            if (data.SavedProject is { } project)
            {
                var ids = document.Buildings.Select(b => b.Id).ToHashSet();
                if (project.Selections.Select(s => s.Id).Concat(project.EffectiveKiiIds).Any(id => !ids.Contains(id)))
                    throw new FormatException("Не все здания проекта удалось восстановить из исходных данных.");
            }
            return document;
        }, cancellationToken);
    }
}

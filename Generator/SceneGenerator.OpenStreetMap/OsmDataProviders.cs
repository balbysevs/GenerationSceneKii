using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SceneGenerator.OpenStreetMap;

public interface IOsmDataProvider
{
    /// <summary>Получает исходные данные OSM для импорта с поддержкой отмены.</summary>
    Task<OsmData> LoadAsync(OsmImportOptions options, CancellationToken cancellationToken = default);
}

/// <summary>Предоставляет данные из локального файла ответа Overpass или сохранённого проекта импорта.</summary>
public sealed class FileOsmDataProvider(string path) : IOsmDataProvider
{
    /// <summary>Читает файл Overpass или извлекает исходный ответ и метаданные из проекта импорта.</summary>
    public async Task<OsmData> LoadAsync(OsmImportOptions options, CancellationToken cancellationToken = default)
    {
        options.Validate();
        if (new FileInfo(path).Length > 64 * 1024 * 1024) throw new IOException("Файл превышает лимит 64 МиБ.");
        string text = await File.ReadAllTextAsync(path, cancellationToken);
        var project = OsmImportProject.TryRead(text);
        return project is null ? new(text, Path.GetFullPath(path), DateTimeOffset.UtcNow)
            : new(project.RawOverpassJson, project.Source, project.LoadedAt, project);
    }
}

public sealed class OverpassDataProvider : IOsmDataProvider
{
    public static Uri DefaultEndpoint { get; } = new("https://maps.mail.ru/osm/tools/overpass/api/interpreter");
    public const int MaximumBytes = 32 * 1024 * 1024;
    private const double TileSide = 5000;
    private const double FallbackTileSide = TileSide / 2;
    private readonly HttpClient _client;
    private readonly Uri _endpoint;
    private readonly string? _cacheFolder;

    /// <summary>Настраивает HTTP-клиент, HTTPS-адрес Overpass и необязательный каталог кэша.</summary>
    public OverpassDataProvider(HttpClient client, string? cacheFolder = null, Uri? endpoint = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _cacheFolder = cacheFolder;
        _endpoint = endpoint ?? DefaultEndpoint;
        if (_endpoint.Scheme != "https") throw new ArgumentException("Для Overpass требуется HTTPS.", nameof(endpoint));
    }

    /// <summary>Формирует запрос Overpass для зданий и мультиполигонов в географических границах участка.</summary>
    public static string CreateQuery(OsmImportOptions options)
    {
        options.Validate();
        return CreateQuery(options.GetQueryBounds());
    }

    private static string CreateQuery(GeographicBounds b)
    {
        string box = string.Join(",", new[] { b.South, b.West, b.North, b.East }.Select(v => v.ToString("R", CultureInfo.InvariantCulture)));
        return $"[out:json][timeout:45];(way[\"building\"][\"building\"!=\"no\"]({box});relation[\"type\"=\"multipolygon\"][\"building\"][\"building\"!=\"no\"]({box}););out body geom;";
    }

    public Task<OsmData> LoadAsync(OsmImportOptions options, CancellationToken cancellationToken = default) =>
        LoadAsync(options, cancellationToken, null);

    internal async Task<OsmData> LoadAsync(OsmImportOptions options, CancellationToken cancellationToken,
        IProgress<string>? progress)
    {
        options.Validate();
        var parts = Divide(options.GetQueryBounds(), options.Length, options.Width, TileSide, maySplit: true).ToList();

        // Последовательная загрузка не создаёт всплеска запросов к публичному серверу.
        using var buffer = new MemoryStream();
        using var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions
        {
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
        writer.WriteStartObject();
        writer.WriteStartArray("elements");
        var ids = new HashSet<(string Type, long Id)>();
        DateTimeOffset oldest = DateTimeOffset.MaxValue;
        int index = 0;
        while (index < parts.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report(parts.Count == 1
                ? "Получение зданий OSM…"
                : $"Загрузка участка OSM {index + 1} из {parts.Count}…");
            var part = parts[index];
            OsmData data;
            try
            {
                data = await LoadPartAsync(part.Bounds, cancellationToken).ConfigureAwait(false);
            }
            catch (SplitRequestException) when (part.MaySplit &&
                Math.Max(part.Length, part.Width) > FallbackTileSide)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Заменяем только проблемную часть. Каждая дочерняя часть загружается один раз.
                parts.RemoveAt(index);
                parts.InsertRange(index, Divide(part.Bounds, part.Length, part.Width, FallbackTileSide, maySplit: false));
                continue;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (parts.Count == 1) return data; // Для небольшой области сохраняем исходный ответ и метаданные.
            if (data.LoadedAt < oldest) oldest = data.LoadedAt;
            using var doc = JsonDocument.Parse(data.Json);
            var partIds = new HashSet<(string Type, long Id)>();
            foreach (var element in doc.RootElement.GetProperty("elements").EnumerateArray())
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty("type", out var type) ||
                    type.ValueKind != JsonValueKind.String || !element.TryGetProperty("id", out var id) ||
                    id.ValueKind != JsonValueKind.Number || !id.TryGetInt64(out long number))
                    throw new FormatException("Не удалось определить тип или id объекта OSM.");
                var key = (type.GetString()!, number);
                if (!partIds.Add(key)) throw new FormatException($"Повторяющийся объект {key.Item1}/{number}.");
                // out body geom возвращает весь контур даже на границе частей.
                if (!ids.Add(key)) continue;
                if (ids.Count > 50000) throw new FormatException("Слишком много элементов: уменьшите область импорта.");
                element.WriteTo(writer);
                if (writer.BytesCommitted + writer.BytesPending > MaximumBytes - 2)
                    throw new IOException("Суммарный ответ превышает 32 МиБ. Уменьшите область.");
            }
            index++;
        }
        cancellationToken.ThrowIfCancellationRequested();
        writer.WriteEndArray();
        writer.WriteEndObject();
        writer.Flush();
        return new(Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length),
            $"{_endpoint} ({parts.Count} ч.)", oldest);
    }

    private readonly record struct QueryPart(GeographicBounds Bounds, double Length, double Width, bool MaySplit);

    private static IEnumerable<QueryPart> Divide(GeographicBounds area, double length, double width, double side, bool maySplit)
    {
        int columns = (int)Math.Ceiling(length / side);
        int rows = (int)Math.Ceiling(width / side);
        for (int row = 0; row < rows; row++)
        for (int col = 0; col < columns; col++)
            yield return new QueryPart(new GeographicBounds(
                Edge(area.South, area.North, row, rows), Edge(area.West, area.East, col, columns),
                Edge(area.South, area.North, row + 1, rows), Edge(area.West, area.East, col + 1, columns)),
                length / columns, width / rows, maySplit);

        // Исходный внешний запас входит в общую область; соседние части делят одну и ту же границу.
        static double Edge(double first, double last, int index, int count) =>
            index == 0 ? first : index == count ? last : first + (last - first) * index / count;
    }

    private sealed class SplitRequestException(string message) : IOException(message);

    private async Task<OsmData> LoadPartAsync(GeographicBounds area, CancellationToken cancellationToken)
    {
        string query = CreateQuery(area);
        string key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_endpoint + query))).ToLowerInvariant();
        string? cachePath = _cacheFolder is null ? null : Path.Combine(_cacheFolder, key + ".json");
        if (cachePath is not null && File.Exists(cachePath) && new FileInfo(cachePath).Length <= MaximumBytes &&
            DateTime.UtcNow - File.GetLastWriteTimeUtc(cachePath) < TimeSpan.FromDays(7))
        {
            try
            {
                string cached = await File.ReadAllTextAsync(cachePath, cancellationToken);
                ValidateResponse(cached);
                return new(cached, _endpoint + " (кэш)", File.GetLastWriteTimeUtc(cachePath));
            }
            catch (Exception error) when (error is FormatException or JsonException or IOException or UnauthorizedAccessException)
            {
                // Повреждённая или удалённая запись не мешает загрузить свежие данные.
            }
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(65));
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint);
            request.Headers.UserAgent.ParseAdd("SceneGeneratorKii/1.0");
            request.Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["data"] = query });
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.NotAcceptable)
                throw new HttpRequestException("Overpass временно ограничил запросы. Повторите позднее или откройте сохранённый ответ.");
            if (response.StatusCode is HttpStatusCode.GatewayTimeout or HttpStatusCode.RequestTimeout)
                throw new SplitRequestException("Сервер Overpass не успел подготовить ответ. Уменьшите область.");
            if (response.StatusCode == HttpStatusCode.RequestEntityTooLarge)
                throw new SplitRequestException("Overpass отклонил запрос из-за размера. Уменьшите область.");
            if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
                throw new HttpRequestException("Сервер Overpass временно недоступен или перегружен. Повторите позднее, выберите другой сервер или откройте сохранённый JSON.");
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength > MaximumBytes) throw new SplitRequestException("Ответ превышает 32 МиБ. Уменьшите область.");
            await using Stream stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var buffer = new MemoryStream();
            byte[] chunk = new byte[81920];
            int read;
            while ((read = await stream.ReadAsync(chunk, timeout.Token)) != 0)
            {
                if (buffer.Length + read > MaximumBytes) throw new SplitRequestException("Ответ превышает 32 МиБ. Уменьшите область.");
                buffer.Write(chunk, 0, read);
            }
            string json = Encoding.UTF8.GetString(buffer.GetBuffer(), 0, checked((int)buffer.Length));
            ValidateResponse(json, allowSplit: true);
            if (cachePath is not null)
            {
                try
                {
                    Directory.CreateDirectory(_cacheFolder!);
                    TrimCache(_cacheFolder!);
                    string temporary = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        await File.WriteAllTextAsync(temporary, json, cancellationToken);
                        File.Move(temporary, cachePath, true);
                    }
                    finally { if (File.Exists(temporary)) File.Delete(temporary); }
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    // Полученный ответ пригоден и без записи на диск.
                }
            }
            return new(json, _endpoint.ToString(), DateTimeOffset.UtcNow);
        }
        catch (HttpRequestException error) when (error.InnerException is System.Security.Authentication.AuthenticationException)
        {
            throw new HttpRequestException("Не удалось установить защищённое соединение с Overpass. Выберите другой сервер или откройте сохранённый JSON.", error);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SplitRequestException("Overpass не ответил вовремя. Повторите позднее или загрузите сохранённый JSON.");
        }
    }

    /// <summary>Удаляет устаревшие ответы и ограничивает число и суммарный размер сохраняемых записей.</summary>
    private static void TrimCache(string folder)
    {
        var files = new DirectoryInfo(folder).EnumerateFiles("*.json")
            .Where(f => f.Name.Length == 69 && f.Name[..64].All(Uri.IsHexDigit))
            .OrderByDescending(f => f.LastWriteTimeUtc).ToArray();
        long total = 0;
        for (int i = 0; i < files.Length; i++)
        {
            total += files[i].Length;
            if (i >= 15 || total > 32L * 1024 * 1024 || DateTime.UtcNow - files[i].LastWriteTimeUtc > TimeSpan.FromDays(7))
                files[i].Delete();
        }
    }

    /// <summary>Проверяет наличие массива элементов и отклоняет ответы Overpass с диагностикой ошибки.</summary>
    private static void ValidateResponse(string json, bool allowSplit = false)
    {
        using var doc = JsonDocument.Parse(json);
        if (allowSplit && doc.RootElement.ValueKind == JsonValueKind.Object &&
            doc.RootElement.TryGetProperty("remark", out var remark) && remark.ValueKind == JsonValueKind.String &&
            (remark.GetString()!.Contains("timed out", StringComparison.OrdinalIgnoreCase) ||
             remark.GetString()!.Contains("out of memory", StringComparison.OrdinalIgnoreCase)))
            throw new SplitRequestException("Overpass не успел подготовить карту или превысил лимит памяти. Уменьшите область.");
        if (doc.RootElement.ValueKind != JsonValueKind.Object || doc.RootElement.TryGetProperty("remark", out _) ||
            !doc.RootElement.TryGetProperty("elements", out var elements) || elements.ValueKind != JsonValueKind.Array)
            throw new FormatException("Сервер вернул ошибку или неполный ответ Overpass.");
    }
}

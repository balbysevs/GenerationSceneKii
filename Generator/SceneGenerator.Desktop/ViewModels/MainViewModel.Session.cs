using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.Input;
using SceneGenerator.Core.Configuration;
using SceneGenerator.Core.Models;
using SceneGenerator.OpenStreetMap;
using SceneGenerator.Serialization;
using SceneGenerator.Serialization.Dto;

namespace SceneGenerator.Desktop.ViewModels;

public partial class MainViewModel
{
    internal static string DataFolder => Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "SceneGeneratorKii");

    private sealed record ThreeDHeights(decimal? Scene, decimal? Kii, decimal? ObstacleMin, decimal? ObstacleMax);
    private sealed record Preferences(GenerationSettings? Generator, string? Solver, bool Dark, int Index,
        ThreeDHeights? Heights = null);
    private sealed record Entry(Scene Scene, SceneSourceDto Source, string? Original);
    private string? _sessionFolder;
    private Preferences? _preferences;
    private IReadOnlyList<Scene>? _savedList;
    private CancellationTokenSource? _delay;
    private Task _writer = Task.CompletedTask;

    internal async Task StartSessionAsync(string folder)
    {
        IsWorkingWithSettings = true;
        StatusText = "Восстановление проекта…";
        try
        {
            Directory.CreateDirectory(folder);
            var prefs = Path.Combine(folder, "preferences.json");
            if (File.Exists(prefs))
            try
            {
                _preferences = JsonSerializer.Deserialize<Preferences>(await File.ReadAllTextAsync(prefs));
                    if (_preferences?.Generator is { } generator) ApplySettings(generator);
                    if (!IsThreeD && _preferences?.Heights is { } heights)
                    {
                        if (heights.Scene is > 0) SceneHeight = heights.Scene;
                        if (heights.Kii is > 0) KiiHeight = heights.Kii;
                        if (heights.ObstacleMin is { } minHeight && heights.ObstacleMax is { } maxHeight
                            && minHeight > 0 && minHeight <= maxHeight)
                        {
                            ObstacleMinHeight = minHeight;
                            ObstacleMaxHeight = maxHeight;
                        }
                    }
                    if (_preferences?.Solver is { } solver) RadarPlacement.RestoreSettings(solver);
                    if (_preferences != null && Application.Current is { } app)
                {
                    IsDarkTheme = _preferences.Dark;
                    app.RequestedThemeVariant = IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
                }
            }
            catch (Exception ex) when (IsSceneFileError(ex) || ex is OverflowException)
            {
                _preferences = null;
                ErrorMessage = $"Не удалось прочитать прежние настройки. {ex.Message}";
            }
            var path = Path.Combine(folder, "project.zip");
            if (File.Exists(path))
            {
                var documents = await Task.Run(() =>
                {
                    using var archive = ZipFile.OpenRead(path);
                    var importer = new JsonSceneImporter();
                    return archive.Entries.Select(entry =>
                    {
                        using var reader = new StreamReader(entry.Open());
                        var doc = importer.Parse(reader.ReadToEnd());
                        return (doc, warning: CheckSolver(doc));
                    }).ToArray();
                });
                foreach (var (doc, warning) in documents)
                {
                    _sceneDocuments.Add(doc.Scene, doc);
                    if (warning != null) _warnings[doc.Scene] = warning;
                }
                Scenes = documents.Select(item => item.doc.Scene).ToArray();
                if (Scenes.Count > 0) SelectedScene = Scenes[Math.Clamp(_preferences?.Index ?? 0, 0, Scenes.Count - 1)];
            }
            StatusText = Scenes.Count == 0 ? "Готово к генерации" : $"Проект восстановлен. Сцен в списке {Scenes.Count}.";
        }
        catch (Exception ex) when (IsSceneFileError(ex) || ex is InvalidDataException or OverflowException)
        {
            ErrorMessage = $"Не удалось восстановить проект. {ex.Message}";
            StatusText = "Можно открыть сцены из файлов.";
        }
        finally
        {
            _savedList = Scenes;
            _sessionFolder = folder;
            IsWorkingWithSettings = false;
            PropertyChanged += ScheduleSave;
            RadarPlacement.PropertyChanged += ScheduleSave;
        }
    }

    private async void ScheduleSave(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is "StatusText" or "ErrorMessage" or "Status" or "Error" or "HasErrors") return;
        _delay?.Cancel();
        using var delay = new CancellationTokenSource();
        _delay = delay;
        try
        {
            await Task.Delay(500, delay.Token);
            if (!delay.IsCancellationRequested) await FlushSessionAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { ErrorMessage = $"Ошибка автосохранения. {ex.Message}"; }
        finally { if (_delay == delay) _delay = null; }
    }

    internal Task FlushSessionAsync()
    {
        _delay?.Cancel();
        if (_sessionFolder is not { } folder) return Task.CompletedTask;
        var settings = _preferences?.Generator;
        var heights = _preferences?.Heights;
        string? solver = _preferences?.Solver;
        try
        {
            var current = CreateSettings();
            if (new GenerationSettingsValidator().Validate(current).Count == 0)
            {
                settings = current;
                if (IsThreeD)
                    heights = new ThreeDHeights(SceneHeight, KiiHeight, ObstacleMinHeight, ObstacleMaxHeight);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or OverflowException) { }
        if (!IsThreeD && SceneHeight is > 0 && KiiHeight is > 0
            && ObstacleMinHeight is { } minH && ObstacleMaxHeight is { } maxH
            && minH > 0 && minH <= maxH)
        {
            heights = new ThreeDHeights(SceneHeight, KiiHeight, minH, maxH);
        }
        try { solver = RadarPlacement.CaptureSettings(); }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException) { }
        var list = Scenes;
        var prefs = _preferences = new Preferences(settings, solver, IsDarkTheme,
            SelectedScene == null ? 0 : list.TakeWhile(s => s != SelectedScene).Count(), heights);
        // Снимок ссылок делается в UI. Сжатие и запись больших сцен выполняются по очереди в фоне.
        var entries = list.Select(s => new Entry(s, GetSceneSource(s), _sceneDocuments.GetValueOrDefault(s)?.Json)).ToArray();
        return _writer = _writer.ContinueWith(_ =>
        {
            if (!ReferenceEquals(list, _savedList))
            {
                AtomicWrite(Path.Combine(folder, "project.zip"), stream =>
                {
                    using var archive = new ZipArchive(stream, ZipArchiveMode.Create, true);
                    for (int i = 0; i < entries.Length; i++)
                    {
                        var item = entries[i];
                        using var writer = new StreamWriter(archive.CreateEntry($"scene-{i:D6}.json", CompressionLevel.Fastest).Open());
                        writer.Write(item.Original ?? new JsonSceneExporter(item.Source).Serialize(item.Scene));
                    }
                });
                _savedList = list;
            }
            AtomicWrite(Path.Combine(folder, "preferences.json"), stream => JsonSerializer.Serialize(stream, prefs));
        }, TaskScheduler.Default);
    }

    internal static void AtomicWrite(string path, Action<Stream> write)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = File.Create(temporary)) write(stream);
            File.Move(temporary, path, true);
        }
        finally { File.Delete(temporary); }
    }

    [RelayCommand]
    private async Task DemoAsync()
    {
        if (!CanEditSettings) return;
        IsWorkingWithSettings = true;
        StatusText = "Открытие демонстрационных сцен…";
        try
        {
            string folder = Path.Combine(AppContext.BaseDirectory, "Examples");
            var document = await new OsmImportService(new FileOsmDataProvider(
                Path.Combine(folder, "territory-demo.osm-project.json"))).LoadAsync(new());
            var project = document.SavedProject!;
            var ids = project.EffectiveKiiIds.Concat(document.Buildings
                .Where(b => !project.Selections.Any(s => s.Id == b.Id && !s.Included)).Select(b => b.Id))
                .Distinct().Take(2).ToArray();
            var osm = new OsmSceneSource(document, ids, project.Selections).GetScenes().Single();
            _sceneSources[osm] = new SceneSourceDto { Type = "openstreetmap", Latitude = document.Options.Latitude,
                Longitude = document.Options.Longitude };
            var examples = new List<Scene> { osm };
            foreach (string file in new[] { "scene-2d.json", "scene-3d.json" })
            {
                var doc = new JsonSceneImporter().Parse(await File.ReadAllTextAsync(Path.Combine(folder, file)));
                _sceneDocuments.Add(doc.Scene, doc);
                examples.Add(doc.Scene);
            }
            Scenes = Scenes.Concat(examples).ToArray();
            SelectedScene = osm;
            ErrorMessage = "";
            StatusText = "Добавлены примеры 2D, 3D и учебная территория OSM с двумя КИИ.";
        }
        catch (Exception ex) when (IsSceneFileError(ex)) { ErrorMessage = ex.Message; StatusText = "Не удалось открыть примеры."; }
        finally { IsWorkingWithSettings = false; }
    }
}

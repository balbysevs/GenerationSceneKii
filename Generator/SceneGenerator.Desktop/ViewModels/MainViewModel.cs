using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RadarPlacement.Core;
using SceneGenerator.Core.Configuration;
using SceneGenerator.Core.Contracts;
using SceneGenerator.Core.Generation;
using SceneGenerator.Core.Geometry;
using SceneGenerator.Core.Models;
using SceneGenerator.Desktop.Services;
using SceneGenerator.Serialization;
using SceneGenerator.Serialization.Dto;

namespace SceneGenerator.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeButtonText))]
    private bool _isDarkTheme;

    public string ThemeButtonText => IsDarkTheme ? "Светлая тема" : "Тёмная тема";

    [ObservableProperty]
    private bool _isThreeD;

    [ObservableProperty]
    private decimal? _sceneLength = 10000m;

    [ObservableProperty]
    private decimal? _sceneWidth = 10000m;

    [ObservableProperty]
    private decimal? _sceneHeight = 40m;

    [ObservableProperty]
    private decimal? _kiiLength = 200m;

    [ObservableProperty]
    private decimal? _kiiWidth = 100m;

    [ObservableProperty]
    private decimal? _kiiHeight = 20m;

    [ObservableProperty]
    private decimal? _obstacleCount = 20m;

    [ObservableProperty]
    private decimal? _obstacleMinLength = 20m;

    [ObservableProperty]
    private decimal? _obstacleMaxLength = 100m;

    [ObservableProperty]
    private decimal? _obstacleMinWidth = 20m;

    [ObservableProperty]
    private decimal? _obstacleMaxWidth = 100m;

    [ObservableProperty]
    private decimal? _obstacleMinHeight = 3m;

    [ObservableProperty]
    private decimal? _obstacleMaxHeight = 40m;

    [ObservableProperty]
    private decimal? _distanceToNearestObstacle = 500m;

    [ObservableProperty]
    private decimal? _minDistanceBetweenObstacles = 30m;

    [ObservableProperty]
    private decimal? _sceneCount = 10m;

    [ObservableProperty]
    private decimal? _seed = 12345m;

    private readonly IOutputFolderPicker? _outputFolderPicker;
    private readonly IConfirmationService? _confirmationService;
    private readonly ISettingsFilePicker? _settingsFilePicker;
    private readonly IGenerationSettingsReader _settingsReader = new JsonGenerationSettingsReader();
    private readonly IGenerationSettingsWriter _settingsWriter = new JsonGenerationSettingsWriter();
    private Dictionary<Scene, SceneSourceDto> _sceneSources = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditSettings))]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand), nameof(SaveSelectedCommand), nameof(SaveAllCommand),
        nameof(DeleteSelectedCommand), nameof(ClearScenesCommand),
        nameof(LoadSettingsCommand), nameof(SaveSettingsCommand), nameof(ImportOsmCommand), nameof(OpenSceneFilesCommand))]
    private bool _isGenerating;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditSettings))]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand), nameof(SaveSelectedCommand), nameof(SaveAllCommand),
        nameof(DeleteSelectedCommand), nameof(ClearScenesCommand),
        nameof(LoadSettingsCommand), nameof(SaveSettingsCommand), nameof(ImportOsmCommand), nameof(OpenSceneFilesCommand))]
    private bool _isSaving;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditSettings))]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand), nameof(SaveSelectedCommand), nameof(SaveAllCommand),
        nameof(DeleteSelectedCommand), nameof(ClearScenesCommand),
        nameof(LoadSettingsCommand), nameof(SaveSettingsCommand), nameof(ImportOsmCommand), nameof(OpenSceneFilesCommand))]
    private bool _isConfirming;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditSettings))]
    [NotifyCanExecuteChangedFor(nameof(GenerateCommand), nameof(SaveSelectedCommand), nameof(SaveAllCommand),
        nameof(DeleteSelectedCommand), nameof(ClearScenesCommand),
        nameof(LoadSettingsCommand), nameof(SaveSettingsCommand), nameof(ImportOsmCommand), nameof(OpenSceneFilesCommand))]
    private bool _isWorkingWithSettings;

    public bool CanEditSettings => !IsGenerating && !IsSaving && !IsConfirming && !IsWorkingWithSettings;
    private bool CanUseSettingsFiles => _settingsFilePicker is not null && CanEditSettings;
    private bool CanGenerate => CanEditSettings;
    private bool CanSaveAll => _outputFolderPicker is not null && CanEditSettings && Scenes.Count > 0;
    private bool CanSaveSelected => CanSaveAll && SelectedScene is not null && Scenes.Contains(SelectedScene);
    private bool CanClearScenes => _confirmationService is not null && CanEditSettings && Scenes.Count > 0;
    private bool CanDeleteSelected => CanClearScenes && SelectedScene is not null && Scenes.Contains(SelectedScene);

    [ObservableProperty]
    private string _statusText = "Готово к генерации";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrors))]
    private string _errorMessage = string.Empty;

    [ObservableProperty] private string? _exportFolder;
    public bool HasErrors => !string.IsNullOrEmpty(ErrorMessage);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveSelectedCommand), nameof(SaveAllCommand),
        nameof(DeleteSelectedCommand), nameof(ClearScenesCommand), nameof(PreviousSceneCommand), nameof(NextSceneCommand))]
    private IReadOnlyList<Scene> _scenes = Array.Empty<Scene>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedSceneSummary))]
    [NotifyCanExecuteChangedFor(nameof(SaveSelectedCommand), nameof(DeleteSelectedCommand),
        nameof(PreviousSceneCommand), nameof(NextSceneCommand))]
    private Scene? _selectedScene;

    public string SelectedSceneSummary
    {
        get
        {
            if (SelectedScene is not { } scene) return "Откройте или сгенерируйте сцену.";
            var source = GetSceneSource(scene);
            var name = source.Type switch { "openstreetmap" => "© OpenStreetMap contributors",
                "generated" => "Генератор", _ => "Вручную" };
            var size = scene.Bounds.Size;
            string height = scene.Mode == SceneMode.ThreeD
                ? $"  ·  Высота до {scene.Objects.Max(o => o.Geometry.BaseElevation + o.Geometry.Height) - scene.Bounds.BaseElevation:0.##} м" : "";
            string time = source.ElapsedSeconds is double seconds
                ? (seconds < .01 ? "  ·  < 0,01 с" : $"  ·  {seconds:0.00} с") : "";
            return $"{name}  ·  {size.Length:0.##} × {size.Width:0.##} м  ·  {size.Length * size.Width / 1e6:0.####} км²{time}\n" +
                $"Зданий {scene.Objects.Count}  ·  КИИ {scene.KiiObjects.Count}  ·  Помех {scene.Objects.Count - scene.KiiObjects.Count}{height}";
        }
    }

    [ObservableProperty] private SceneGenerator.OpenStreetMap.LocalCoordinateProjector? _projector;

    public ScenePlacementViewModel RadarPlacement { get; }

    private bool CanSelectPreviousScene() => Scenes.Count > 1 && SelectedScene is not null &&
        !ReferenceEquals(SelectedScene, Scenes[0]);
    private bool CanSelectNextScene() => Scenes.Count > 0 && !ReferenceEquals(SelectedScene, Scenes[^1]);

    [RelayCommand(CanExecute = nameof(CanSelectPreviousScene))]
    private void PreviousScene() => MoveSelection(-1);

    [RelayCommand(CanExecute = nameof(CanSelectNextScene))]
    private void NextScene() => MoveSelection(1);

    private void MoveSelection(int offset)
    {
        int index = 0;
        while (index < Scenes.Count && !ReferenceEquals(Scenes[index], SelectedScene)) index++;
        if (index == Scenes.Count && SelectedScene is null) index = -1;
        int next = index + offset;
        if (next >= 0 && next < Scenes.Count) SelectedScene = Scenes[next];
    }

    public MainViewModel() : this(outputFolderPicker: null, placementService: null)
    {
    }

    private MainViewModel(IOutputFolderPicker? outputFolderPicker, IScenePlacementService? placementService,
        IConfirmationService? confirmationService = null, ISettingsFilePicker? settingsFilePicker = null,
        ISettingsFilePicker? solverSettingsPicker = null)
    {
        _outputFolderPicker = outputFolderPicker;
        _confirmationService = confirmationService;
        _settingsFilePicker = settingsFilePicker;
        RadarPlacement = new ScenePlacementViewModel(
            placementService ?? new ScenePlacementService(new RadarPlacementSolver2D(), new RadarPlacementSolver3D()), outputFolderPicker,
            solverSettingsPicker ?? settingsFilePicker, confirmationService, GetPlacementSource);
        RadarPlacement.Exported += folder => ExportFolder = folder;
        RadarPlacement.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(ScenePlacementViewModel.Status)) return;
            if (!string.IsNullOrEmpty(RadarPlacement.Status))
                StatusText = RadarPlacement.Status;
            else if (RadarPlacement.HasError)
                StatusText = "Расчёт не выполнен.";
        };
        IsDarkTheme = Application.Current?.ActualThemeVariant == ThemeVariant.Dark;
    }

    public MainViewModel(IOutputFolderPicker outputFolderPicker)
        : this(outputFolderPicker ?? throw new ArgumentNullException(nameof(outputFolderPicker)), placementService: null)
    {
    }

    partial void OnScenesChanged(IReadOnlyList<Scene> value)
    {
        var retained = value.ToHashSet();
        foreach (var scene in _sceneDocuments.Keys.Where(scene => !retained.Contains(scene)).ToArray())
            _sceneDocuments.Remove(scene);
        foreach (var scene in _warnings.Keys.Where(s => !retained.Contains(s)).ToArray()) _warnings.Remove(scene);
        RadarPlacement.RetainScenes(value);
    }

    partial void OnSelectedSceneChanged(Scene? value)
    {
        var source = value is null ? default : GetPlacementSource(value);
        Projector = null;
        if (value != null && source.Source is { Type: "openstreetmap", Latitude: double lat, Longitude: double lon })
        {
            try { Projector = new(new() { Latitude = lat, Longitude = lon, Length = value.Bounds.Size.Length,
                Width = value.Bounds.Size.Width }); }
            catch (ArgumentException) { /* Старый файл без корректной геопривязки остаётся доступен в метрах. */ }
        }
        RadarPlacement.SelectScene(value, source.Source, source.OriginalJson, source.Unbounded,
            value == null ? null : _warnings.GetValueOrDefault(value));
    }

    private (SceneSourceDto Source, string? OriginalJson, bool Unbounded) GetPlacementSource(Scene scene)
    {
        var document = _sceneDocuments.GetValueOrDefault(scene);
        return (GetSceneSource(scene), document?.Json, document?.Unbounded == true);
    }

    private SceneSourceDto GetSceneSource(Scene scene) =>
        _sceneDocuments.GetValueOrDefault(scene)?.Source
        ?? _sceneSources.GetValueOrDefault(scene)
        ?? new SceneSourceDto { Type = "manual" };

    public MainViewModel(IOutputFolderPicker outputFolderPicker, IConfirmationService confirmationService)
        : this(outputFolderPicker)
    {
        ArgumentNullException.ThrowIfNull(confirmationService);
        _confirmationService = confirmationService;
    }

    public MainViewModel(IOutputFolderPicker outputFolderPicker, IConfirmationService confirmationService,
        ISettingsFilePicker settingsFilePicker)
        : this(outputFolderPicker ?? throw new ArgumentNullException(nameof(outputFolderPicker)), placementService: null,
            confirmationService ?? throw new ArgumentNullException(nameof(confirmationService)),
            settingsFilePicker ?? throw new ArgumentNullException(nameof(settingsFilePicker)))
    {
    }

    [RelayCommand(CanExecute = nameof(CanUseSettingsFiles))]
    private async Task LoadSettingsAsync()
    {
        if (!CanUseSettingsFiles) return;
        IsWorkingWithSettings = true;
        ErrorMessage = string.Empty;
        try
        {
            string? path = await _settingsFilePicker!.PickOpenFileAsync();
            if (path is null)
            {
                StatusText = "Загрузка настроек отменена.";
                return;
            }

            StatusText = "Загрузка настроек…";
            GenerationSettings settings = await Task.Run(() => _settingsReader.Read(path));
            ApplySettings(settings);
            StatusText = $"Настройки загружены: {Path.GetFullPath(path)}. Для создания сцен нажмите «Сгенерировать».";
        }
        catch (OverflowException)
        {
            ErrorMessage = "Одно из значений слишком велико для поля ввода.";
            StatusText = "Не удалось загрузить настройки. Прежние параметры сохранены.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or FormatException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            ErrorMessage = error.Message;
            StatusText = "Не удалось загрузить настройки. Прежние параметры сохранены.";
        }
        finally
        {
            IsWorkingWithSettings = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseSettingsFiles))]
    private async Task SaveSettingsAsync()
    {
        if (!CanUseSettingsFiles) return;
        ErrorMessage = string.Empty;
        GenerationSettings settings;
        try
        {
            settings = CreateSettings();
            IReadOnlyList<string> errors = new GenerationSettingsValidator().Validate(settings);
            if (errors.Count > 0)
            {
                ErrorMessage = string.Join(Environment.NewLine, errors);
                StatusText = "Проверьте параметры перед сохранением настроек.";
                return;
            }
        }
        catch (ArgumentException error)
        {
            ErrorMessage = error.Message;
            StatusText = "Проверьте параметры перед сохранением настроек.";
            return;
        }

        IsWorkingWithSettings = true;
        try
        {
            string? path = await _settingsFilePicker!.PickSaveFileAsync();
            if (path is null)
            {
                StatusText = "Сохранение настроек отменено.";
                return;
            }

            bool overwrite = File.Exists(path);
            if (overwrite && (_confirmationService is null ||
                !await _confirmationService.ConfirmAsync("Заменить файл настроек?",
                    $"Файл «{Path.GetFileName(path)}» уже существует. Заменить его текущими настройками?")))
            {
                StatusText = "Сохранение настроек отменено. Существующий файл сохранён.";
                return;
            }

            StatusText = "Сохранение настроек…";
            await Task.Run(() => _settingsWriter.Write(settings, path, overwrite));
            StatusText = $"Настройки сохранены: {Path.GetFullPath(path)}";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            ErrorMessage = error.Message;
            StatusText = "Не удалось сохранить настройки.";
        }
        finally
        {
            IsWorkingWithSettings = false;
        }
    }

    private void ApplySettings(GenerationSettings settings)
    {

        decimal nearestDistance = (decimal)settings.DistanceToNearestObstacle;
        SceneLength = (decimal)settings.SceneSize.Length;
        SceneWidth = (decimal)settings.SceneSize.Width;
        KiiLength = (decimal)settings.KiiSize.Length;
        KiiWidth = (decimal)settings.KiiSize.Width;
        ObstacleMinLength = (decimal)settings.ObstacleSizes.Length.Min;
        ObstacleMaxLength = (decimal)settings.ObstacleSizes.Length.Max;
        ObstacleMinWidth = (decimal)settings.ObstacleSizes.Width.Min;
        ObstacleMaxWidth = (decimal)settings.ObstacleSizes.Width.Max;
        ObstacleCount = settings.ObstacleCount;
        DistanceToNearestObstacle = nearestDistance;
        MinDistanceBetweenObstacles = (decimal)settings.MinDistanceBetweenObstacles;
        SceneCount = settings.SceneCount;
        Seed = settings.Seed;
        IsThreeD = settings.Mode == SceneMode.ThreeD;
        if (IsThreeD)
        {
            SceneHeight = (decimal)settings.SceneSize.Height;
            KiiHeight = (decimal)settings.KiiSize.Height;
            ObstacleMinHeight = (decimal)settings.ObstacleSizes.Height.Min;
            ObstacleMaxHeight = (decimal)settings.ObstacleSizes.Height.Max;
        }

    }

    [RelayCommand]
    private void ToggleTheme()
    {
        if (Application.Current is not { } app)
        {
            return;
        }

        IsDarkTheme = !IsDarkTheme;
        app.RequestedThemeVariant = IsDarkTheme ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    [RelayCommand(CanExecute = nameof(CanGenerate))]
    private async Task GenerateAsync()
    {
        if (!CanGenerate) return;
        ErrorMessage = string.Empty;
        GenerationSettings settings;
        try
        {
            settings = CreateSettings();
            IReadOnlyList<string> errors = new GenerationSettingsValidator().Validate(settings);
            if (errors.Count > 0)
            {
                ErrorMessage = string.Join(Environment.NewLine, errors);
                StatusText = "Проверьте параметры генерации.";
                return;
            }
        }
        catch (ArgumentException error)
        {
            ErrorMessage = error.Message;
            StatusText = "Проверьте параметры генерации.";
            return;
        }

        IsGenerating = true;
        StatusText = "Генерация сцен…";
        try
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            GeneratedSceneSource generatedSource = new(settings);
            ISceneSource sceneSource = generatedSource;
            IProgress<int> progress = new Progress<int>(n =>
            {
                if (IsGenerating) StatusText = $"Генерация сцены {n} из {settings.SceneCount}…";
            });
            Scene[] generatedScenes = await Task.Run(() =>
            {

                var scenes = new List<Scene>(settings.SceneCount);
                foreach (Scene scene in sceneSource.GetScenes())
                {
                    scenes.Add(scene);
                    if (scenes.Count % Math.Max(1, settings.SceneCount / 100) == 0) progress.Report(scenes.Count);
                }
                return scenes.ToArray();
            });

            timer.Stop();
            _sceneSources = generatedScenes.Select((scene, index) => (scene, source: new SceneSourceDto
            {
                Type = "generated",
                Seed = generatedSource.Seed,
                ElapsedSeconds = timer.Elapsed.TotalSeconds,
                SequenceIndex = index + 1
            })).ToDictionary(item => item.scene, item => item.source);
            Scenes = Array.AsReadOnly(generatedScenes);
            SelectedScene = Scenes.FirstOrDefault();
            StatusText = $"Сгенерировано сцен: {Scenes.Count} за {timer.Elapsed.TotalSeconds:0.00} с. Seed: {generatedSource.Seed}.";
        }
        catch (InvalidOperationException error)
        {
            ErrorMessage = error.Message;
            StatusText = "Не удалось сгенерировать сцены. Предыдущий результат сохранён.";
        }
        finally
        {
            IsGenerating = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveSelected))]
    private Task SaveSelectedAsync() => SaveScenesAsync(saveAll: false);

    [RelayCommand(CanExecute = nameof(CanSaveAll))]
    private Task SaveAllAsync() => SaveScenesAsync(saveAll: true);

    private async Task SaveScenesAsync(bool saveAll)
    {
        if (_outputFolderPicker is null || !(saveAll ? CanSaveAll : CanSaveSelected)) return;


        Scene[] allScenes = Scenes.ToArray();
        Scene[] scenes = saveAll ? allScenes : new[] { SelectedScene! };
        var exports = scenes.Select(scene =>
        {
            SceneSourceDto source = GetSceneSource(scene);
            int index = _sceneDocuments.Count == 0 && source.SequenceIndex is int sequence
                ? sequence : Array.IndexOf(allScenes, scene) + 1;
            return (Scene: scene, Source: source, Json: _sceneDocuments.GetValueOrDefault(scene)?.Json, FileName: $"scene-{index:D6}.json");
        }).ToArray();

        IsSaving = true;
        ErrorMessage = string.Empty;
        int savedCount = 0;
        string? outputFolder = null;
        try
        {
            string? chosen = null;
            if (!saveAll && _outputFolderPicker is IExportFilePicker picker)
            {
                chosen = await picker.PickJsonAsync(exports[0].FileName);
                outputFolder = chosen == null ? null : Path.GetDirectoryName(chosen);
            }
            else outputFolder = await _outputFolderPicker.PickFolderAsync();
            if (outputFolder is null)
            {
                StatusText = "Сохранение отменено.";
                return;
            }

            outputFolder = Path.GetFullPath(outputFolder);
            StatusText = "Сохранение сцен…";
            string? lastFile = null;
            await Task.Run(async () =>
            {
                foreach (var item in exports)
                {
                    string path = chosen ?? GetAvailableScenePath(outputFolder, item.FileName);
                    string json = item.Json ?? new JsonSceneExporter(item.Source).Serialize(item.Scene);
                    if (chosen != null) await ExportFiles.SaveAsAsync(path, temp => File.WriteAllTextAsync(temp, json));
                    else JsonSceneExporter.ExportJson(json, path);
                    lastFile = path;
                    savedCount++;
                }
            });
            ExportFolder = outputFolder;
            StatusText = savedCount == 1
                ? $"Сцена сохранена: {lastFile}"
                : $"Сохранено сцен: {savedCount}. Папка: {outputFolder}";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            ErrorMessage = error.Message;
            StatusText = $"Сохранено сцен: {savedCount} из {exports.Length}." +
                (outputFolder is null ? string.Empty : $" Папка: {outputFolder}");
        }
        finally
        {
            IsSaving = false;
        }
    }

    /// <summary>Подбирает свободное имя копии. Экспортёр дополнительно запрещает перезапись при записи файла.</summary>
    private static string GetAvailableScenePath(string folder, string fileName)
    {
        string path = Path.Combine(folder, fileName);
        string stem = Path.GetFileNameWithoutExtension(fileName);
        for (int copy = 2; File.Exists(path) || Directory.Exists(path); copy++)
            path = Path.Combine(folder, $"{stem} ({copy}).json");
        return path;
    }

    [RelayCommand(CanExecute = nameof(CanDeleteSelected))]
    private Task DeleteSelectedAsync() => RemoveScenesAsync(removeAll: false);

    [RelayCommand(CanExecute = nameof(CanClearScenes))]
    private Task ClearScenesAsync() => RemoveScenesAsync(removeAll: true);

    private async Task RemoveScenesAsync(bool removeAll)
    {
        if (_confirmationService is null || !(removeAll ? CanClearScenes : CanDeleteSelected)) return;
        IReadOnlyList<Scene> originalList = Scenes;
        Scene? selected = SelectedScene;
        int selectedIndex = selected is null ? -1 : Array.IndexOf(originalList.ToArray(), selected);
        string title = removeAll ? "Очистить список сцен?" : "Удалить сцену?";
        string message = (removeAll
            ? $"Удалить все сцены из текущего списка ({originalList.Count})?"
            : $"Удалить сцену «{selected!.Id}» из текущего списка?")
            + Environment.NewLine + "Сохранённые JSON-файлы останутся в своих папках.";

        IsConfirming = true;
        ErrorMessage = string.Empty;
        try
        {
            if (!await _confirmationService.ConfirmAsync(title, message))
            {
                StatusText = "Удаление отменено.";
                return;
            }
            if (!ReferenceEquals(originalList, Scenes))
            {
                StatusText = "Список сцен изменился. Повторите удаление.";
                return;
            }

            if (removeAll)
            {
                SelectedScene = null;
                Scenes = Array.Empty<Scene>();
                _sceneSources.Clear();
                StatusText = $"Список очищен. Удалено сцен: {originalList.Count}.";
            }
            else
            {
                Scene[] remaining = originalList.Where(scene => !ReferenceEquals(scene, selected)).ToArray();
                _sceneSources.Remove(selected!);
                Scenes = Array.AsReadOnly(remaining);
                SelectedScene = remaining.Length == 0 ? null : remaining[Math.Min(selectedIndex, remaining.Length - 1)];
                StatusText = $"Сцена «{selected!.Id}» удалена из списка. Осталось: {Scenes.Count}.";
            }
        }
        catch (InvalidOperationException error)
        {
            ErrorMessage = error.Message;
            StatusText = "Не удалось открыть подтверждение удаления.";
        }
        finally
        {
            IsConfirming = false;
        }
    }

    private GenerationSettings CreateSettings()
    {
        return new GenerationSettings
        {
            Mode = IsThreeD ? SceneMode.ThreeD : SceneMode.TwoD,
            SceneSize = new Size3D(
                (double)Required(SceneLength, "Длина сцены"),
                (double)Required(SceneWidth, "Ширина сцены"),
                IsThreeD ? (double)Required(SceneHeight, "Высота сцены") : 0),
            KiiSize = new Size3D(
                (double)Required(KiiLength, "Длина КИИ"),
                (double)Required(KiiWidth, "Ширина КИИ"),
                IsThreeD ? (double)Required(KiiHeight, "Высота КИИ") : 0),
            ObstacleSizes = new ObstacleSizeRanges(
                ReadRange(ObstacleMinLength, ObstacleMaxLength, "Длина помех"),
                ReadRange(ObstacleMinWidth, ObstacleMaxWidth, "Ширина помех"),
                IsThreeD
                    ? ReadRange(ObstacleMinHeight, ObstacleMaxHeight, "Высота помех")
                    : new DoubleRange(0, 0)),
            ObstacleCount = ReadInteger(ObstacleCount, "Количество помех"),
            DistanceToNearestObstacle = (double)Required(DistanceToNearestObstacle, "Расстояние до ближайшей помехи"),
            MinDistanceBetweenObstacles = (double)Required(MinDistanceBetweenObstacles, "Минимальное расстояние между помехами"),
            SceneCount = ReadInteger(SceneCount, "Количество сцен"),
            Seed = Seed is null ? null : ReadInteger(Seed, "Seed")
        };
    }

    private static decimal Required(decimal? value, string label)
    {
        return value ?? throw new ArgumentException($"Заполните поле «{label}».");
    }

    private static int ReadInteger(decimal? value, string label)
    {
        decimal number = Required(value, label);
        if (number != decimal.Truncate(number) || number < int.MinValue || number > int.MaxValue)
        {
            throw new ArgumentException($"Поле «{label}» должно содержать целое число в пределах типа int.");
        }

        return (int)number;
    }

    private static DoubleRange ReadRange(decimal? min, decimal? max, string label)
    {
        decimal minimum = Required(min, $"{label}: минимум");
        decimal maximum = Required(max, $"{label}: максимум");
        if (minimum > maximum)
        {
            throw new ArgumentException($"{label}: минимум не должен превышать максимум.");
        }

        return new DoubleRange((double)minimum, (double)maximum);
    }
}

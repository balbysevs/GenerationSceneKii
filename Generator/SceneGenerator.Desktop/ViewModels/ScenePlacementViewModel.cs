using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RadarPlacement.Core;
using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;
using SceneGenerator.Core.Models;
using SceneGenerator.Desktop.Services;
using SceneGenerator.Serialization.Dto;

namespace SceneGenerator.Desktop.ViewModels;

public partial class ScenePlacementViewModel : ViewModelBase
{
    internal event Action<string>? Exported;
    private readonly IScenePlacementService _service;
    private readonly IOutputFolderPicker? _folderPicker;
    private readonly ISettingsFilePicker? _settingsPicker;
    private readonly IConfirmationService? _confirmation;
    private readonly Func<Scene, (SceneSourceDto Source, string? OriginalJson, bool Unbounded)>? _getSource;

    public ScenePlacementViewModel(IScenePlacementService service, IOutputFolderPicker? folderPicker,
        ISettingsFilePicker? settingsPicker = null, IConfirmationService? confirmation = null,
        Func<Scene, (SceneSourceDto Source, string? OriginalJson, bool Unbounded)>? getSource = null)
    {
        _service = service;
        _folderPicker = folderPicker;
        _settingsPicker = settingsPicker;
        _confirmation = confirmation;
        _getSource = getSource;
    }

    private Scene? _scene;
    private string? _warning;
    private SceneSourceDto? _source;
    private string? _originalJson;
    private bool _requiresOpenSky;
    private bool _requestedOpenSky = true;
    private bool _loadedSpatialSettings;
    private readonly SolverSettingsJson _settingsJson = new();
    private DiscretizationSettings2D _discretization = new();
    private readonly Dictionary<Scene, ScenePlacement> _results = new(ReferenceEqualityComparer.Instance);

    [ObservableProperty]
    private decimal? _radarCount = 1;

    [ObservableProperty]
    private decimal? _radius = 3000;

    [ObservableProperty]
    private decimal? _candidateStep = 100;

    [ObservableProperty]
    private decimal? _coverageStep = 100;

    private decimal? _boundedVerticalStep = 10;
    private decimal? _openSkyVerticalStep = 400;

    [ObservableProperty]
    private decimal? _towerStep = 10;

    [ObservableProperty]
    private decimal? _towerPrice = new SpatialSettings().TowerCostAt30Meters;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RadarDetails))]
    private int _selectedRadarIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VerticalStep))]
    private bool _openSky = true;

    [ObservableProperty]
    private bool _includeCoverageGrid;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CalculateCommand), nameof(SaveCommand),
        nameof(LoadSolverSettingsCommand), nameof(SaveSolverSettingsCommand), nameof(CalculateBatchCommand), nameof(SaveBatchCommand))]
    [NotifyPropertyChangedFor(nameof(CanEditParameters))]
    private bool _isCalculating;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CalculateCommand), nameof(SaveCommand),
        nameof(LoadSolverSettingsCommand), nameof(SaveSolverSettingsCommand), nameof(CalculateBatchCommand), nameof(SaveBatchCommand))]
    [NotifyPropertyChangedFor(nameof(CanEditParameters))]
    private bool _isSaving;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(HasExportableResults), nameof(ResultSummary), nameof(PlanarPlacement), nameof(SpatialPlacement),
        nameof(RadarOptions), nameof(RadarDetails), nameof(SpatialRadioShadowSourceCount))]
    private ScenePlacement? _placement;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string _status = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _error = string.Empty;

    public decimal? VerticalStep
    {
        get => OpenSky ? _openSkyVerticalStep : _boundedVerticalStep;
        set
        {
            if (OpenSky) SetProperty(ref _openSkyVerticalStep, value);
            else SetProperty(ref _boundedVerticalStep, value);
        }
    }

    public bool CanToggleOpenSky => !_requiresOpenSky;
    public IReadOnlyList<string> RadarOptions => new[] { "Все радары" }
        .Concat(Enumerable.Range(1, PlanarPlacement?.Result.Radars.Count ?? SpatialPlacement?.Result.Radars.Count ?? 0)
            .Select(number => $"Радар {number}")).ToArray();

    public int SpatialRadioShadowSourceCount => SpatialPlacement?.Result.Radars.Count ?? 0;

    partial void OnPlacementChanged(ScenePlacement? value) => SelectedRadarIndex = 0;

    public bool CanEditParameters => !IsCalculating && !IsSaving;
    public bool HasResult => Placement is not null;
    public bool IsSpatialScene => _scene?.Mode == SceneMode.ThreeD;
    public bool ShowSpatialSettings => IsSpatialScene || _scenes.Any(scene => scene.Mode == SceneMode.ThreeD)
        || (_scene is null && _loadedSpatialSettings);
    public ScenePlacement2D? PlanarPlacement => Placement as ScenePlacement2D;
    public ScenePlacement3D? SpatialPlacement => Placement as ScenePlacement3D;
    public bool HasError => Error.Length > 0;
    public bool HasStatus => Status.Length > 0;
    public string RadarDetails
    {
        get
        {
            if (SpatialPlacement is { } spatial)
                return string.Join("\n", spatial.Result.Radars.Select((r, i) =>
                    (Index: i, Text: $"Радар {i + 1} · КИИ {r.RoofIndex + 1} · X {r.Position.X:0.##}, Y {r.Position.Y:0.##}, Z {r.Position.Z:0.##} м\n"
                        + $"Вышка {r.TowerHeight:0.##} м · {r.TowerCost:N2} ₽"))
                    .Where(r => SelectedRadarIndex <= 0 || r.Index + 1 == SelectedRadarIndex).Select(r => r.Text));
            if (PlanarPlacement is { } planar)
                return string.Join("\n", planar.Result.Radars.Select((r, i) =>
                    (Index: i, Text: $"Радар {i + 1} · КИИ {r.RoofIndex + 1} · X {r.Position.X:0.##}, Y {r.Position.Y:0.##} м"))
                    .Where(r => SelectedRadarIndex <= 0 || r.Index + 1 == SelectedRadarIndex).Select(r => r.Text));
            return string.Empty;
        }
    }
    public string SceneAvailability => _scene switch
    {
        _ when _warning != null => "Расчёт недоступен. " + _warning,
        null => "Выберите сцену из списка справа.",
        { KiiObjects.Count: 0 } => "Для расчёта выберите хотя бы одно здание КИИ.",
        _ => $"{_scene.Id} · {(IsSpatialScene ? "3D" : "2D")}"
    };

    public string ResultSummary
    {
        get
        {
            if (SpatialPlacement is { Result: { } spatial }) return DescribeSpatialResult(spatial);
            if (PlanarPlacement?.Result is not { } result) return string.Empty;
            string coverage = result.Coverage.CoveragePercent is double percent
                ? $"Общее покрытие {percent:0.##}% · {result.Coverage.CoveredArea:N0} м²"
                : "В сетке нет наблюдаемых ячеек.";
            return $"{coverage}\nРадаров {result.Radars.Count} · радиус {result.RadarSettings.Radius:0.##} м\n"
                + $"Шаг позиций {result.Discretization.CandidateStep:0.##} м · шаг сетки {result.Discretization.CoverageStep:0.##} м";
        }
    }

    /// <summary>Отменяет расчёт прежней сцены, восстанавливает подходящий результат и учитывает отсутствие верхней границы.</summary>
    internal void SelectScene(Scene? scene, SceneSourceDto? source, string? originalJson = null, bool unbounded = false, string? warning = null)
    {
        if (ReferenceEquals(_scene, scene)) return;

        CalculateCommand.Cancel();
        _scene = scene;
        _warning = warning;
        _originalJson = originalJson;
        if (!_requiresOpenSky) _requestedOpenSky = OpenSky;
        _requiresOpenSky = unbounded;
        OpenSky = unbounded || _requestedOpenSky;
        OnPropertyChanged(nameof(CanToggleOpenSky));
        _source = scene is null ? null : source ?? new SceneSourceDto { Type = "manual" };
        Placement = scene is null ? null : _results.GetValueOrDefault(scene);
        Status = Error = string.Empty;
        OnPropertyChanged(nameof(SceneAvailability));
        OnPropertyChanged(nameof(ShowSpatialSettings));
        CalculateCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Сбрасывает выбранную сцену и сохранённый в памяти результат при их удалении из списка.</summary>
    internal void RetainScenes(IReadOnlyList<Scene> scenes)
    {
        CalculateBatchCommand.Cancel();
        _scenes = scenes;
        var retained = new HashSet<Scene>(scenes, ReferenceEqualityComparer.Instance);
        foreach (var removed in _results.Keys.Where(scene => !retained.Contains(scene)).ToArray())
            _results.Remove(removed);
        if (_scene is { } current && !retained.Contains(current)) SelectScene(null, null);
        CalculateBatchCommand.NotifyCanExecuteChanged();
        SaveBatchCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(IsBatchAvailable));
        OnPropertyChanged(nameof(HasBatchResults));
        OnPropertyChanged(nameof(HasExportableResults));
        OnPropertyChanged(nameof(ShowSpatialSettings));
    }

    private bool CanCalculate() => CanEditParameters && _warning == null && _scene is { KiiObjects.Count: > 0 };
    private bool CanSave() => CanEditParameters && _folderPicker is not null && Placement is not null;

    [RelayCommand(CanExecute = nameof(CanCalculate))]
    /// <summary>Запускает расчёт с прогрессом и заменяет отображаемый результат после успешного завершения.</summary>
    private async Task CalculateAsync(CancellationToken cancellationToken)
    {
        if (!CanCalculate() || _scene is not { } scene) return;

        IsCalculating = true;
        Error = string.Empty;
        Status = "Подготовка расчёта…";
        var progress = new Progress<SolverProgress2D>(update =>
        {
            if (IsCalculating && !cancellationToken.IsCancellationRequested && ReferenceEquals(scene, _scene))
                Status = DescribeProgress(update);
        });
        try
        {
            var placement = await _service.CalculateAsync(scene, _source!, ReadSettings(IsSpatialScene), progress, cancellationToken, _originalJson);
            cancellationToken.ThrowIfCancellationRequested();
            _results[scene] = Placement = placement;
            OnPropertyChanged(nameof(HasBatchResults));
            OnPropertyChanged(nameof(HasExportableResults));
            Status = "Расчёт завершён.";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (ReferenceEquals(scene, _scene)) Status = "Расчёт отменён.";
        }
        catch (Exception error) when (error is ArgumentException or FormatException or InvalidOperationException)
        {
            if (ReferenceEquals(scene, _scene) && !cancellationToken.IsCancellationRequested)
            {
                Error = error.Message;
                Status = string.Empty;
            }
        }
        finally
        {
            IsCalculating = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (!CanSave() || Placement is not { } placement) return;

        IsSaving = true;
        Error = string.Empty;
        bool includeCoverage = IncludeCoverageGrid;
        try
        {
            string fileName = $"radars-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..8]}.json";
            string? directory;
            if (_folderPicker is IExportFilePicker picker)
            {
                var path = await picker.PickJsonAsync(fileName);
                if (path == null) return;
                await ExportFiles.SaveAsAsync(path, temp => _service.SaveAsync(placement, temp, includeCoverage));
                fileName = Path.GetFileName(path);
                directory = Path.GetDirectoryName(path);
            }
            else
            {
                directory = await _folderPicker!.PickFolderAsync();
                if (directory is null) return;
                await _service.SaveAsync(placement, Path.Combine(directory, fileName), includeCoverage);
            }
            if (directory != null) Exported?.Invoke(directory);
            if (ReferenceEquals(placement, Placement)) Status = $"Сохранено в {fileName}";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException
            or ArgumentException or NotSupportedException)
        {
            if (ReferenceEquals(placement, Placement)) Error = error.Message;
        }
        finally
        {
            IsSaving = false;
        }
    }

    private bool CanUseSettings() => CanEditParameters && _settingsPicker is not null;

    [RelayCommand(CanExecute = nameof(CanUseSettings))]
    private async Task LoadSolverSettingsAsync()
    {
        if (!CanUseSettings()) return;
        IsSaving = true;
        Error = string.Empty;
        try
        {
            string? path = await _settingsPicker!.PickOpenFileAsync();
            if (path is null) return;
            ApplySettings(await _settingsJson.LoadAsync(path));
            Status = $"Загружены настройки решателя · {Path.GetFileName(path)}";
        }
        catch (Exception error) when (IsSettingsFileError(error))
        {
            Error = $"Не удалось загрузить настройки решателя. {error.Message}";
        }
        finally
        {
            IsSaving = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseSettings))]
    private async Task SaveSolverSettingsAsync()
    {
        if (!CanUseSettings()) return;
        IsSaving = true;
        Error = string.Empty;
        try
        {
            var settings = ReadSettings(ShowSpatialSettings);
            string? path = await _settingsPicker!.PickSaveFileAsync();
            if (path is null) return;
            bool exists = File.Exists(path);
            if (exists && (_confirmation is null || !await _confirmation.ConfirmAsync("Заменить настройки решателя?",
                $"Файл «{Path.GetFileName(path)}» уже существует. Заменить его?"))) return;
            await _settingsJson.SaveAsync(settings, path, overwrite: exists);
            Status = $"Сохранены настройки решателя · {Path.GetFileName(path)}";
        }
        catch (Exception error) when (IsSettingsFileError(error))
        {
            Error = $"Не удалось сохранить настройки решателя. {error.Message}";
        }
        finally
        {
            IsSaving = false;
        }
    }

    private static bool IsSettingsFileError(Exception error) => error is IOException or UnauthorizedAccessException
        or FormatException or ArgumentException or InvalidOperationException or NotSupportedException or OverflowException;

    /// <summary>Проверяет преобразования для полей ввода до их изменения и сохраняет расширенные лимиты из JSON.</summary>
    internal string CaptureSettings() => _settingsJson.Serialize(ReadSettings(true, _requiresOpenSky ? _requestedOpenSky : OpenSky));
    internal void RestoreSettings(string json) => ApplySettings(_settingsJson.Parse(json));

    private void ApplySettings(SolverSettings2D settings)
    {
        var spatial = settings.Spatial ?? new SpatialSettings();
        decimal radius = (decimal)settings.Radars.Radius;
        decimal candidate = (decimal)settings.Discretization.CandidateStep;
        decimal coverage = (decimal)settings.Discretization.CoverageStep;
        decimal vertical = (decimal)spatial.VerticalCoverageStep;
        decimal tower = (decimal)spatial.TowerHeightStep;

        _discretization = settings.Discretization;
        _loadedSpatialSettings = settings.Spatial is not null;
        RadarCount = settings.Radars.RadarCount;
        Radius = radius;
        CandidateStep = candidate;
        CoverageStep = coverage;
        _boundedVerticalStep = 10;
        _openSkyVerticalStep = 400;
        if (settings.Spatial is not null)
        {
            _requestedOpenSky = settings.OpenSky;
            OpenSky = _requiresOpenSky || _requestedOpenSky;
            if (settings.OpenSky) _openSkyVerticalStep = vertical;
            else _boundedVerticalStep = vertical;
        }
        TowerStep = tower;
        TowerPrice = spatial.TowerCostAt30Meters;
        OnPropertyChanged(nameof(VerticalStep));
        OnPropertyChanged(nameof(ShowSpatialSettings));
    }

    /// <summary>Собирает настройки из полей интерфейса, сохраняя лимиты загруженного файла и дополняя их параметрами 3D.</summary>
    private SolverSettings2D ReadSettings(bool spatialMode, bool? openSky = null)
    {
        if (RadarCount is not decimal count || count != decimal.Truncate(count) || count is < 1 or > 10)
            throw new ArgumentException("Укажите целое число радаров от 1 до 10.");
        if (Radius is not decimal radius || CandidateStep is not decimal candidate || CoverageStep is not decimal coverage)
            throw new ArgumentException("Укажите радиус и оба шага в метрах.");
        var common = new SolverSettings2D
        {
            Radars = new RadarSettings2D { RadarCount = (int)count, Radius = (double)radius },
            Discretization = _discretization with { CandidateStep = (double)candidate, CoverageStep = (double)coverage }
        };
        if (!spatialMode) return common;
        bool withoutCeiling = openSky ?? OpenSky;
        if ((withoutCeiling ? _openSkyVerticalStep : _boundedVerticalStep) is not decimal vertical ||
            TowerStep is not decimal tower || TowerPrice is not decimal price)
            throw new ArgumentException("Укажите шаг сетки по Z, шаг вышек и цену вышки высотой 30 м.");
        var spatial = new SpatialSettings
        {
            VerticalCoverageStep = (double)vertical,
            TowerHeightStep = (double)tower,
            TowerCostAt30Meters = price
        };
        return common with { Spatial = spatial, OpenSky = withoutCeiling };
    }

    private static string DescribeSpatialResult(RadarPlacementResult3D result)
    {
        string percent = result.Coverage.CoveragePercent is double number ? $" · {number:0.##}%" : string.Empty;
        string mode = result.Coverage.IsUnbounded
            ? $"\nБез верхней границы · сетка до Z {result.Coverage.SampledUpperElevation:0.##} м"
            : string.Empty;
        return $"Общее покрытие {result.Coverage.CoveredVolume:N0} м³{percent}{mode}\n"
            + $"Радаров {result.Radars.Count} · радиус {result.RadarSettings.Radius:0.##} м\n"
            + $"Стоимость вышек {result.TotalTowerCost:N2} ₽";
    }

    private static string DescribeProgress(SolverProgress2D update) => update.Phase switch
    {
        SolverPhase2D.ComputingVisibility => $"Видимость для позиций {update.ProcessedCandidates:N0} из {update.TotalCandidates:N0}",
        SolverPhase2D.Searching => $"Поиск размещения · проверено узлов {update.VisitedSearchNodes:N0}",
        SolverPhase2D.Completed => "Расчёт завершён.",
        _ => "Построение сетки…"
    };
}

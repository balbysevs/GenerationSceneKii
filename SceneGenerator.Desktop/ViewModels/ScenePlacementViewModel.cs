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
using RadarPlacement.Core.Spatial;
using RadarPlacement.Serialization;
using SceneGenerator.Core.Models;
using SceneGenerator.Desktop.Services;
using SceneGenerator.Serialization.Dto;

namespace SceneGenerator.Desktop.ViewModels;

public partial class ScenePlacementViewModel(IScenePlacementService service, IOutputFolderPicker? folderPicker,
    ISettingsFilePicker? settingsPicker = null, IConfirmationService? confirmation = null) : ViewModelBase
{
    private Scene? _scene;
    private SceneSourceDto? _source;
    private string? _originalJson;
    private bool _requiresOpenSky;
    private bool _requestedOpenSky;
    private bool _loadedSpatialSettings;
    private readonly SolverRunSettingsJson _settingsJson = new();
    private DiscretizationSettings2D _discretization = new();
    private ScenePlacement? _lastSuccessfulPlacement;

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
    private decimal? _towerPrice = SpatialRadar.FullTowerPrice;

    [ObservableProperty]
    private int _selectedRadarIndex;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VerticalStep))]
    private bool _openSky;

    [ObservableProperty]
    private bool _includeCoverageGrid;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CalculateCommand), nameof(SaveCommand),
        nameof(LoadSolverSettingsCommand), nameof(SaveSolverSettingsCommand))]
    [NotifyPropertyChangedFor(nameof(CanEditParameters))]
    private bool _isCalculating;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CalculateCommand), nameof(SaveCommand),
        nameof(LoadSolverSettingsCommand), nameof(SaveSolverSettingsCommand))]
    [NotifyPropertyChangedFor(nameof(CanEditParameters))]
    private bool _isSaving;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    [NotifyPropertyChangedFor(nameof(HasResult), nameof(ResultSummary), nameof(PlanarPlacement), nameof(SpatialPlacement), nameof(RadarOptions))]
    private ScenePlacement? _placement;

    [ObservableProperty]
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

    partial void OnPlacementChanged(ScenePlacement? value) => SelectedRadarIndex = 0;

    public bool CanEditParameters => !IsCalculating && !IsSaving;
    public bool HasResult => Placement is not null;
    public bool IsSpatialScene => _scene?.Mode == SceneMode.ThreeD;
    public bool ShowSpatialSettings => IsSpatialScene || (_scene is null && _loadedSpatialSettings);
    public ScenePlacement2D? PlanarPlacement => Placement as ScenePlacement2D;
    public ScenePlacement3D? SpatialPlacement => Placement as ScenePlacement3D;
    public bool HasError => Error.Length > 0;
    public string SceneAvailability => _scene switch
    {
        null => "Выберите сцену из списка справа.",
        { KiiObjects.Count: not 1 } => "Для расчёта нужен один прямоугольный КИИ.",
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
    internal void SelectScene(Scene? scene, SceneSourceDto? source, string? originalJson = null, bool unbounded = false)
    {
        if (ReferenceEquals(_scene, scene)) return;

        CalculateCommand.Cancel();
        _scene = scene;
        _originalJson = originalJson;
        if (!_requiresOpenSky) _requestedOpenSky = OpenSky;
        _requiresOpenSky = unbounded;
        OpenSky = unbounded || _requestedOpenSky;
        OnPropertyChanged(nameof(CanToggleOpenSky));
        _source = scene is null ? null : source ?? new SceneSourceDto { Type = "manual" };
        Placement = ReferenceEquals(_lastSuccessfulPlacement?.Scene, scene) ? _lastSuccessfulPlacement : null;
        Status = Error = string.Empty;
        OnPropertyChanged(nameof(SceneAvailability));
        OnPropertyChanged(nameof(ShowSpatialSettings));
        CalculateCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Сбрасывает выбранную сцену и сохранённый в памяти результат при их удалении из списка.</summary>
    internal void RetainScenes(IReadOnlyList<Scene> scenes)
    {
        if (_lastSuccessfulPlacement is { } last && !scenes.Contains(last.Scene))
        {
            _lastSuccessfulPlacement = null;
            Placement = null;
        }
        if (_scene is { } current && !scenes.Contains(current)) SelectScene(null, null);
    }

    private bool CanCalculate() => CanEditParameters && _scene is { KiiObjects.Count: 1 };
    private bool CanSave() => CanEditParameters && folderPicker is not null && Placement is not null;

    [RelayCommand(CanExecute = nameof(CanCalculate), IncludeCancelCommand = true)]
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
            var placement = await service.CalculateAsync(scene, _source!, ReadSettings(IsSpatialScene), progress, cancellationToken, _originalJson);
            cancellationToken.ThrowIfCancellationRequested();
            _lastSuccessfulPlacement = Placement = placement;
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
            string? directory = await folderPicker!.PickFolderAsync();
            if (directory is null) return;
            string suffix = Guid.NewGuid().ToString("N")[..8];
            string fileName = $"radars-{DateTime.Now:yyyyMMdd-HHmmss}-{suffix}.json";
            string path = Path.Combine(directory, fileName);
            await service.SaveAsync(placement, path, includeCoverage);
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

    private bool CanUseSettings() => CanEditParameters && settingsPicker is not null;

    [RelayCommand(CanExecute = nameof(CanUseSettings))]
    private async Task LoadSolverSettingsAsync()
    {
        if (!CanUseSettings()) return;
        IsSaving = true;
        Error = string.Empty;
        try
        {
            string? path = await settingsPicker!.PickOpenFileAsync();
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
            var settings = ReadSettings(IsSpatialScene || _loadedSpatialSettings);
            string? path = await settingsPicker!.PickSaveFileAsync();
            if (path is null) return;
            bool exists = File.Exists(path);
            if (exists && (confirmation is null || !await confirmation.ConfirmAsync("Заменить настройки решателя?",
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
    private void ApplySettings(SolverRunSettings settings)
    {
        var common = settings.Common;
        var spatial = settings.SpatialOptions;
        decimal radius = (decimal)common.Radars.Radius;
        decimal candidate = (decimal)common.Discretization.CandidateStep;
        decimal coverage = (decimal)common.Discretization.CoverageStep;
        decimal vertical = (decimal)spatial.VerticalStep;
        decimal tower = (decimal)spatial.TowerStep;

        _discretization = common.Discretization;
        _loadedSpatialSettings = settings.Spatial is not null;
        RadarCount = common.Radars.RadarCount;
        Radius = radius;
        CandidateStep = candidate;
        CoverageStep = coverage;
        _boundedVerticalStep = 10;
        _openSkyVerticalStep = 400;
        _requestedOpenSky = settings.OpenSky;
        OpenSky = settings.OpenSky || _requiresOpenSky;
        if (settings.Spatial is not null)
        {
            if (OpenSky) _openSkyVerticalStep = vertical;
            else _boundedVerticalStep = vertical;
        }
        TowerStep = tower;
        TowerPrice = spatial.TowerPrice;
        OnPropertyChanged(nameof(VerticalStep));
        OnPropertyChanged(nameof(ShowSpatialSettings));
    }

    /// <summary>Собирает настройки из полей интерфейса, сохраняя лимиты загруженного файла и дополняя их параметрами 3D.</summary>
    private SolverRunSettings ReadSettings(bool spatialMode)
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
        if (!spatialMode) return new(common);
        if (VerticalStep is not decimal vertical || TowerStep is not decimal tower || TowerPrice is not decimal price)
            throw new ArgumentException("Укажите шаг сетки по Z, шаг вышек и цену вышки высотой 30 м.");
        var spatial = new SpatialDiscretization
        {
            Horizontal = common.Discretization,
            VerticalStep = (double)vertical,
            TowerStep = (double)tower,
            TowerPrice = price
        };
        return new(common, spatial, OpenSky);
    }

    private static string DescribeSpatialResult(SpatialPlacementResult result)
    {
        string percent = result.Coverage.CoveragePercent is double number ? $" · {number:0.##}%" : string.Empty;
        string mode = result.Scene.Ceiling is null ? "\nБез верхней границы" : string.Empty;
        string towers = string.Join(", ", result.Radars.Select(radar => $"{radar.TowerHeight:0.##}"));
        return $"Общее покрытие {result.Coverage.CoveredVolume:N0} м³{percent}{mode}\n"
            + $"Радаров {result.Radars.Count} · радиус {result.RadarSettings.Radius:0.##} м\n"
            + $"Высоты вышек: {towers} м\nСтоимость вышек {result.TowerCost:N2} ₽";
    }

    private static string DescribeProgress(SolverProgress2D update) => update.Phase switch
    {
        SolverPhase2D.ComputingVisibility => $"Видимость для позиций {update.ProcessedCandidates:N0} из {update.TotalCandidates:N0}",
        SolverPhase2D.Searching => $"Поиск размещения · проверено узлов {update.VisitedSearchNodes:N0}",
        SolverPhase2D.Completed => "Расчёт завершён.",
        _ => "Построение сетки…"
    };
}

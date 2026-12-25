using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SceneGenerator.Core.Contracts;
using SceneGenerator.Core.Models;
using SceneGenerator.OpenStreetMap;

namespace SceneGenerator.Desktop.ViewModels;

public partial class OsmImportViewModel : ViewModelBase
{
    private readonly IOsmDataProvider _onlineProvider;
    private readonly Func<IOsmDataProvider>? _onlineProviderFactory;
    private readonly Func<Task<string?>> _pickFile;
    private readonly Func<Task<string?>>? _pickSaveFile;
    private CancellationTokenSource? _cancellation;
    private OsmImportDocument? _document;
    public event Action<ISceneSource>? SceneReady;

    [ObservableProperty] private string _overpassEndpoint = OverpassDataProvider.DefaultEndpoint.ToString();
    [ObservableProperty] private string _latitudeText = "57.6261";
    [ObservableProperty] private string _longitudeText = "39.8845";
    [ObservableProperty] private decimal? _areaLength = 1000m;
    [ObservableProperty] private decimal? _areaWidth = 1000m;

    public decimal? Latitude
    {
        get => ParseCoordinate(LatitudeText);
        set => LatitudeText = value?.ToString(CultureInfo.InvariantCulture) ?? "";
    }

    public decimal? Longitude
    {
        get => ParseCoordinate(LongitudeText);
        set => LongitudeText = value?.ToString(CultureInfo.InvariantCulture) ?? "";
    }

    // В ссылках OSM разделитель — точка, в русской раскладке часто вводят запятую.
    private static decimal? ParseCoordinate(string? text) =>
        decimal.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.AllowLeadingSign |
            NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : null;

    public bool AreaChanged => _document is { Options: var loaded } &&
        (Latitude != (decimal)loaded.Latitude || Longitude != (decimal)loaded.Longitude ||
         AreaLength != (decimal)loaded.Length || AreaWidth != (decimal)loaded.Width);

    public string PreviewCaption => _document is null ? "Введите координаты и нажмите «Загрузить из OSM»."
        : AreaChanged ? "Показан прежний участок. Для новых координат и размеров нажмите «Загрузить из OSM»."
        : $"Центр карты · {_document.Options.Latitude:F6}° · {_document.Options.Longitude:F6}°";

    partial void OnLatitudeTextChanged(string value) { OnPropertyChanged(nameof(Latitude)); RefreshArea(); }
    partial void OnLongitudeTextChanged(string value) { OnPropertyChanged(nameof(Longitude)); RefreshArea(); }
    partial void OnAreaLengthChanged(decimal? value) => RefreshArea();
    partial void OnAreaWidthChanged(decimal? value) => RefreshArea();

    private void RefreshArea()
    {
        OnPropertyChanged(nameof(AreaChanged));
        OnPropertyChanged(nameof(PreviewCaption));
        OnPropertyChanged(nameof(CreateSceneHint));
        CreateSceneCommand.NotifyCanExecuteChanged();
        SaveProjectCommand.NotifyCanExecuteChanged();
    }

    [ObservableProperty] private decimal? _floorHeight = 3m;
    [ObservableProperty] private decimal? _defaultHeight = 12m;
    [ObservableProperty] private bool _isThreeD = true;
    [ObservableProperty] private double _loadedLength = 1000;
    [ObservableProperty] private double _loadedWidth = 1000;
    [ObservableProperty] private string _statusText = "Укажите центр участка и его размеры. Загрузите здания или откройте JSON-ответ Overpass.";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrors))]
    private string _errorMessage = "";
    public bool HasErrors => !string.IsNullOrEmpty(ErrorMessage);
    [ObservableProperty] private string _qualityText = "Рельеф ровный. Крыши плоские. Контуры и высоты OSM могут требовать уточнения.";
    [ObservableProperty] private IReadOnlyList<OsmBuildingItemViewModel> _buildings = Array.Empty<OsmBuildingItemViewModel>();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateSceneCommand))]
    [NotifyPropertyChangedFor(nameof(CreateSceneHint), nameof(HasSelectedBuilding))]
    private OsmBuildingItemViewModel? _selectedBuilding;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEdit))]
    [NotifyCanExecuteChangedFor(nameof(LoadOnlineCommand), nameof(OpenFileCommand), nameof(CreateSceneCommand), nameof(SaveProjectCommand))]
    private bool _isBusy;

    [ObservableProperty] private string _buildingSearch = "";
    [ObservableProperty] private IReadOnlyList<OsmBuildingItemViewModel> _visibleBuildings = [];

    public bool HasSelectedBuilding => SelectedBuilding is not null;
    public bool HasSearch => !string.IsNullOrWhiteSpace(BuildingSearch);
    public string SearchSummary => $"Найдено {VisibleBuildings.Count} из {Buildings.Count}";

    [RelayCommand]
    private void ClearSearch() => BuildingSearch = "";

    partial void OnBuildingSearchChanged(string value)
    {
        OnPropertyChanged(nameof(HasSearch));
        FilterBuildings();
    }

    public void SelectOnMap(OsmBuildingItemViewModel? item)
    {
        if (item is not null && HasSearch && !VisibleBuildings.Contains(item)) ClearSearch();
        SelectedBuilding = item;
    }

    private void FilterBuildings()
    {
        var terms = OsmBuildingItemViewModel.Normalize(BuildingSearch ?? "")
            .Split(new[] { ' ', ',', '.', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        var selected = SelectedBuilding;
        VisibleBuildings = terms.Length == 0 ? Buildings : Buildings.Where(b => b.Matches(terms)).ToArray();
        SelectedBuilding = selected is not null && VisibleBuildings.Contains(selected) ? selected : null;
        OnPropertyChanged(nameof(SearchSummary));
    }

    public int KiiCount { get; private set; }

    partial void OnBuildingsChanged(IReadOnlyList<OsmBuildingItemViewModel>? oldValue, IReadOnlyList<OsmBuildingItemViewModel> newValue)
    {
        if (oldValue is not null)
        {
            foreach (var item in oldValue) item.PropertyChanged -= BuildingChanged;
        }
        KiiCount = newValue.Count(b => b.IsKii);
        foreach (var item in newValue) item.PropertyChanged += BuildingChanged;
        if (string.IsNullOrEmpty(BuildingSearch)) FilterBuildings();
        else BuildingSearch = "";
        UpdateKiiSelection();
    }
    private void BuildingChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(OsmBuildingItemViewModel.IsKii) || sender is not OsmBuildingItemViewModel item) return;
        KiiCount += item.IsKii ? 1 : -1;
        UpdateKiiSelection();
    }
    private void UpdateKiiSelection()
    {
        OnPropertyChanged(nameof(KiiCount));
        OnPropertyChanged(nameof(CreateSceneHint));
        CreateSceneCommand.NotifyCanExecuteChanged();
    }

    public string CreateSceneHint => AreaChanged ? PreviewCaption : _document is null
        ? "Сначала загрузите здания или откройте проект импорта."
        : KiiCount == 0
            ? "Отметьте хотя бы одно здание галочкой «КИИ»."
            : $"Выбрано КИИ: {KiiCount}. Нажмите «Использовать сцену» для перехода к просмотру.";

    public bool CanEdit => !IsBusy;
    private bool CanSaveProject => !IsBusy && !AreaChanged && _document is not null && _pickSaveFile is not null;
    private bool CanCreate => !IsBusy && !AreaChanged && _document is not null && KiiCount > 0;

    public OsmImportViewModel(IOsmDataProvider onlineProvider, Func<Task<string?>> pickFile, Func<Task<string?>>? pickSaveFile = null, Func<IOsmDataProvider>? onlineProviderFactory = null)
    {
        _onlineProvider = onlineProvider;
        _onlineProviderFactory = onlineProviderFactory;
        _pickFile = pickFile;
        _pickSaveFile = pickSaveFile;
    }

    [RelayCommand] public void Cancel() => _cancellation?.Cancel();

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private Task LoadOnlineAsync() => LoadAsync(_onlineProvider, useOnlineFactory: true);

    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task OpenFileAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            string? path = await _pickFile();
            if (path is not null) await LoadAsync(new FileOsmDataProvider(path), alreadyBusy: true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException)
        { ErrorMessage = error.Message; }
        finally { IsBusy = false; }
    }

    internal LocalCoordinateProjector? Projector { get; private set; }
    internal bool ConfirmedSaveAs { get; init; }
    private double _loadSeconds;
    internal void ApplyOptions(OsmImportOptions options)
    {
        options.Validate();
        Latitude = (decimal)options.Latitude; Longitude = (decimal)options.Longitude;
        AreaLength = (decimal)options.Length; AreaWidth = (decimal)options.Width;
        FloorHeight = (decimal)options.FloorHeight; DefaultHeight = (decimal)options.DefaultHeight;
        IsThreeD = options.Mode == SceneMode.ThreeD;
    }

    internal OsmImportOptions ReadOptions() => new()
    {
        Latitude = (double)(Latitude ?? throw new ArgumentException("Введите широту числом с точкой или запятой.")),
        Longitude = (double)(Longitude ?? throw new ArgumentException("Введите долготу числом с точкой или запятой.")),
        Length = Read(AreaLength, "Длина участка"), Width = Read(AreaWidth, "Ширина участка"),
        FloorHeight = Read(FloorHeight, "Высота этажа"), DefaultHeight = Read(DefaultHeight, "Высота по умолчанию"),
        Mode = IsThreeD ? SceneMode.ThreeD : SceneMode.TwoD
    };

    private async Task LoadAsync(IOsmDataProvider provider, bool alreadyBusy = false, bool useOnlineFactory = false)
    {
        if (IsBusy && !alreadyBusy) return;
        IsBusy = true;
        ErrorMessage = "";
        _cancellation = new CancellationTokenSource();
        try
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var options = ReadOptions();
            options.Validate();
            StatusText = "Получение данных и проверка контуров…";
            if (useOnlineFactory && _onlineProviderFactory is not null) provider = _onlineProviderFactory();
            var operation = _cancellation;
            var progress = new Progress<string>(message =>
            {
                if (_cancellation == operation && !operation.IsCancellationRequested) StatusText = message;
            });
            var document = await new OsmImportService(provider).LoadAsync(options, operation.Token, progress);
            if (document.Buildings.Count == 0)
                throw new InvalidOperationException("Внутри выбранной области не найдено подходящих зданий. " +
                    string.Join(" ", document.Issues.Take(3)) + " Измените центр или увеличьте участок.");
            _cancellation.Token.ThrowIfCancellationRequested();
            _document = document;
            Projector = new(document.Options);
            options = document.Options;
            var buildings = document.Buildings.Select(b => new OsmBuildingItemViewModel(b)).ToArray();
            var savedChoices = document.SavedProject?.Selections.ToDictionary(s => s.Id);
            foreach (var item in buildings)
                if (savedChoices is not null && savedChoices.TryGetValue(item.Id, out var choice))
                {
                    item.Included = choice.Included;
                    item.TopHeight = (decimal)choice.TopHeight;
                }
            var savedKiiIds = document.SavedProject?.EffectiveKiiIds.ToHashSet();
            if (savedKiiIds is not null)
                foreach (var item in buildings) item.IsKii = savedKiiIds.Contains(item.Id);
            Buildings = buildings;
            SelectedBuilding = Buildings.FirstOrDefault(b => b.IsKii);
            ApplyOptions(options);
            LoadedLength = options.Length;
            LoadedWidth = options.Width;
            int known = document.Buildings.Count(b => b.Height.Origin == HeightOrigin.OsmHeight);
            int levels = document.Buildings.Count(b => b.Height.Origin == HeightOrigin.OsmLevels);
            QualityText = $"Зданий: {Buildings.Count}. Высота из OSM: {known}; по этажности: {levels}; " +
                $"по умолчанию: {Buildings.Count - known - levels}.\n" +
                $"Предупреждений: {document.Issues.Count}. Рельеф ровный, крыши плоские; building:part не моделируются.\n" +
                string.Join("\n", document.Issues.Take(12)) + (document.Issues.Count > 12 ? "\n…" : "");
            _loadSeconds = timer.Elapsed.TotalSeconds;
            StatusText = $"Загружено за {_loadSeconds:0.00} с. Отметьте хотя бы одно здание галочкой «КИИ». Изменения центра и размеров применяются при следующей загрузке.";
            RefreshArea();
        }
        catch (OperationCanceledException)
        {
            StatusText = _document is null
                ? "Загрузка отменена."
                : "Загрузка отменена. Прежний результат сохранён.";
        }
        catch (Exception error) when (error is ArgumentException or FormatException or JsonException or IOException or
            UnauthorizedAccessException or HttpRequestException or InvalidOperationException)
        {
            ErrorMessage = error.Message;
            StatusText = _document is null
                ? "Импорт не выполнен."
                : "Импорт не выполнен. Прежний результат сохранён.";
        }
        finally
        {
            _cancellation.Dispose(); _cancellation = null;
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCreate))]
    private async Task CreateSceneAsync()
    {
        if (!CanCreate) return;
        ErrorMessage = "";
        IsBusy = true;
        _cancellation = new CancellationTokenSource();
        try
        {
            var selections = Buildings.Select(b => new OsmBuildingSelection(b.Id,
                IsThreeD && b.Included ? Read(b.TopHeight, $"Высота {b.Id}") : b.Building.Height.Top, b.Included, b.IsHeightEdited)).ToArray();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var reviewed = _document! with { Options = _document.Options with { Mode = IsThreeD ? SceneMode.ThreeD : SceneMode.TwoD } };
            string[] kiiIds = Buildings.Where(b => b.IsKii).Select(b => b.Id).ToArray();
            StatusText = "Создание сцены и проверка пересечений…";
            OsmSceneSource source = await Task.Run(() => new OsmSceneSource(reviewed, kiiIds, selections, _cancellation.Token)
                { ElapsedSeconds = _loadSeconds + timer.Elapsed.TotalSeconds }, _cancellation.Token);
            _cancellation.Token.ThrowIfCancellationRequested();
            if (source.SkippedBuildings.Count > 0)
            {
                var skippedIds = source.SkippedBuildings.Select(s => s.Id).ToHashSet();
                foreach (var item in Buildings)
                    if (skippedIds.Contains(item.Id)) item.Included = false;
                QualityText += $"\nАвтоматически исключено зданий: {source.SkippedBuildings.Count}.\n" +
                    string.Join("\n", source.SkippedBuildings.Select(b => $"{b.Id}: {b.Reason}"));
            }
            SceneReady?.Invoke(source);
        }
        catch (OperationCanceledException) { StatusText = "Создание сцены отменено."; }
        catch (ArgumentException error) { ErrorMessage = error.Message; StatusText = "Проверьте выбор зданий и высоты."; }
        finally
        {
            _cancellation.Dispose(); _cancellation = null;
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveProject))]
    private async Task SaveProjectAsync()
    {
        if (!CanSaveProject) return;
        IsBusy = true; ErrorMessage = "";
        try
        {
            string? path = await _pickSaveFile!();
            if (path is null) return;
            var project = new OsmImportProject
            {
                Options = _document!.Options with { Mode = IsThreeD ? SceneMode.ThreeD : SceneMode.TwoD },
                RawOverpassJson = _document.RawJson, Source = _document.Source, LoadedAt = _document.LoadedAt,
                Format = KiiCount > 1 ? "scene-generator-osm-project-v2" : "scene-generator-osm-project-v1",
                KiiId = KiiCount == 1 ? Buildings.Single(b => b.IsKii).Id : null,
                KiiIds = KiiCount > 1 ? Buildings.Where(b => b.IsKii).Select(b => b.Id).ToArray() : null,
                Issues = _document.Issues,
                Selections = Buildings.Select(b => new OsmBuildingSelection(b.Id,
                    Read(b.TopHeight, $"Высота {b.Id}"), b.Included, b.IsHeightEdited)).ToArray()
            };
            if (ConfirmedSaveAs)
                await SceneGenerator.Desktop.Services.ExportFiles.SaveAsAsync(path, temp => project.SaveAsync(temp));
            else await project.SaveAsync(path);
            StatusText = "Проект импорта сохранён: исходные данные, привязка и правки высот. Это отдельный файл, не JSON сцены для решателя.";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or FormatException or JsonException)
        { ErrorMessage = error.Message; }
        finally { IsBusy = false; }
    }

    private static double Read(decimal? value, string field) => value is null
        ? throw new ArgumentException($"Заполните поле «{field}».") : (double)value.Value;
}

using CommunityToolkit.Mvvm.ComponentModel;
using SceneGenerator.OpenStreetMap;

namespace SceneGenerator.Desktop.ViewModels;

public partial class OsmBuildingItemViewModel : ViewModelBase
{
    public OsmBuilding Building { get; }
    public string Id => Building.Id;
    public string Label { get; }
    private readonly string _searchText;

    internal static string Normalize(string value) => value.ToLowerInvariant().Replace('ё', 'е');

    internal bool Matches(string[] terms)
    {
        foreach (var term in terms)
            if (!_searchText.Contains(term, System.StringComparison.Ordinal)) return false;
        return true;
    }
    public string GroundLabel => $"Отметка нижней поверхности: {Building.Height.Base:0.##} м";

    [ObservableProperty]
    private bool _included = true;

    [ObservableProperty]
    private bool _isKii;

    partial void OnIsKiiChanged(bool value) { if (value) Included = true; }
    partial void OnIncludedChanged(bool value) { if (!value) IsKii = false; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeightDescription), nameof(IsEstimated))]
    private decimal? _topHeight;

    public bool IsHeightEdited => TopHeight is not null && (double)TopHeight.Value != Building.Height.Top;
    public bool IsEstimated => Building.Height.Origin != HeightOrigin.OsmHeight && !IsHeightEdited;
    public string HeightDescription => IsHeightEdited ? "Введено вручную" : Building.Height.Origin switch
    {
        HeightOrigin.OsmHeight => "Высота указана в OSM (не проверена обмерами)",
        HeightOrigin.OsmLevels => "Оценка по этажности и параметрам крыши",
        _ => "Высота по умолчанию — требуется уточнение"
    };

    public OsmBuildingItemViewModel(OsmBuilding building)
    {
        Building = building;
        string address = $"{building.Street} {building.HouseNumber}".Trim();
        string title = address.Length == 0 ? building.Name :
            building.Name == building.Street ? address : $"{address} · {building.Name}";
        Label = $"{title} · {Id}";
        _searchText = Normalize(Label);
        TopHeight = (decimal)building.Height.Top;
    }
}

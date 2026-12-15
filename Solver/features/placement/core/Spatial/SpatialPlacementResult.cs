using RadarPlacement.Core.Configuration;

namespace RadarPlacement.Core.Spatial;

/// <summary>Положение радара и его вышки на крыше КИИ.</summary>
public sealed record SpatialRadar(SpatialPoint Position, double Radius, double TowerHeight)
{
    /// <summary>Идентификатор выбранного КИИ из файла сцены.</summary>
    public string? ObjectId { get; init; }
    /// <summary>Максимальная высота вышки в метрах.</summary>
    public const double MaximumTowerHeight = 30;
    /// <summary>Стоимость вышки максимальной высоты в рублях.</summary>
    public const decimal FullTowerPrice = 400_000m;
    /// <summary>Тариф за 30 метров, использованный для этой установки.</summary>
    public decimal TowerPrice { get; init; } = FullTowerPrice;
    /// <summary>Линейная стоимость установленной вышки в рублях.</summary>
    public decimal TowerCost => decimal.Round(TowerPrice * ((decimal)TowerHeight / (decimal)MaximumTowerHeight), 2);
}

/// <summary>Результат точного поиска по дискретной пространственной модели.</summary>
public sealed class SpatialPlacementResult
{
    /// <summary>Геометрия, для которой получен результат.</summary>
    public SpatialScene Scene { get; }
    /// <summary>Количество радаров и общий радиус.</summary>
    public RadarSettings2D RadarSettings { get; }
    /// <summary>Шаги и ограничения расчётной модели.</summary>
    public SpatialDiscretization Discretization { get; }
    /// <summary>Позиции выбранных радаров.</summary>
    public IReadOnlyList<SpatialRadar> Radars { get; }
    /// <summary>Ячейки, покрытые хотя бы одним радаром.</summary>
    public SpatialCoverage Coverage { get; }
    /// <summary>Стоимость всех вышек в рублях.</summary>
    public decimal TowerCost => Radars.Sum(radar => radar.TowerCost);

    internal SpatialPlacementResult(SpatialScene scene, RadarSettings2D radarSettings,
        SpatialDiscretization discretization, SpatialRadar[] radars, SpatialCoverage coverage)
    {
        Scene = scene;
        RadarSettings = radarSettings;
        Discretization = discretization;
        Radars = Array.AsReadOnly(radars);
        Coverage = coverage;
    }
}

using RadarPlacement.Core.Configuration;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Core.Models;

namespace RadarPlacement.Core.Results;

/// <summary>Установка на крыше с высотой вышки над крышей и её индивидуальной стоимостью.</summary>
/// <param name="Position">Абсолютные координаты центра радара.</param>
/// <param name="Radius">Радиус сферического обзора.</param>
/// <param name="TowerHeight">Высота над точкой крыши.</param>
/// <param name="TowerCost">Стоимость вышки в рублях.</param>
public sealed record PlacedRadar3D(Point3D Position, double Radius, double TowerHeight, decimal TowerCost)
{
    /// <summary>Индекс крыши в списке КИИ сцены.</summary>
    public int RoofIndex { get; init; }
}

/// <summary>Доказанный максимум покрытия выбранной объёмной дискретной модели.</summary>
public sealed class RadarPlacementResult3D
{
    /// <summary>Исходная сцена.</summary>
    public Scene3D Scene { get; }
    /// <summary>Параметры одинаковых радаров.</summary>
    public RadarSettings2D RadarSettings { get; }
    /// <summary>Горизонтальные шаги и лимиты.</summary>
    public DiscretizationSettings2D Discretization { get; }
    /// <summary>Вертикальные шаги и цена вышки.</summary>
    public SpatialSettings Spatial { get; }
    /// <summary>Ровно заданное число установок.</summary>
    public IReadOnlyList<PlacedRadar3D> Radars { get; }
    /// <summary>Все допустимые дискретные позиции, включая высоты.</summary>
    public IReadOnlyList<Point3D> CandidatePositions { get; }
    /// <summary>Индивидуальное и общее покрытие.</summary>
    public CoverageMap3D Coverage { get; }
    /// <summary>Сумма стоимостей вышек выбранной расстановки.</summary>
    public decimal TotalTowerCost => Radars.Sum(r => r.TowerCost);
    /// <summary>Число посещённых узлов поиска.</summary>
    public long VisitedSearchNodes { get; }
    /// <summary>Число отсечённых ветвей.</summary>
    public long PrunedSearchNodes { get; }
    /// <summary>Успешный расчёт всегда завершает точный поиск.</summary>
    public bool IsGloballyOptimalForDiscreteModel => true;

    /// <summary>Сохраняет завершённый расчёт и защищает коллекции от изменения.</summary>
    internal RadarPlacementResult3D(Scene3D scene, RadarSettings2D radars, DiscretizationSettings2D grid,
        SpatialSettings spatial, PlacedRadar3D[] placements, IReadOnlyList<Point3D> candidates,
        CoverageMap3D coverage, long visited, long pruned)
    {
        Scene = scene;
        RadarSettings = radars;
        Discretization = grid;
        Spatial = spatial;
        Radars = Array.AsReadOnly(placements);
        CandidatePositions = candidates;
        Coverage = coverage;
        VisitedSearchNodes = visited;
        PrunedSearchNodes = pruned;
    }
}

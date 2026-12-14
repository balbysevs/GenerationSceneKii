using RadarPlacement.Core.Configuration;

namespace RadarPlacement.Serialization;

/// <summary>
/// Настройки приложения, которые можно загрузить из JSON или создать в интерфейсе.
/// Сервис настроек проверяет диапазоны ТЗ: 1–10 радаров и радиус 3000–7000 м.
/// Вложенные модели непосредственно подходят методу Solve независимого ядра.
/// Суффикс 2D сохранён для совместимости: пространственные параметры находятся в Spatial.
/// </summary>
public sealed record SolverSettings2D
{
    /// <summary>Дополнительные параметры 3D. Null использует значения SpatialSettings по умолчанию.</summary>
    public SpatialSettings? Spatial { get; init; }
    /// <summary>Снимает верхнюю границу при расчёте 3D с конечной исходной областью.</summary>
    public bool OpenSky { get; init; }
    /// <summary>Количество радаров и одинаковый для всех радиус.</summary>
    public RadarSettings2D Radars { get; init; } = new();
    /// <summary>Шаги дискретизации и пределы ресурсов.</summary>
    public DiscretizationSettings2D Discretization { get; init; } = new();
}

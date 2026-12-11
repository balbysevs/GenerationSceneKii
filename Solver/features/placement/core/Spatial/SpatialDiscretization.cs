using RadarPlacement.Core.Configuration;

namespace RadarPlacement.Core.Spatial;

/// <summary>Шаги пространственной сетки и допустимых высот над крышей.</summary>
public sealed record SpatialDiscretization
{
    /// <summary>Шаги в плане и ограничения числа позиций, ячеек и памяти.</summary>
    public DiscretizationSettings2D Horizontal { get; init; } = new();
    /// <summary>Максимальная высота ячейки покрытия в метрах.</summary>
    public double VerticalStep { get; init; } = 10;
    /// <summary>Максимальный интервал между допустимыми высотами вышки в метрах.</summary>
    public double TowerStep { get; init; } = 10;

    /// <summary>Тариф для одной вышки высотой 30 метров.</summary>
    public decimal TowerPrice { get; init; } = SpatialRadar.FullTowerPrice;

    /// <summary>Проверяет шаги и тариф, включая возможность суммировать стоимость десяти вышек.</summary>
    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Horizontal);
        Horizontal.Validate();
        if (!double.IsFinite(VerticalStep) || VerticalStep <= 0)
            throw new ArgumentException("Вертикальный шаг сетки должен быть положительным.");
        if (TowerPrice < 0 || TowerPrice > decimal.MaxValue / 10)
            throw new ArgumentOutOfRangeException(nameof(TowerPrice), "Укажите неотрицательный тариф, позволяющий посчитать стоимость десяти вышек.");
        if (!double.IsFinite(TowerStep) || TowerStep <= 0 || TowerStep > SpatialRadar.MaximumTowerHeight)
            throw new ArgumentException("Шаг высоты вышки должен быть больше 0 и не больше 30 м.");
    }
}

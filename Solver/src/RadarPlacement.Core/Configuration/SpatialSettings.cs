namespace RadarPlacement.Core.Configuration;

/// <summary>Дополнительные параметры 3D. Горизонтальные шаги и общие лимиты задаются отдельно.</summary>
public sealed record SpatialSettings
{
    /// <summary>Максимальная высота ячейки покрытия, в метрах.</summary>
    public double VerticalCoverageStep { get; init; } = 100;
    /// <summary>Максимальный интервал между рассматриваемыми высотами вышек.</summary>
    public double TowerHeightStep { get; init; } = 10;
    /// <summary>Цена одной вышки высотой 30 м. Цена меньшей высоты пропорциональна ей.</summary>
    public decimal TowerCostAt30Meters { get; init; } = 400_000m;
    /// <summary>Верхний предел высоты вышки над крышей, в метрах.</summary>
    public const double MaximumTowerHeight = 30;

    /// <summary>Проверяет шаги и неотрицательную цену, включая запас для десяти вышек.</summary>
    public void Validate()
    {
        if (!double.IsFinite(VerticalCoverageStep) || VerticalCoverageStep <= 0 ||
            !double.IsFinite(TowerHeightStep) || TowerHeightStep <= 0)
            throw new ArgumentException("Шаги по высоте должны быть положительными конечными числами.");
        if (TowerCostAt30Meters < 0 || TowerCostAt30Meters > decimal.MaxValue / 10)
            throw new ArgumentOutOfRangeException(nameof(TowerCostAt30Meters));
    }

    /// <summary>Возвращает стоимость одной вышки, округлённую до копеек.</summary>
    public decimal Cost(double height)
    {
        Validate();
        if (!double.IsFinite(height) || height < 0 || height > MaximumTowerHeight)
            throw new ArgumentOutOfRangeException(nameof(height));
        return decimal.Round(TowerCostAt30Meters * ((decimal)height / 30m), 2, MidpointRounding.AwayFromZero);
    }
}

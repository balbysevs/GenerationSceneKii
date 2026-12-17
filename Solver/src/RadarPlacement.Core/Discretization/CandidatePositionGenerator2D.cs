using RadarPlacement.Core.Geometry;

namespace RadarPlacement.Core.Discretization;

/// <summary>Создаёт конечное множество разрешённых позиций на крыше КИИ.</summary>
public static class CandidatePositionGenerator2D
{
    internal static (Point2D Point, int Roof)[] GenerateAll(IEnumerable<Footprint2D> roofs, double step, int limit)
    {
        var result = new List<(Point2D, int)>();
        int index = 0;
        foreach (var roof in roofs)
        {
            if (result.Count >= limit)
                throw new DiscretizationLimitExceededException("Превышен общий лимит позиций на крышах КИИ.");
            foreach (var point in Generate(roof, step, limit - result.Count))
                result.Add((point, index));
            index++;
        }
        return result.ToArray();
    }

    /// <summary>Делит внешний периметр по рёбрам, затем добавляет внутреннюю точку крыши.</summary>
    public static IReadOnlyList<Point2D> Generate(Footprint2D criticalInfrastructure,
        double maximumStep, int maxPositions = 10_000)
    {
        ArgumentNullException.ThrowIfNull(criticalInfrastructure);
        if (!double.IsFinite(maximumStep) || maximumStep <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumStep));
        if (maxPositions < 1)
            throw new ArgumentOutOfRangeException(nameof(maxPositions));
        var kii = criticalInfrastructure;
        Point2D[] ring = kii.Polygon?.Outer.Select(p => new Point2D(p.X, p.Y)).ToArray() ??
            new Point2D[] { new(kii.MinX, kii.MinY), new(kii.MaxX, kii.MinY), new(kii.MaxX, kii.MaxY), new(kii.MinX, kii.MaxY) };
        var result = new List<Point2D>();
        for (int edge = 0; edge < ring.Length; edge++)
        {
            var a = ring[edge];
            var b = ring[(edge + 1) % ring.Length];
            int divisions = GridMath.Divisions(a.DistanceTo(b), maximumStep, maxPositions);
            if (divisions >= maxPositions - result.Count)
                throw new DiscretizationLimitExceededException("Превышен лимит позиций. Увеличьте шаг или лимит.");
            for (int i = 0; i < divisions; i++)
            {
                double t = (double)i / divisions;
                result.Add(new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
            }
        }
        result.Add(kii.Center);

        // На астрономически больших координатах double может не различать близкие позиции.
        // Такой ввод отклоняем, чтобы не выдавать более грубую сетку за заданную пользователем.
        if (result.Distinct().Count() != result.Count)
            throw new ArgumentException("Шаг позиций слишком мал для точности double при данных координатах.");
        return result.AsReadOnly();
    }
}

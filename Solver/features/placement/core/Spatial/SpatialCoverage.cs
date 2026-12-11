using System.Numerics;

namespace RadarPlacement.Core.Spatial;

/// <summary>Объединённое покрытие в сетке равных объёмных ячеек.</summary>
public sealed class SpatialCoverage
{
    private readonly SpatialGrid _grid;
    private readonly ulong[] _mask;
    private readonly ulong[][] _individual;
    private readonly bool _openSky;

    /// <summary>Число столбцов вдоль X.</summary>
    public int Columns => _grid.Columns;
    /// <summary>Число строк вдоль Y.</summary>
    public int Rows => _grid.Rows;
    /// <summary>Число слоёв вдоль Z.</summary>
    public int Layers => _grid.Layers;
    /// <summary>Отметка верхней границы расчётной сетки.</summary>
    public double UpperLimit => _grid.UpperLimit;
    /// <summary>Число покрытых ячеек без повторного учёта.</summary>
    public int CoveredCellCount { get; }
    /// <summary>Покрытый объём в кубических метрах.</summary>
    public double CoveredVolume => CoveredCellCount * _grid.CellVolume;
    /// <summary>Наблюдаемый объём. Без верхней границы объём не ограничен.</summary>
    public double? ObservableVolume => _openSky ? null : _grid.ObservableCount * _grid.CellVolume;
    /// <summary>Доля покрытия от конечного наблюдаемого объёма, в процентах.</summary>
    public double? CoveragePercent => _openSky || _grid.ObservableCount == 0 ? null : 100.0 * CoveredCellCount / _grid.ObservableCount;

    internal SpatialCoverage(SpatialGrid grid, ulong[] mask, ulong[][] individual, bool openSky, int coveredCellCount)
    {
        _grid = grid;
        _mask = mask;
        _individual = individual;
        _openSky = openSky;
        CoveredCellCount = coveredCellCount;
    }

    /// <summary>Индексы покрытия в порядке X, затем Y, затем Z.</summary>
    public IEnumerable<int> CoveredIndices() => Enumerate(_mask);

    /// <summary>Возвращает покрытые ячейки отдельного радара по его индексу в результате.</summary>
    public IEnumerable<int> CoveredIndices(int radarIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radarIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(radarIndex, _individual.Length);
        return Enumerate(_individual[radarIndex]);
    }

    private static IEnumerable<int> Enumerate(ulong[] mask)
    {
        for (int word = 0; word < mask.Length; word++)
        {
            ulong bits = mask[word];
            while (bits != 0)
            {
                yield return word * 64 + BitOperations.TrailingZeroCount(bits);
                bits &= bits - 1;
            }
        }
    }

    /// <summary>Равномерная выборка центров для отображения объёма в окне.</summary>
    public IEnumerable<SpatialPoint> PreviewPoints(int limit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        int stride = Math.Max(1, (int)Math.Ceiling((double)CoveredCellCount / limit));
        int ordinal = 0;
        foreach (int index in CoveredIndices())
            if (ordinal++ % stride == 0) yield return _grid.GetCenter(index);
    }
}

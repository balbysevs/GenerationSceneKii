using System.Numerics;
using RadarPlacement.Core.Discretization;
using RadarPlacement.Core.Geometry;

namespace RadarPlacement.Core.Results;

/// <summary>Неизменяемая карта объёмного покрытия с доступом к горизонтальным слоям и отдельным радарам.</summary>
public sealed class CoverageMap3D
{
    private readonly SamplingGrid3D _grid;
    private readonly ulong[] _combined;
    private readonly ulong[][] _radars;
    /// <summary>Горизонтальные границы сетки.</summary>
    public Rectangle2D Bounds => _grid.Scene.Bounds;
    /// <summary>Нижняя отметка наблюдения.</summary>
    public double LowerElevation => _grid.Scene.GroundElevation;
    /// <summary>Фактический верх сетки, включая предел достижимости при бесконечном небе.</summary>
    public double SampledUpperElevation => _grid.UpperElevation;
    /// <summary>Признак бесконечной высоты исходной области.</summary>
    public bool IsUnbounded => _grid.Scene.UpperElevation is null;
    /// <summary>Количество столбцов.</summary>
    public int Columns => _grid.Columns;
    /// <summary>Количество строк.</summary>
    public int Rows => _grid.Rows;
    /// <summary>Количество горизонтальных слоёв.</summary>
    public int Layers => _grid.Layers;
    /// <summary>Ширина ячейки по X.</summary>
    public double CellWidth => _grid.CellWidth;
    /// <summary>Глубина ячейки по Y.</summary>
    public double CellDepth => _grid.CellDepth;
    /// <summary>Высота ячейки по Z.</summary>
    public double CellHeight => _grid.CellHeight;
    /// <summary>Объём одной ячейки в кубических метрах.</summary>
    public double CellVolume => _grid.CellVolume;
    /// <summary>Число свободных центров в расчётной сетке.</summary>
    public int SampledObservableCellCount => _grid.ObservableCount;
    /// <summary>Число центров, видимых хотя бы одному радару.</summary>
    public int CoveredCellCount { get; }
    /// <summary>Объём свободного воздуха в расчётной сетке.</summary>
    public double SampledObservableVolume => SampledObservableCellCount * CellVolume;
    /// <summary>Оценка наблюдаемого объёма всей сцены. Null означает бесконечный объём.</summary>
    public double? ObservableVolume => IsUnbounded ? null : SampledObservableVolume;
    /// <summary>Объём объединения покрытий, в кубических метрах.</summary>
    public double CoveredVolume => CoveredCellCount * CellVolume;
    /// <summary>Процент покрытия конечной области. Для бесконечной или пустой области возвращается null.</summary>
    public double? CoveragePercent => IsUnbounded || SampledObservableCellCount == 0
        ? null : 100.0 * CoveredCellCount / SampledObservableCellCount;

    /// <summary>Принимает готовые внутренние буферы завершённого расчёта.</summary>
    internal CoverageMap3D(SamplingGrid3D grid, ulong[] combined, ulong[][] radars, int count)
    {
        _grid = grid;
        _combined = combined;
        _radars = radars;
        CoveredCellCount = count;
    }

    /// <summary>Возвращает центр ячейки по трём индексам, начинающимся с нуля.</summary>
    public Point3D GetCellCenter(int column, int row, int layer) => _grid.GetCenter(Index(column, row, layer));

    /// <summary>Возвращает состояние ячейки выбранного слоя.</summary>
    public CoverageCellState2D GetCellState(int column, int row, int layer)
    {
        int index = Index(column, row, layer);
        if (!_grid.IsObservable(index)) return CoverageCellState2D.Excluded;
        return HasBit(_combined, index) ? CoverageCellState2D.Covered : CoverageCellState2D.Uncovered;
    }

    /// <summary>Проверяет покрытие ячейки одним установленным радаром.</summary>
    public bool IsCoveredByRadar(int radar, int column, int row, int layer)
    {
        if ((uint)radar >= (uint)_radars.Length) throw new ArgumentOutOfRangeException(nameof(radar));
        return HasBit(_radars[radar], Index(column, row, layer));
    }

    /// <summary>Перечисляет покрытые ячейки в порядке X, Y, Z для всех радаров или для одного радара.</summary>
    public IEnumerable<int> CoveredIndices(int? radar = null)
    {
        if (radar is int index && (uint)index >= (uint)_radars.Length)
            throw new ArgumentOutOfRangeException(nameof(radar));
        ulong[] mask = radar is int selected ? _radars[selected] : _combined;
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

    /// <summary>Проверяет индексы и переводит их в порядок X, Y, Z.</summary>
    private int Index(int column, int row, int layer)
    {
        if ((uint)column >= (uint)Columns || (uint)row >= (uint)Rows || (uint)layer >= (uint)Layers)
            throw new ArgumentOutOfRangeException(nameof(column), "Индекс ячейки выходит за сетку.");
        return (layer * Rows + row) * Columns + column;
    }

    /// <summary>Читает один бит покрытия.</summary>
    private static bool HasBit(ulong[] mask, int index) => (mask[index / 64] & (1UL << (index % 64))) != 0;
}

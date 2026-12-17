namespace SceneGenerator.Core.Geometry;

/// <summary>Индекс габаритов. Номера контуров соответствуют порядку добавления.</summary>
public sealed class FootprintGrid
{
    private readonly double _cellSize;
    private readonly List<Polygon2D> _items = [];
    private readonly Dictionary<(int X, int Y), List<int>> _cells = [];
    private readonly List<int> _large = [];

    public FootprintGrid(double cellSize = 50)
    {
        if (!double.IsFinite(cellSize) || cellSize <= 0) throw new ArgumentOutOfRangeException(nameof(cellSize));
        _cellSize = cellSize;
    }

    private int Cell(double coordinate) =>
        (int)Math.Clamp(Math.Floor(coordinate / _cellSize), int.MinValue + 1, int.MaxValue - 1);

    public void Add(Polygon2D p)
    {
        int index = _items.Count;
        _items.Add(p);
        int x0 = Cell(p.MinX), x1 = Cell(p.MaxX), y0 = Cell(p.MinY), y1 = Cell(p.MaxY);
        // Ограничиваем расход памяти для крупных промышленных площадок и протяжённых КИИ.
        if ((x1 - (double)x0 + 1) * (y1 - (double)y0 + 1) > 256)
        {
            _large.Add(index);
            return;
        }

        for (int x = x0; x <= x1; x++)
        for (int y = y0; y <= y1; y++)
        {
            if (!_cells.TryGetValue((x, y), out var list)) _cells[(x, y)] = list = [];
            list.Add(index);
        }
    }

    /// <summary>Возвращает уникальные кандидаты в исходном порядке. Точную геометрию проверяет вызывающий код.</summary>
    public List<int> Query(double minX, double minY, double maxX, double maxY)
    {
        var result = new List<int>();
        if (minX > maxX || minY > maxY) return result;
        int x0 = Cell(minX), x1 = Cell(maxX), y0 = Cell(minY), y1 = Cell(maxY);
        bool Visible(Polygon2D p) => p.MinX <= maxX && p.MinY <= maxY && p.MaxX >= minX && p.MaxY >= minY;

        // Для общего плана обход плотного массива дешевле перебора всех ячеек и сортировки.
        if ((x1 - (double)x0 + 1) * (y1 - (double)y0 + 1) >= _items.Count)
        {
            for (int i = 0; i < _items.Count; i++)
                if (Visible(_items[i])) result.Add(i);
            return result;
        }

        for (int x = x0; x <= x1; x++)
        for (int y = y0; y <= y1; y++)
        {
            if (!_cells.TryGetValue((x, y), out var list)) continue;
            foreach (int i in list)
            {
                var p = _items[i];
                // Выдаём объект только в первой общей ячейке запроса и его габаритов.
                if (Visible(p) && x == Math.Max(x0, Cell(p.MinX)) && y == Math.Max(y0, Cell(p.MinY)))
                    result.Add(i);
            }
        }
        foreach (int i in _large)
            if (Visible(_items[i])) result.Add(i);
        result.Sort();
        return result;
    }
}

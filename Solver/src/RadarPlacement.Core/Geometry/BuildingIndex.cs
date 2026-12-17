namespace RadarPlacement.Core.Geometry;

// Неизменяемое дерево габаритов. В листьях сохраняем исходный индекс здания:
// сначала крыши, затем помехи. Высоту и точный контур проверяем после отсечения.
internal sealed class BuildingIndex
{
    private readonly Footprint2D[] _shapes;
    private readonly int[] _order;
    private readonly int _roofCount;
    private readonly Node _root;

    private sealed record Node(double Left, double Bottom, double Right, double Top,
        int Start, int End, Node? A = null, Node? B = null);

    internal BuildingIndex(Footprint2D[] shapes, int roofCount)
    {
        _shapes = shapes;
        _roofCount = roofCount;
        _order = Enumerable.Range(0, shapes.Length).ToArray();
        _root = Build(0, shapes.Length);
        for (int i = 1; i < shapes.Length; i++)
            if (Overlaps(_root, i))
                throw new ArgumentException($"Здание {i} пересекается с предыдущим.", $"objects[{i}].geometry");
    }

    private Node Build(int start, int end)
    {
        var p = _shapes[_order[start]];
        double x = p.MinX, y = p.MinY, r = p.MaxX, t = p.MaxY;
        for (int i = start + 1; i < end; i++)
        {
            p = _shapes[_order[i]];
            x = Math.Min(x, p.MinX); y = Math.Min(y, p.MinY);
            r = Math.Max(r, p.MaxX); t = Math.Max(t, p.MaxY);
        }
        if (end - start <= 8) return new(x, y, r, t, start, end);
        bool horizontal = r - x >= t - y;
        Array.Sort(_order, start, end - start, Comparer<int>.Create((a, b) => horizontal
            ? _shapes[a].MinX.CompareTo(_shapes[b].MinX) : _shapes[a].MinY.CompareTo(_shapes[b].MinY)));
        int middle = (start + end) / 2;
        return new(x, y, r, t, start, end, Build(start, middle), Build(middle, end));
    }

    private bool Overlaps(Node n, int index)
    {
        var p = _shapes[index];
        if (p.MinX >= n.Right || p.MaxX <= n.Left || p.MinY >= n.Top || p.MaxY <= n.Bottom) return false;
        if (n.A != null) return Overlaps(n.A, index) || Overlaps(n.B!, index);
        for (int i = n.Start; i < n.End; i++)
            if (_order[i] < index && p.OverlapsInterior(_shapes[_order[i]])) return true;
        return false;
    }

    internal bool Contains(Point2D point, double z = 0, Building3D[]? buildings = null) => Contains(_root, point, z, buildings);

    private bool Contains(Node n, Point2D point, double z, Building3D[]? buildings)
    {
        if (point.X < n.Left || point.X > n.Right || point.Y < n.Bottom || point.Y > n.Top) return false;
        if (n.A != null) return Contains(n.A, point, z, buildings) || Contains(n.B!, point, z, buildings);
        for (int i = n.Start; i < n.End; i++)
        {
            int id = _order[i];
            if ((buildings == null || z >= buildings[id].BaseElevation && z <= buildings[id].RoofElevation) && _shapes[id].Contains(point)) return true;
        }
        return false;
    }

    internal bool Blocks(Point3D a, Point3D b, IReadOnlyList<Building3D>? obstacles = null) =>
        Blocks(_root, a, b, obstacles);

    private bool Blocks(Node n, Point3D a, Point3D b, IReadOnlyList<Building3D>? obstacles)
    {
        double enter = 0, exit = 1;
        if (!Visibility2D.ClipAxis(a.X, b.X - a.X, n.Left, n.Right, ref enter, ref exit) ||
            !Visibility2D.ClipAxis(a.Y, b.Y - a.Y, n.Bottom, n.Top, ref enter, ref exit)) return false;
        if (n.A != null) return Blocks(n.A, a, b, obstacles) || Blocks(n.B!, a, b, obstacles);
        for (int i = n.Start; i < n.End; i++)
        {
            int id = _order[i];
            if (id < _roofCount) continue;
            if (obstacles == null ? Visibility2D.BlocksSegment(_shapes[id], a.Horizontal, b.Horizontal)
                : Visibility3D.BlocksSegment(obstacles[id - _roofCount], a, b)) return true;
        }
        return false;
    }
}

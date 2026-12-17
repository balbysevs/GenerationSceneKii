namespace RadarPlacement.Core.Geometry;

// Неизменяемое дерево габаритов. В листьях сохраняем исходный индекс здания:
// сначала крыши, затем помехи.
internal sealed class BuildingIndex
{
    private readonly Footprint2D[] _shapes;
    private readonly Building3D[]? _buildings;
    private readonly int[] _order;
    private readonly int _roofCount;
    private readonly Node _root;

    private sealed record Node(double Left, double Bottom, double Right, double Top,
        double MinZ, double MaxZ, int Start, int End, Node? A = null, Node? B = null);

    internal BuildingIndex(Rectangle2D bounds, Footprint2D[] shapes, int roofCount, Building3D[]? buildings = null)
    {
        _shapes = shapes;
        _buildings = buildings;
        _roofCount = roofCount;
        for (int i = 0; i < shapes.Length; i++)
            if (shapes[i] is null || !bounds.Contains(shapes[i]))
                throw new ArgumentException($"Здание {i} отсутствует или выходит за границы сцены.");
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
        if (end - start <= 8)
        {
            double minZ = 0, maxZ = 0;
            if (_buildings is not null)
            {
                var building = _buildings[_order[start]];
                minZ = building.BaseElevation;
                maxZ = building.RoofElevation;
                for (int i = start + 1; i < end; i++)
                {
                    building = _buildings[_order[i]];
                    minZ = Math.Min(minZ, building.BaseElevation);
                    maxZ = Math.Max(maxZ, building.RoofElevation);
                }
            }
            return new(x, y, r, t, minZ, maxZ, start, end);
        }
        bool horizontal = r - x >= t - y;
        Array.Sort(_order, start, end - start, Comparer<int>.Create((a, b) => horizontal
            ? _shapes[a].MinX.CompareTo(_shapes[b].MinX) : _shapes[a].MinY.CompareTo(_shapes[b].MinY)));
        int middle = (start + end) / 2;
        var a = Build(start, middle);
        var b = Build(middle, end);
        return new(x, y, r, t, Math.Min(a.MinZ, b.MinZ), Math.Max(a.MaxZ, b.MaxZ), start, end, a, b);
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

    internal bool Contains(Point2D point, double z = 0) => Contains(_root, point, z);

    private bool Contains(Node n, Point2D point, double z)
    {
        if (z < n.MinZ || z > n.MaxZ || point.X < n.Left || point.X > n.Right || point.Y < n.Bottom || point.Y > n.Top)
            return false;
        if (n.A != null) return Contains(n.A, point, z) || Contains(n.B!, point, z);
        for (int i = n.Start; i < n.End; i++)
        {
            int id = _order[i];
            if ((_buildings is null || z >= _buildings[id].BaseElevation && z <= _buildings[id].RoofElevation) &&
                _shapes[id].Contains(point)) return true;
        }
        return false;
    }

    internal bool Blocks(Point3D a, Point3D b) => Blocks(_root, a, b);

    private bool Blocks(Node n, Point3D a, Point3D b)
    {
        double enter = 0, exit = 1;
        if (!Visibility2D.ClipAxis(a.Z, b.Z - a.Z, n.MinZ, n.MaxZ, ref enter, ref exit) ||
            !Visibility2D.ClipAxis(a.X, b.X - a.X, n.Left, n.Right, ref enter, ref exit) ||
            !Visibility2D.ClipAxis(a.Y, b.Y - a.Y, n.Bottom, n.Top, ref enter, ref exit) || exit <= 0) return false;
        if (n.A != null) return Blocks(n.A, a, b) || Blocks(n.B!, a, b);
        for (int i = n.Start; i < n.End; i++)
        {
            int id = _order[i];
            if (id < _roofCount) continue;
            if (_buildings is null ? Visibility2D.BlocksSegment(_shapes[id], a.Horizontal, b.Horizontal)
                : Visibility3D.BlocksSegment(_buildings[id], a, b)) return true;
        }
        return false;
    }
}

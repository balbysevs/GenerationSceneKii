using SceneGenerator.Core.Geometry;

namespace SceneGenerator.Core.Models;

public class Scene
{
    private readonly List<SceneObject> _objects = new();
    private readonly List<SceneObject> _kiiObjects = new();
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);
    private FootprintGrid _grid = new();
    public IReadOnlyList<SceneObject> KiiObjects { get; }

    public string Id { get; }
    public SceneMode Mode {get;}
    public Box3D Bounds {get;}
    public IReadOnlyList<SceneObject> Objects { get; }

    /// <summary>Создаёт сцену с заданными границами и первым объектом КИИ, проверяя совместимость геометрии с режимом 2D или 3D.</summary>
    public Scene(
        string id,
        SceneMode mode,
        Box3D bounds,
        SceneObject Kii)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Идентификатор сцены не должен быть пустым", nameof(id));
        }

        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(Kii);
        if (Kii.Type != SceneObjectType.Kii)
        {
            throw new ArgumentException("Первый объект сцены должен быть КИИ.", nameof(Kii));
        }

        if (!bounds.Contains(Kii.Geometry))
        {
            throw new ArgumentException("Объект КИИ должен полностью находиться в границах сцены.", nameof(Kii));
        }
        if (mode == SceneMode.TwoD &&
            (bounds.BaseElevation != 0 || bounds.Height != 0 || Kii.Geometry.BaseElevation != 0 || Kii.Geometry.Height != 0))
            throw new ArgumentException("В режиме 2D отметки и высоты должны быть равны нулю.");
        if (mode == SceneMode.ThreeD && (bounds.Height <= 0 || Kii.Geometry.Height <= 0))
            throw new ArgumentException("В режиме 3D высоты сцены и КИИ должны быть положительными.");
        Id = id;
        Mode = mode;
        Bounds = bounds;
        
        _ids.Add(Kii.Id);
        _grid.Add(Kii.Geometry.Footprint);
        _objects.Add(Kii);
        _kiiObjects.Add(Kii);
        KiiObjects = _kiiObjects.AsReadOnly();
        Objects = _objects.AsReadOnly();
    }
    public List<int> QueryObjectIndices(double minX, double minY, double maxX, double maxY) =>
        _grid.Query(minX, minY, maxX, maxY);

    private bool Overlaps(Polygon2D footprint)
    {
        foreach (int i in _grid.Query(footprint.MinX, footprint.MinY, footprint.MaxX, footprint.MaxY))
            if (_objects[i].Geometry.Footprint.Intersects(footprint)) return true;
        return false;
    }

    /// <summary>Проверяет геометрию и уникальность идентификатора КИИ и вставляет его перед помехами.</summary>
    public void AddKii(SceneObject kii)
    {
        ArgumentNullException.ThrowIfNull(kii);
        if (kii.Type != SceneObjectType.Kii)
            throw new ArgumentException("Добавляемый объект должен быть КИИ.", nameof(kii));
        if (!Bounds.Contains(kii.Geometry) ||
            Mode == SceneMode.TwoD && (kii.Geometry.BaseElevation != 0 || kii.Geometry.Height != 0) ||
            Mode == SceneMode.ThreeD && kii.Geometry.Height <= 0)
            throw new ArgumentException("Проверьте границы и высоту объекта КИИ.", nameof(kii));
        if (_ids.Contains(kii.Id))
            throw new ArgumentException("Объект с таким идентификатором уже существует в сцене.", nameof(kii));
        if (Overlaps(kii.Geometry.Footprint))
            throw new ArgumentException($"КИИ {kii.Id} пересекается с другим объектом сцены.", nameof(kii));
        _objects.Insert(_kiiObjects.Count, kii);
        _kiiObjects.Add(kii);
        _ids.Add(kii.Id);
        if (_objects.Count == _kiiObjects.Count) _grid.Add(kii.Geometry.Footprint);
        else
        {
            // Вставка КИИ перед уже существующими помехами сдвигает их номера.
            _grid = new FootprintGrid();
            foreach (var item in _objects) _grid.Add(item.Geometry.Footprint);
        }
    }

    /// <summary>Добавляет помеху в границах сцены, если её идентификатор уникален и основание не перекрывает другие объекты.</summary>
    public void AddObstacle(SceneObject obstacle)
    {
        ArgumentNullException.ThrowIfNull(obstacle);

        if (obstacle.Type != SceneObjectType.Obstacle)
        {
            throw new ArgumentException(
                "Добавляемый объект должен быть помехой.",
                nameof(obstacle));
        }

        if (Mode == SceneMode.TwoD && (obstacle.Geometry.BaseElevation != 0 || obstacle.Geometry.Height != 0))
            throw new ArgumentException("В режиме 2D отметки и высоты должны быть равны нулю.", nameof(obstacle));
        if (Mode == SceneMode.ThreeD && obstacle.Geometry.Height <= 0)
            throw new ArgumentException("В режиме 3D высота помехи должна быть положительной.", nameof(obstacle));

        if (_ids.Contains(obstacle.Id))
        {
            throw new ArgumentException(
                "Объект с таким идентификатором уже существует в сцене.",
                nameof(obstacle));
        }

        if (!Bounds.Contains(obstacle.Geometry))
        {
            throw new ArgumentException(
                "Помеха должна полностьюю находиться в границах сцены.",
                nameof(obstacle));
        }
        if (Overlaps(obstacle.Geometry.Footprint))
        {
            throw new ArgumentException(
                "Основание помехи пересекается с другим объектом сцены.",
                nameof(obstacle));
        }
        _ids.Add(obstacle.Id);
        _grid.Add(obstacle.Geometry.Footprint);
        _objects.Add(obstacle);
    }
}
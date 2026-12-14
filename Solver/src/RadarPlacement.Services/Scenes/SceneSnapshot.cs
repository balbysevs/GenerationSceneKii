using RadarPlacement.Core.Models;

namespace RadarPlacement.Features;

/// <summary>Геометрия и идентификатор загруженной сцены, доступные сервисам расчёта.</summary>
public sealed class SceneSnapshot
{
    private readonly Scene2D? _planar;
    /// <summary>Плоская модель. Для пространственной сцены используйте SpatialScene.</summary>
    public Scene2D Scene => _planar ?? throw new InvalidOperationException("Сцена имеет режим 3D.");
    /// <summary>Пространственная модель либо null для сцены 2D.</summary>
    public Scene3D? SpatialScene { get; }
    /// <summary>Режим исходной сцены.</summary>
    public string Mode => SpatialScene is null ? "2D" : "3D";
    /// <summary>Горизонтальные границы для общей навигации.</summary>
    public RadarPlacement.Core.Geometry.Rectangle2D Bounds => SpatialScene?.Bounds ?? Scene.Bounds;
    /// <summary>Количество объектов-помех.</summary>
    public int ObstacleCount => SpatialScene?.Obstacles.Count ?? Scene.Obstacles.Count;
    /// <summary>Идентификатор сцены.</summary>
    public string SceneId { get; }

    /// <summary>Создаёт снимок двумерной сцены.</summary>
    public SceneSnapshot(Scene2D scene, string sceneId)
    {
        _planar = scene ?? throw new ArgumentNullException(nameof(scene));
        SceneId = sceneId;
    }

    /// <summary>Создаёт снимок пространственной сцены.</summary>
    public SceneSnapshot(Scene3D scene, string sceneId)
    {
        SpatialScene = scene ?? throw new ArgumentNullException(nameof(scene));
        SceneId = sceneId;
    }
}

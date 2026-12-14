using System.Text.Json;
using RadarPlacement.Core.Geometry;
using RadarPlacement.Serialization.Internal;

namespace RadarPlacement.Serialization;

/// <summary>Читает границы сцены и проверяет прямоугольный контур каждого здания.</summary>
internal static class SceneGeometryJson2D
{
    /// <summary>Читает четыре вершины основания и проверяет, что они образуют прямоугольник вдоль осей.</summary>
    internal static Rectangle2D ReadGeometry(JsonElement geometry, string path)
    {
        JsonInput.Expect(geometry, "type", "polygonPrism", path);
        JsonInput.Zero(geometry, "baseElevation", path);
        JsonInput.Zero(geometry, "height", path);
        return ReadFootprint(geometry, path);
    }

    /// <summary>Читает прямоугольное основание, общее для плоских и пространственных зданий.</summary>
    internal static Rectangle2D ReadFootprint(JsonElement geometry, string path)
    {
        var footprint = JsonInput.Object(geometry, "footprint", path);
        string footprintPath = path + ".footprint";
        if (JsonInput.Array(footprint, "holes", footprintPath).GetArrayLength() != 0)
            throw new RadarJsonException(footprintPath + ".holes", "Внутренние контуры пока не поддерживаются.");
        var outer = JsonInput.Array(footprint, "outer", footprintPath);
        if (outer.GetArrayLength() != 4)
            throw new RadarJsonException(footprintPath + ".outer", "Требуются четыре вершины без повторения первой в конце.");
        var points = outer.EnumerateArray().Select((p, i) => new Point2D(
            JsonInput.Number(p, "x", $"{footprintPath}.outer[{i}]"),
            JsonInput.Number(p, "y", $"{footprintPath}.outer[{i}]"))).ToArray();
        var rectangle = CreateRectangle(points.Min(p => p.X), points.Min(p => p.Y),
            points.Max(p => p.X), points.Max(p => p.Y), footprintPath + ".outer");
        ValidateRectangleContour(points, rectangle, footprintPath + ".outer");
        return rectangle;
    }

    /// <summary>Проверяет нулевую отметку высоты и возвращает плоские координаты точки.</summary>
    private static Point2D ReadPoint3DAs2D(JsonElement point, string path)
    {
        JsonInput.Zero(point, "z", path);
        return new(JsonInput.Number(point, "x", path), JsonInput.Number(point, "y", path));
    }

    /// <summary>Создаёт прямоугольник и привязывает ошибку его размеров к пути в JSON.</summary>
    private static Rectangle2D CreateRectangle(double minX, double minY, double maxX, double maxY, string path)
    {
        try { return new(minX, minY, maxX, maxY); }
        catch (ArgumentException exception) { throw new RadarJsonException(path, exception.Message, exception); }
    }

    /// <summary>Читает минимальную и максимальную точки, ограничивающие сцену.</summary>
    internal static Rectangle2D ReadBounds(JsonElement root)
    {
        var boundsJson = JsonInput.Object(root, "bounds", "$");
        var min = ReadPoint3DAs2D(JsonInput.Object(boundsJson, "min", "$.bounds"), "$.bounds.min");
        var max = ReadPoint3DAs2D(JsonInput.Object(boundsJson, "max", "$.bounds"), "$.bounds.max");
        return CreateRectangle(min.X, min.Y, max.X, max.Y, "$.bounds");
    }

    /// <summary>Проверяет уникальность углов и последовательный обход сторон прямоугольника.</summary>
    private static void ValidateRectangleContour(Point2D[] points, Rectangle2D rectangle, string path)
    {
        // Одного bounding box недостаточно: иначе повёрнутый прямоугольник или
        // самопересекающийся контур незаметно превратится в совсем другое препятствие.
        if (points.Distinct().Count() != 4 || points.Any(p =>
                (p.X != rectangle.MinX && p.X != rectangle.MaxX) ||
                (p.Y != rectangle.MinY && p.Y != rectangle.MaxY)))
            throw new RadarJsonException(path, "Поддерживаются только прямоугольники вдоль осей.");
        for (int i = 0; i < points.Length; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Length];
            if (!((a.X == b.X) ^ (a.Y == b.Y)))
                throw new RadarJsonException(path, "Вершины должны идти по периметру, без диагоналей.");
        }
    }
}

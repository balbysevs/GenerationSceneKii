using SceneGenerator.Core.Geometry;

namespace SceneGenerator.OpenStreetMap;

public interface ICoordinateProjector
{
    /// <summary>Преобразует широту и долготу в координаты на локальной плоскости.</summary>
    Point2D Project(double latitude, double longitude);
}



public sealed class LocalCoordinateProjector : ICoordinateProjector
{
    private readonly double _lat, _lon, _x, _y, _z, _offsetX, _offsetY;

    /// <summary>Фиксирует географический центр участка и смещения локальных координат до центра сцены.</summary>
    public LocalCoordinateProjector(OsmImportOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _lat = options.Latitude * Math.PI / 180;
        _lon = options.Longitude * Math.PI / 180;
        (_x, _y, _z) = ToEcef(_lat, _lon);
        _offsetX = options.Length / 2;
        _offsetY = options.Width / 2;
    }

    /// <summary>Переводит координаты WGS84 в локальные метры: X направлена на восток, Y на север, географический центр соответствует центру участка.</summary>
    public Point2D Project(double latitude, double longitude)
    {
        if (!double.IsFinite(latitude) || Math.Abs(latitude) > 90 ||
            !double.IsFinite(longitude) || Math.Abs(longitude) > 180)
            throw new ArgumentException("Некорректные географические координаты здания.");
        double latitudeRadians = latitude * Math.PI / 180;
        double longitudeRadians = longitude * Math.PI / 180;
        double alignment = Math.Sin(latitudeRadians) * Math.Sin(_lat) +
            Math.Cos(latitudeRadians) * Math.Cos(_lat) * Math.Cos(longitudeRadians - _lon);
        if (alignment < 0.99)
            throw new ArgumentException("Координаты здания слишком далеко от выбранной локальной области.");
        var (x, y, z) = ToEcef(latitudeRadians, longitudeRadians);
        double dx = x - _x, dy = y - _y, dz = z - _z;
        return new Point2D(_offsetX - Math.Sin(_lon) * dx + Math.Cos(_lon) * dy,
            _offsetY - Math.Sin(_lat) * Math.Cos(_lon) * dx - Math.Sin(_lat) * Math.Sin(_lon) * dy + Math.Cos(_lat) * dz);
    }

    /// <summary>Пересечение нормали к локальной плоскости с поверхностью WGS84.</summary>
    public (double Latitude, double Longitude) Unproject(Point2D point)
    {
        const double a = 6378137, k = 1 - 6.6943799901413165e-3;
        double east = point.X - _offsetX, north = point.Y - _offsetY;
        double s = Math.Sin(_lat), c = Math.Cos(_lat);
        // Поворачиваем вокруг оси Земли на −lon. В этой системе восток совпадает с Y.
        double x = Math.Sqrt(_x * _x + _y * _y) - s * north, z = _z + c * north;
        double aa = c * c + s * s / k, bb = x * c + z * s / k;
        double cc = x * x + east * east + z * z / k - a * a;
        double up = -cc / (bb + Math.Sqrt(bb * bb - aa * cc));
        x += up * c;
        z += up * s;
        return (Math.Atan2(z, k * double.Hypot(x, east)) * 180 / Math.PI,
            (_lon + Math.Atan2(east, x)) * 180 / Math.PI);
    }

    /// <summary>Переводит широту и долготу в радианах в геоцентрические координаты WGS84 на поверхности эллипсоида.</summary>
    private static (double X, double Y, double Z) ToEcef(double latitude, double longitude)
    {
        const double a = 6378137;
        const double e2 = 6.6943799901413165e-3;
        double sin = Math.Sin(latitude), cos = Math.Cos(latitude);
        double n = a / Math.Sqrt(1 - e2 * sin * sin);
        return (n * cos * Math.Cos(longitude), n * cos * Math.Sin(longitude), n * (1 - e2) * sin);
    }
}

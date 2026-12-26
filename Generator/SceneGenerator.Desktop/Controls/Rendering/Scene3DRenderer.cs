using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Vector3 = System.Numerics.Vector3;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SceneGenerator.Core.Geometry;
using SceneGenerator.Core.Models;

namespace SceneGenerator.Desktop.Controls.Rendering;


internal sealed class Scene3DRenderer : IDisposable
{
    private const int LargeSceneCount = 500;
    private const double MotionMarkerSize = 6;
    private static readonly ParallelOptions ParallelLimits = new(){ MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) };
    private Scene? _scene;
    private SceneProjection3D _projection;
    private Color _kiiColor, _obstacleColor;
    private int _objectCount;
    private readonly Dictionary<Polygon2D, Point2D> _centers = [];
    private readonly List<double> _crossings = [];
    // Временный буфер для однотипных крыш, без массива на каждое здание в каждом кадре.
    private readonly Dictionary<int, Vertex[][]> _simpleRoofs = [];
    private int _width, _height;
    private double _scaleX, _scaleY;
    private int[] _pixels = [], _displayPixels = [], _owners = [];
    private float[] _depth = [];
    private readonly SurfaceLayer _coverageLayer = new(isShadow: false);
    private readonly SurfaceLayer _shadowLayer = new(isShadow: true);
    private SpatialCoverageSurface? _surface;
    private SpatialCoverageSurface? _shadowSurface;
    private SpatialBlindZones? _blindZones;
    private double? _sliceElevation;
    private WriteableBitmap? _fullImage, _motionImage;
    private bool _moving;
    private WriteableBitmap? Image => _moving ? _motionImage : _fullImage;
    private Vertex[] _surfaceVertices = [];
    private bool _onlyKii;
    private bool _dirty;
    private int _highlighted = -2;

    /// <summary>Перестраивает кадр при изменении сцены, проекции или слоёв покрытия и радиотени.</summary>
    public void Update(Scene scene, SceneProjection3D projection, Color kiiColor, Color obstacleColor,
        SpatialCoverageSurface? surface = null, SpatialCoverageSurface? shadows = null, bool onlyKii = false,
        SpatialBlindZones? blindZones = null, double? sliceElevation = null, bool interacting = false)
    {
        bool moving = interacting && !onlyKii && (scene.Objects.Count >= LargeSceneCount ||
            (surface?.Triangles.Length ?? 0) + (shadows?.Triangles.Length ?? 0) >= 20_000 ||
            (blindZones is not null && (shadows is not null || sliceElevation.HasValue)));
        if (_moving == moving && _onlyKii == onlyKii && ReferenceEquals(scene, _scene) && scene.Objects.Count == _objectCount &&
            projection == _projection && kiiColor == _kiiColor && obstacleColor == _obstacleColor &&
            ReferenceEquals(blindZones, _blindZones) && sliceElevation == _sliceElevation &&
            ReferenceEquals(surface, _surface) && ReferenceEquals(shadows, _shadowSurface) && Image is not null) return;
        if (!ReferenceEquals(scene, _scene)) _centers.Clear();
        _moving = moving;
        _onlyKii = onlyKii;
        _scene = scene; _projection = projection; _kiiColor = kiiColor; _obstacleColor = obstacleColor;
        _objectCount = scene.Objects.Count;
        _surface = surface;
        _shadowSurface = shadows;
        _blindZones = blindZones;
        _sliceElevation = sliceElevation;
        // Обе картинки используют общие буферы. Вернувшись к полному качеству,
        // заново строим и изображение, и точную карту глубины для наведения.
        double resolution = moving
            ? Math.Min(1, Math.Min(640 / projection.Plot.Width, 420 / projection.Plot.Height))
            : Math.Min(2, Math.Min(1600 / projection.Plot.Width, 1200 / projection.Plot.Height));
        int width = Math.Max(1, (int)Math.Ceiling(projection.Plot.Width * resolution));
        int height = Math.Max(1, (int)Math.Ceiling(projection.Plot.Height * resolution));
        ref var image = ref (moving ? ref _motionImage : ref _fullImage);
        var size = new PixelSize(width, height);
        if (image is null || image.PixelSize != size)
        {
            image?.Dispose();
            image = new WriteableBitmap(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        }
        _width = width; _height = height;
        int length = width * height;
        if (_pixels.Length < length)
        {
            _pixels = new int[length]; _displayPixels = new int[length];
            _depth = new float[length]; _owners = new int[length];
        }
        _scaleX = width / projection.Plot.Width; _scaleY = height / projection.Plot.Height;
        Array.Clear(_pixels, 0, length);
        Array.Fill(_depth, float.NegativeInfinity, 0, length);
        Array.Fill(_owners, -1, 0, length);
        // Видимая область на плане ограничена лучами через углы окна на высоте земли и самых высоких крыш.
        var plot = projection.Plot.Inflate(4);
        double shift = scene.Bounds.Height * projection.VerticalScale * projection.UpZ * projection.Scale;
        Point2D[] corners = [
            projection.ToGround(plot.TopLeft), projection.ToGround(plot.TopRight),
            projection.ToGround(plot.BottomLeft + new Vector(0, shift)),
            projection.ToGround(plot.BottomRight + new Vector(0, shift))
        ];
        double minX = corners.Min(p => p.X), minY = corners.Min(p => p.Y);
        double maxX = corners.Max(p => p.X), maxY = corners.Max(p => p.Y);
        var bounds = scene.Bounds.Footprint;
        if (minX <= bounds.MinX && minY <= bounds.MinY && maxX >= bounds.MaxX && maxY >= bounds.MaxY)
        {
            // На общем плане не создаём список всех индексов города каждый кадр.
            int count = onlyKii ? scene.KiiObjects.Count : scene.Objects.Count;
            for (int i = 0; i < count; i++) DrawObject(scene.Objects[i], i);
            for (int i = 0; i < count; i++) DrawMarker(scene.Objects[i], i);
        }
        else
        {
            var visible = scene.QueryObjectIndices(minX, minY, maxX, maxY);
            if (onlyKii) visible.RemoveAll(i => scene.Objects[i].Type != SceneObjectType.Kii);
            foreach (int index in visible) DrawObject(scene.Objects[index], index);
            foreach (int index in visible) DrawMarker(scene.Objects[index], index);
        }
        if (surface is not null) DrawSurface(surface, _coverageLayer);
        if (shadows is not null) DrawSurface(shadows, _shadowLayer);
        // Во время движения камеры пропускаем попиксельное уточнение теней; точный кадр строится после отпускания.
        if (blindZones is not null && ((shadows is not null && !moving) || sliceElevation.HasValue))
            ApplyBlindZones(blindZones, sliceElevation, checkVolume: !moving);
        _dirty = true;
    }

    // В просвете передней грани за ней может быть виден другой участок общей тени.
    private void ApplyBlindZones(SpatialBlindZones zones, double? sliceElevation, bool checkVolume = true)
    {
        int sliceColor = Pack(Color.FromArgb(191, 206, 121, 71), 1);
        Parallel.For(0, _height, ParallelLimits, y =>
        {
            double screenY = _projection.Plot.Y + (y + .5) / _scaleY;
            double planeDepth = sliceElevation is double z ? _projection.DepthOnHorizontalPlane(screenY, z) : 0;
            for (int x = 0; x < _width; x++)
            {
                int index = y * _width + x;
                bool volume = checkVolume && _shadowSurface is not null && _shadowLayer.Colors[index] != 0;
                bool slice = sliceElevation.HasValue && planeDepth >= _depth[index];
                if (!volume && !slice) continue;
                var screen = new Point(_projection.Plot.X + (x + .5) / _scaleX, screenY);
                if (volume)
                {
                    float back = Math.Max(_shadowLayer.BackDepth[index], _depth[index]);
                    if (zones.FindBlindDepth(_projection, screen, _shadowLayer.Depth[index], back) is float depth)
                        _shadowLayer.Depth[index] = depth;
                    else
                        _shadowLayer.Colors[index] = 0;
                }
                // Срез проверяется на точной высоте ползунка даже между слоями сетки.
                if (slice)
                {
                    var p = _projection.Unproject(screen, planeDepth);
                    if (zones.IsBlind(new(p.X, p.Y, sliceElevation!.Value)))
                        _pixels[index] = Blend(_pixels[index], sliceColor);
                }
            }
        });
    }

    public SceneObject? FindObjectAt(Point screen)
    {
        if (_scene is null || !_projection.Plot.Contains(screen)) return null;
        int x = (int)((screen.X - _projection.Plot.X) * _scaleX);
        int y = (int)((screen.Y - _projection.Plot.Y) * _scaleY);
        if (x < 0 || y < 0 || x >= _width || y >= _height) return null;
        int index = _owners[y * _width + x];
        return index < 0 ? null : _scene.Objects[index];
    }

    public bool TryGetHitPoint(Point screen, out Point3D point)
    {
        point = null!;
        if (FindObjectAt(screen) is null) return false;
        int x = (int)((screen.X - _projection.Plot.X) * _scaleX);
        int y = (int)((screen.Y - _projection.Plot.Y) * _scaleY);
        point = _projection.Unproject(screen, _depth[y * _width + x]);
        return true;
    }

    public WriteableBitmap GetImage(SceneObject? hovered)
    {
        int highlighted = hovered is null || _scene is null ? -1 : IndexOf(hovered);
        if (_dirty || highlighted != _highlighted)
        {
            Array.Copy(_pixels, _displayPixels, _width * _height);
            if (highlighted >= 0)
            {
                int outline = Pack(_kiiColor, 1);
                for (int y = 0; y < _height; y++)
                for (int x = 0; x < _width; x++)
                {
                    int i = y * _width + x;
                    if (_owners[i] != highlighted) continue;
                    bool edge = x == 0 || y == 0 || x == _width - 1 || y == _height - 1 ||
                        _owners[i - 1] != highlighted || _owners[i + 1] != highlighted ||
                        _owners[i - _width] != highlighted || _owners[i + _width] != highlighted;
                    _displayPixels[i] = edge ? outline : Lighten(_pixels[i]);
                }
            }
            ComposeSurfaceLayers();
            using var frame = Image!.Lock();
            for (int y = 0; y < _height; y++)
                Marshal.Copy(_displayPixels, y * _width, IntPtr.Add(frame.Address, y * frame.RowBytes), _width);
            _dirty = false; _highlighted = highlighted;
        }
        return Image!;
    }

    /// <summary>Накладывает полупрозрачные слои покрытия и радиотени в порядке их глубины.</summary>
    private void ComposeSurfaceLayers()
    {
        if (_surface is null && _shadowSurface is null) return;

        for (int index = 0; index < _width * _height; index++)
        {
            int coverage = _surface is null ? 0 : _coverageLayer.Colors[index];
            int shadow = _shadowSurface is null ? 0 : _shadowLayer.Colors[index];
            if (coverage == 0 && shadow == 0) continue;

            int pixel = _displayPixels[index];
            if (shadow == 0) pixel = Blend(pixel, coverage);
            else if (coverage == 0) pixel = Blend(pixel, shadow);
            else if (_coverageLayer.Depth[index] >= _shadowLayer.Depth[index]) pixel = Blend(Blend(pixel, shadow), coverage);
            else pixel = Blend(Blend(pixel, coverage), shadow);
            _displayPixels[index] = pixel;
        }
    }

    private int IndexOf(SceneObject item)
    {
        for (int i = 0; i < _scene!.Objects.Count; i++) if (ReferenceEquals(item, _scene.Objects[i])) return i;
        return -1;
    }

    private Vertex Project(Point2D point, double z)
    {
        Point screen = _projection.ToScreen(point.X, point.Y, z);
        return new Vertex((screen.X - _projection.Plot.X) * _scaleX,
            (screen.Y - _projection.Plot.Y) * _scaleY, _projection.Depth(point.X, point.Y, z));
    }

    private void DrawObject(SceneObject item, int owner)
    {
        PolygonPrism3D prism = item.Geometry;
        Color color = item.Type == SceneObjectType.Kii ? _kiiColor : _obstacleColor;
        // При отдалении заменяем только маленькие невысокие помехи маркером с глубиной и номером объекта.
        double size = Math.Max(prism.Size.Length, prism.Size.Width) * _projection.Scale;
        bool simplify = _moving && item.Type != SceneObjectType.Kii;
        if (_objectCount >= LargeSceneCount && item.Type != SceneObjectType.Kii &&
            size < (simplify ? MotionMarkerSize / _scaleX : 3) &&
            prism.Height * _projection.VerticalScale * _projection.UpZ * _projection.Scale < (simplify ? 3 / _scaleY : 2)) return;

        var polygon = prism.Footprint;
        int count = polygon.Outer.Count;
        Vertex[][] tops;
        if (polygon.Holes.Count == 0 && count <= 64)
        {
            if (!_simpleRoofs.TryGetValue(count, out var buffer)) _simpleRoofs[count] = buffer = [new Vertex[count]];
            tops = buffer;
        }
        else tops = new Vertex[1 + polygon.Holes.Count][];

        double roof = prism.BaseElevation + prism.Height;
        double minY = double.PositiveInfinity, maxY = double.NegativeInfinity;
        for (int r = 0; r < tops.Length; r++)
        {
            var ring = r == 0 ? polygon.Outer : polygon.Holes[r - 1];
            var top = tops[r] ??= new Vertex[ring.Count];
            for (int i = 0; i < ring.Count; i++)
            {
                top[i] = Project(ring[i], roof);
                minY = Math.Min(minY, top[i].Y);
                maxY = Math.Max(maxY, top[i].Y);
            }
        }
        double wallHeight = prism.Height * _projection.VerticalScale * _projection.UpZ * _projection.Scale * _scaleY;
        if (minY > _height + 1 || maxY + wallHeight < -1) return;
        DrawRoof(tops, roof, owner, Pack(color, 1.08), minY, maxY);
        int outline = Pack(color, .55);
        for (int ringIndex = 0; ringIndex < tops.Length; ringIndex++)
        {
            var ring = ringIndex == 0 ? polygon.Outer : polygon.Holes[ringIndex - 1];
            Vertex[] top = tops[ringIndex];
            for (int i = 0; i < ring.Count; i++)
            {
                int next = (i + 1) % ring.Count;
                Vertex a = Project(ring[i], prism.BaseElevation), b = Project(ring[next], prism.BaseElevation);
                double dx = ring[next].X - ring[i].X, dy = ring[next].Y - ring[i].Y;
                double light = Math.Max(0, (-.4 * dy + .6 * dx) / Math.Sqrt(dx * dx + dy * dy));
                int fill = Pack(color, .62 + .28 * light);
                DrawTriangle(a, b, top[next], owner, fill);
                DrawTriangle(a, top[next], top[i], owner, fill);
                if (!simplify || size * _scaleX >= 20)
                {
                    DrawLine(a, b, owner, outline);
                    DrawLine(a, top[i], owner, outline);
                }
                DrawLine(top[i], top[next], owner, outline);
            }
        }
    }

    private void DrawRoof(Vertex[][] rings, double roofZ, int owner, int color, double minY, double maxY)
    {
        int start = Math.Max(0, (int)Math.Ceiling(minY - .5));
        int end = Math.Min(_height - 1, (int)Math.Floor(maxY - .5));
        var crossings = _crossings;
        for (int y = start; y <= end; y++)
        {
            crossings.Clear();
            double py = y + .5;
            foreach (Vertex[] ring in rings)
            for (int i = 0; i < ring.Length; i++)
            {
                Vertex a = ring[i], b = ring[(i + 1) % ring.Length];
                if ((a.Y > py) != (b.Y > py)) crossings.Add(a.X + (py - a.Y) / (b.Y - a.Y) * (b.X - a.X));
            }
            crossings.Sort();
            double depth = _projection.DepthOnHorizontalPlane(_projection.Plot.Y + py / _scaleY, roofZ);
            for (int i = 0; i + 1 < crossings.Count; i += 2)
            {
                int left = Math.Max(0, (int)Math.Ceiling(crossings[i] - .5));
                int right = Math.Min(_width - 1, (int)Math.Floor(crossings[i + 1] - .5));
                for (int x = left; x <= right; x++) Pixel(x, y, depth, owner, color);
            }
        }
    }

    /// <summary>Проецирует треугольники слоя и вычисляет освещение по нормалям вершин.</summary>
    private void DrawSurface(SpatialCoverageSurface surface, SurfaceLayer layer)
    {
        // BackDepth нужен только для FindBlindDepth, который пропускается в режиме moving.
        layer.Reset(_width * _height, layer.IsShadow && _blindZones is not null && !_moving);
        var eye = new Vector3((float)_projection.DepthX, (float)_projection.DepthY, (float)_projection.DepthZ);
        var up = new Vector3((float)_projection.UpX, (float)_projection.UpY, (float)_projection.UpZ);
        var right = new Vector3((float)_projection.RightX, (float)_projection.RightY, 0);
        var light = Vector3.Normalize(.55f * eye + .72f * up - .32f * right);
        if (_surfaceVertices.Length < surface.Vertices.Length) _surfaceVertices = new Vertex[surface.Vertices.Length];
        var vertices = _surfaceVertices;
        var origin = surface.Origin;
        var verticalScale = (float)_projection.VerticalScale;
        void TransformVertex(int index)
        {
            var position = surface.Vertices[index];
            var normal = surface.Normals[index];
            normal.Z /= verticalScale;
            normal = Vector3.Normalize(normal);
            double x = origin.X + position.X;
            double y = origin.Y + position.Y;
            double z = origin.Z + position.Z;
            Point screen = _projection.ToScreen(x, y, z);
            vertices[index] = new Vertex((screen.X - _projection.Plot.X) * _scaleX,
                (screen.Y - _projection.Plot.Y) * _scaleY, _projection.Depth(x, y, z),
                Math.Max(0, Vector3.Dot(normal, light)), 1 - Math.Abs(Vector3.Dot(normal, eye)));
        }
        if (surface.Vertices.Length >= 50_000)
            Parallel.For(0, surface.Vertices.Length, ParallelLimits, TransformVertex);
        else
            for (int index = 0; index < surface.Vertices.Length; index++) TransformVertex(index);
        foreach (var (a, b, c) in surface.Triangles)
            DrawTriangle(vertices[a], vertices[b], vertices[c], owner: -1, color: 0, layer: layer);
    }

    private void DrawTriangle(Vertex a, Vertex b, Vertex c, int owner, int color, SurfaceLayer? layer = null)
    {
        double area = Cross(a, b, c.X, c.Y);
        if (Math.Abs(area) < 1e-9) return;
        int left = Math.Max(0, (int)Math.Floor(Math.Min(a.X, Math.Min(b.X, c.X))));
        int right = Math.Min(_width - 1, (int)Math.Ceiling(Math.Max(a.X, Math.Max(b.X, c.X))));
        if (left > right) return;
        // Выборка идёт по центрам пикселей. Узкие грани часто не задевают ни одной строки.
        int top = Math.Max(0, (int)Math.Ceiling(Math.Min(a.Y, Math.Min(b.Y, c.Y)) - .500001));
        int bottom = Math.Min(_height - 1, (int)Math.Floor(Math.Max(a.Y, Math.Max(b.Y, c.Y)) - .499999));
        if (top > bottom) return;

        double waStep = -(c.Y - b.Y) / area;
        double wbStep = -(a.Y - c.Y) / area;
        double wcStep = -waStep - wbStep;
        double depthStep = waStep * (a.Depth - c.Depth) + wbStep * (b.Depth - c.Depth);
        for (int y = top; y <= bottom; y++)
        {
            double wa = Cross(b, c, .5, y + .5) / area;
            double wb = Cross(c, a, .5, y + .5) / area;
            double first = left, last = right;

            if (!ClipWeight(wa, waStep, ref first, ref last) ||
                !ClipWeight(wb, wbStep, ref first, ref last) ||
                !ClipWeight(1 - wa - wb, wcStep, ref first, ref last)) continue;
            int start = (int)Math.Ceiling(first), end = (int)Math.Floor(last);
            double startA = wa + waStep * start;
            double startB = wb + wbStep * start;
            double depth = startA * (a.Depth - c.Depth) + startB * (b.Depth - c.Depth) + c.Depth;
            if (layer is not null)
            {
                double light = startA * (a.Light - c.Light) + startB * (b.Light - c.Light) + c.Light;
                double rim = startA * (a.Rim - c.Rim) + startB * (b.Rim - c.Rim) + c.Rim;
                double lightStep = waStep * (a.Light - c.Light) + wbStep * (b.Light - c.Light);
                double rimStep = waStep * (a.Rim - c.Rim) + wbStep * (b.Rim - c.Rim);
                for (int x = start; x <= end; x++, depth += depthStep, light += lightStep, rim += rimStep)
                    SurfacePixel(layer, x, y, depth, light, rim);
            }
            else
            {
                for (int x = start; x <= end; x++, depth += depthStep)
                    Pixel(x, y, depth, owner, color);
            }
        }
    }

    private static bool ClipWeight(double value, double step, ref double first, ref double last)
    {
        if (step == 0) return value >= -1e-9;
        double crossing = (-1e-9 - value) / step;
        if (step > 0) first = Math.Max(first, crossing);
        else last = Math.Min(last, crossing);
        return first <= last;
    }

    private static double Cross(Vertex a, Vertex b, double x, double y) => (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);

    private void DrawLine(Vertex a, Vertex b, int owner, int color)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double t0 = 0, t1 = 1;
        if (!Clip(-dx, a.X, ref t0, ref t1) || !Clip(dx, _width - 1 - a.X, ref t0, ref t1) ||
            !Clip(-dy, a.Y, ref t0, ref t1) || !Clip(dy, _height - 1 - a.Y, ref t0, ref t1)) return;
        Vertex start = Lerp(a, b, t0), end = Lerp(a, b, t1);
        int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(end.X - start.X), Math.Abs(end.Y - start.Y))));
        double step = 1.0 / steps;
        for (int i = 0; i <= steps; i++)
        {
            Vertex p = Lerp(start, end, i * step);
            int x = (int)Math.Round(p.X), y = (int)Math.Round(p.Y);
            if (x >= 0 && x < _width && y >= 0 && y < _height) Pixel(x, y, p.Depth + .03, owner, color);
        }
    }

    private static bool Clip(double p, double q, ref double min, ref double max)
    {
        if (Math.Abs(p) < 1e-12) return q >= 0;
        double t = q / p;
        if (p < 0) min = Math.Max(min, t); else max = Math.Min(max, t);
        return min <= max;
    }

    private static Vertex Lerp(Vertex a, Vertex b, double t) => new(a.X + (b.X - a.X) * t,
        a.Y + (b.Y - a.Y) * t, a.Depth + (b.Depth - a.Depth) * t);

    private void DrawMarker(SceneObject item, int owner)
    {
        double threshold = _moving && item.Type != SceneObjectType.Kii ? MotionMarkerSize / _scaleX : 5;
        if (Math.Max(item.Geometry.Size.Length, item.Geometry.Size.Width) * _projection.Scale >= threshold) return;
        var polygon = item.Geometry.Footprint;
        if (!_centers.TryGetValue(polygon, out var center)) _centers[polygon] = center = polygon.GetCenterPoint();
        Vertex p = Project(center, item.Geometry.BaseElevation + item.Geometry.Height);
        int cx = (int)p.X, cy = (int)p.Y;
        if (cx < 0 || cy < 0 || cx >= _width || cy >= _height) return;
        int centerIndex = cy * _width + cx;
        if (_owners[centerIndex] != owner && _depth[centerIndex] > p.Depth + .04) return;
        double radius = (_objectCount >= LargeSceneCount && item.Type != SceneObjectType.Kii ? 1 : 2.5) * Math.Min(_scaleX, _scaleY);
        if (_moving) radius = Math.Max(.75, radius);
        int color = Pack(item.Type == SceneObjectType.Kii ? _kiiColor : _obstacleColor, 1.08);
        for (int y = Math.Max(0, (int)(p.Y - radius)); y <= Math.Min(_height - 1, (int)Math.Ceiling(p.Y + radius)); y++)
        for (int x = Math.Max(0, (int)(p.X - radius)); x <= Math.Min(_width - 1, (int)Math.Ceiling(p.X + radius)); x++)
            if ((x + .5 - p.X) * (x + .5 - p.X) + (y + .5 - p.Y) * (y + .5 - p.Y) <= radius * radius)
                Pixel(x, y, p.Depth, owner, color);
    }

    private void Pixel(int x, int y, double depth, int owner, int color)
    {
        int index = y * _width + x;
        if (depth < _depth[index]) return;
        _depth[index] = (float)depth; _owners[index] = owner; _pixels[index] = color;
    }

    /// <summary>Записывает ближайший видимый пиксель слоя с учётом глубины непрозрачных объектов.</summary>
    private void SurfacePixel(SurfaceLayer layer, int x, int y, double depth, double light, double rim)
    {
        int index = y * _width + x;
        if (layer.BackDepth.Length != 0 && depth < layer.BackDepth[index])
            layer.BackDepth[index] = (float)depth;
        if (depth < _depth[index] || depth < layer.Depth[index]) return;
        layer.Depth[index] = (float)depth;
        light = Math.Clamp(light, 0, 1);
        rim = Math.Clamp(rim, 0, 1);
        // light и rim уже зажаты в [0, 1], поэтому пакуем premultiplied ARGB напрямую без Color.FromArgb и Math.Clamp.
        uint a, r, g, b;
        if (layer.IsShadow)
        {
            a = (uint)(155 + 43 * rim * rim);
            r = (uint)(126 + 111 * light) * a / 255;
            g = (uint)(57 + 101 * light) * a / 255;
            b = (uint)(32 + 49 * light) * a / 255;
        }
        else
        {
            a = (uint)(61 + 52 * rim * rim);
            r = (uint)(19 + 104 * light) * a / 255;
            g = (uint)(104 + 107 * light) * a / 255;
            b = (uint)(129 + 99 * light) * a / 255;
        }
        layer.Colors[index] = unchecked((int)((a << 24) | (r << 16) | (g << 8) | b));
    }

    private static int Blend(int background, int foreground)
    {
        uint front = unchecked((uint)foreground), back = unchecked((uint)background);
        uint remaining = 255 - (front >> 24);
        uint a = (front >> 24) + (back >> 24) * remaining / 255;
        uint r = ((front >> 16) & 255) + ((back >> 16) & 255) * remaining / 255;
        uint g = ((front >> 8) & 255) + ((back >> 8) & 255) * remaining / 255;
        uint b = (front & 255) + (back & 255) * remaining / 255;
        return unchecked((int)(a << 24 | r << 16 | g << 8 | b));
    }

    private static int Pack(Color color, double shade)
    {
        int r = (int)Math.Clamp(Math.Round(color.R * shade), 0, 255) * color.A / 255;
        int g = (int)Math.Clamp(Math.Round(color.G * shade), 0, 255) * color.A / 255;
        int b = (int)Math.Clamp(Math.Round(color.B * shade), 0, 255) * color.A / 255;
        return unchecked((int)((uint)color.A << 24 | (uint)r << 16 | (uint)g << 8 | (uint)b));
    }

    private static int Lighten(int pixel)
    {
        uint p = unchecked((uint)pixel); uint a = p >> 24;
        uint r = (uint)(((p >> 16) & 255) * .8 + a * .2);
        uint g = (uint)(((p >> 8) & 255) * .8 + a * .2);
        uint b = (uint)((p & 255) * .8 + a * .2);
        return unchecked((int)(a << 24 | r << 16 | g << 8 | b));
    }

    public void Dispose()
    {
        _fullImage?.Dispose(); _fullImage = null;
        _motionImage?.Dispose(); _motionImage = null;
        _surfaceVertices = [];
        _scene = null;
        _centers.Clear();
        _simpleRoofs.Clear();
        _pixels = []; _displayPixels = []; _depth = []; _owners = [];
        _surface = null; _shadowSurface = null;
        _blindZones = null; _sliceElevation = null;
        _coverageLayer.Release(); _shadowLayer.Release();
    }

    private sealed class SurfaceLayer(bool isShadow)
    {
        public bool IsShadow { get; } = isShadow;
        public int[] Colors { get; private set; } = [];
        public float[] Depth { get; private set; } = [];
        public float[] BackDepth { get; private set; } = [];

        public void Reset(int length, bool trackBack)
        {
            if (Colors.Length < length)
            {
                Colors = new int[length];
                Depth = new float[length];
            }
            else Array.Clear(Colors, 0, length);
            Array.Fill(Depth, float.NegativeInfinity, 0, length);
            if (trackBack)
            {
                if (BackDepth.Length < length) BackDepth = new float[length];
                Array.Fill(BackDepth, float.PositiveInfinity, 0, length);
            }
            else BackDepth = [];
        }

        public void Release()
        {
            Colors = [];
            Depth = [];
            BackDepth = [];
        }
    }

    private readonly record struct Vertex(double X, double Y, double Depth, double Light = 0, double Rim = 0);
}

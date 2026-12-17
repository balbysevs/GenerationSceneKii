using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SceneGenerator.Core.Geometry;

namespace SceneGenerator.Desktop.Controls.Rendering;

/// <summary>Контуры хранятся в метрах. Для большой карты кэшируем только последний видимый кадр без выделения.</summary>
internal sealed class FootprintLayer : IDisposable
{
    private readonly Dictionary<Polygon2D, StreamGeometry> _paths = [];
    private RenderTargetBitmap? _bitmap;
    private (Size Size, Matrix Transform, int Count, double Dpi) _key;
    private bool _dirty = true;

    public void Invalidate() => _dirty = true;

    public void Dispose()
    {
        _bitmap?.Dispose();
        _bitmap = null;
        _paths.Clear();
        Invalidate();
    }

    public void Draw(DrawingContext context, Size size, Matrix transform, int count, double density,
        Action<DrawingContext> drawBuildings)
    {
        if (count < 500)
        {
            using (context.PushTransform(transform)) drawBuildings(context);
            return;
        }

        // Не создаём изображение размером со весь город при увеличении.
        double dpi = Math.Min(density, Math.Min(2048 / size.Width, 1536 / size.Height));
        var key = (size, transform, count, dpi);
        if (_bitmap is null || _dirty || _key != key)
        {
            var pixels = new PixelSize((int)Math.Ceiling(size.Width * dpi), (int)Math.Ceiling(size.Height * dpi));
            if (_bitmap is null || _bitmap.PixelSize != pixels || _key.Dpi != dpi)
            {
                _bitmap?.Dispose();
                _bitmap = new RenderTargetBitmap(pixels, new Vector(96, 96));
            }
            // Координаты буфера — физические пиксели. Учитываем масштаб экрана ровно
            // один раз, включая округление размера до целого пикселя по каждой оси.
            var toPixels = Matrix.CreateScale(pixels.Width / size.Width, pixels.Height / size.Height);
            using (var buffer = _bitmap.CreateDrawingContext(true))
            using (buffer.PushTransform(transform * toPixels)) drawBuildings(buffer);
            _key = key;
            _dirty = false;
        }
        context.DrawImage(_bitmap, new Rect(_bitmap.Size), new Rect(size));
    }

    public void DrawPolygon(DrawingContext context, Polygon2D polygon, IBrush fill, Pen? outline, double scale,
        bool exact = false)
    {
        double width = polygon.MaxX - polygon.MinX, height = polygon.MaxY - polygon.MinY;
        if (!exact && Math.Max(width, height) * scale < 3)
        {
            // На общем плане сохраняем хотя бы один пиксель. Выбор всегда проверяет исходный контур.
            double w = Math.Max(width, 1 / scale), h = Math.Max(height, 1 / scale);
            context.DrawRectangle(fill, null, new Rect((polygon.MinX + polygon.MaxX - w) / 2,
                (polygon.MinY + polygon.MaxY - h) / 2, w, h));
            return;
        }
        if (!_paths.TryGetValue(polygon, out var path))
        {
            path = new StreamGeometry();
            using var stream = path.Open();
            stream.SetFillRule(FillRule.EvenOdd);
            Ring(polygon.Outer);
            foreach (var hole in polygon.Holes) Ring(hole);
            _paths.Add(polygon, path);

            void Ring(IReadOnlyList<Point2D> ring)
            {
                stream.BeginFigure(new Point(ring[0].X, ring[0].Y), true);
                for (int i = 1; i < ring.Count; i++) stream.LineTo(new Point(ring[i].X, ring[i].Y));
                stream.EndFigure(true);
            }
        }
        context.DrawGeometry(fill, outline, path);
    }
}

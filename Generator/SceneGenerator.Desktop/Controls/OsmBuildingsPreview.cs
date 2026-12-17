using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using SceneGenerator.Core.Geometry;
using SceneGenerator.Desktop.ViewModels;
using SceneGenerator.Desktop.Controls.Rendering;

namespace SceneGenerator.Desktop.Controls;

public sealed class OsmBuildingsPreview : Control
{
    public static readonly StyledProperty<IReadOnlyList<OsmBuildingItemViewModel>?> BuildingsProperty =
        AvaloniaProperty.Register<OsmBuildingsPreview, IReadOnlyList<OsmBuildingItemViewModel>?>(nameof(Buildings));
    public static readonly StyledProperty<OsmBuildingItemViewModel?> SelectedBuildingProperty =
        AvaloniaProperty.Register<OsmBuildingsPreview, OsmBuildingItemViewModel?>(nameof(SelectedBuilding));
    public static readonly StyledProperty<double> AreaLengthProperty = AvaloniaProperty.Register<OsmBuildingsPreview, double>(nameof(AreaLength), 1000);
    public static readonly StyledProperty<double> AreaWidthProperty = AvaloniaProperty.Register<OsmBuildingsPreview, double>(nameof(AreaWidth), 1000);
    public static readonly StyledProperty<IBrush> AccentBrushProperty = AvaloniaProperty.Register<OsmBuildingsPreview, IBrush>(nameof(AccentBrush), Brushes.DodgerBlue);
    public static readonly StyledProperty<IBrush> GridBrushProperty = AvaloniaProperty.Register<OsmBuildingsPreview, IBrush>(nameof(GridBrush), Brushes.Gray);
    public static readonly StyledProperty<IBrush> TextBrushProperty = AvaloniaProperty.Register<OsmBuildingsPreview, IBrush>(nameof(TextBrush), Brushes.Gray);
    public IReadOnlyList<OsmBuildingItemViewModel>? Buildings { get => GetValue(BuildingsProperty); set => SetValue(BuildingsProperty, value); }
    public OsmBuildingItemViewModel? SelectedBuilding { get => GetValue(SelectedBuildingProperty); set => SetValue(SelectedBuildingProperty, value); }
    public double AreaLength { get => GetValue(AreaLengthProperty); set => SetValue(AreaLengthProperty, value); }
    public double AreaWidth { get => GetValue(AreaWidthProperty); set => SetValue(AreaWidthProperty, value); }
    public IBrush AccentBrush { get => GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }
    public IBrush GridBrush { get => GetValue(GridBrushProperty); set => SetValue(GridBrushProperty, value); }
    public IBrush TextBrush { get => GetValue(TextBrushProperty); set => SetValue(TextBrushProperty, value); }

    static OsmBuildingsPreview() => AffectsRender<OsmBuildingsPreview>(BuildingsProperty, SelectedBuildingProperty,
        AreaLengthProperty, AreaWidthProperty, AccentBrushProperty, GridBrushProperty, TextBrushProperty);

    private FootprintGrid _index = new();
    private readonly FootprintLayer _layer = new();

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _layer.Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AccentBrushProperty || change.Property == TextBrushProperty) _layer.Invalidate();
        if (change.Property == BuildingsProperty)
        {
            _layer.Dispose();
            _index = new FootprintGrid();
            FitScene();
            if (change.OldValue is IReadOnlyList<OsmBuildingItemViewModel> oldItems)
                foreach (var item in oldItems) item.PropertyChanged -= ItemChanged;
            if (change.NewValue is IReadOnlyList<OsmBuildingItemViewModel> newItems)
                foreach (var item in newItems)
                {
                    _index.Add(item.Building.Footprint);
                    item.PropertyChanged += ItemChanged;
                }
        }
    }

    private void ItemChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        _layer.Invalidate();
        InvalidateVisual();
    }

    public static readonly DirectProperty<OsmBuildingsPreview, string> ZoomTextProperty =
        AvaloniaProperty.RegisterDirect<OsmBuildingsPreview, string>(nameof(ZoomText), view => view.ZoomText);
    private string _zoomText = "100%";
    public string ZoomText => _zoomText;
    private double _zoom = 1;
    private Point _center = new(.5, .5);
    private IPointer? _pointer;
    private Point _press, _last;
    private bool _dragged;
    public event Action<OsmBuildingItemViewModel?>? BuildingPicked;
    public event Action<Point2D?>? CursorMoved;

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        CursorMoved?.Invoke(null);
    }

    private Rect Frame => new(Bounds.Size);
    private double BaseScale => Math.Max(0, Math.Min((Bounds.Width - 24) / AreaLength, (Bounds.Height - 24) / AreaWidth));

    // Храним центр в долях участка, чтобы изменение размера окна сохраняло положение карты.
    private (Rect Plot, double Scale) Layout()
    {
        double scale = BaseScale * _zoom;
        double w = AreaLength * scale, h = AreaWidth * scale;
        return (new Rect(Frame.Center.X - _center.X * w, Frame.Center.Y - _center.Y * h, w, h), scale);
    }

    private void SetView(double zoom, Point center)
    {
        _zoom = Math.Clamp(zoom, 1, 512);
        _center = _zoom == 1 ? new(.5, .5) : new(Math.Clamp(center.X, 0, 1), Math.Clamp(center.Y, 0, 1));
        SetAndRaise(ZoomTextProperty, ref _zoomText, $"{_zoom * 100:0}%");
        InvalidateVisual();
    }

    public void FitScene() => SetView(1, new(.5, .5));
    public void ZoomIn() => ZoomAt(Frame.Center, 1.5);
    public void ZoomOut() => ZoomAt(Frame.Center, 1 / 1.5);

    public void FocusSelected()
    {
        if (SelectedBuilding?.Building.Footprint is not { } polygon || BaseScale <= 0) return;
        double scale = .6 * Math.Min(Bounds.Width / (polygon.MaxX - polygon.MinX),
            Bounds.Height / (polygon.MaxY - polygon.MinY));
        SetView(scale / BaseScale, new((polygon.MinX + polygon.MaxX) / (2 * AreaLength),
            1 - (polygon.MinY + polygon.MaxY) / (2 * AreaWidth)));
    }

    private void ZoomAt(Point anchor, double factor)
    {
        var (plot, scale) = Layout();
        if (scale <= 0) return;
        double zoom = Math.Clamp(_zoom * factor, 1, 512);
        Vector shift = (anchor - Frame.Center) * (1 - _zoom / zoom);
        SetView(zoom, _center + new Vector(shift.X / plot.Width, shift.Y / plot.Height));
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var (plot, scale) = Layout();
        if (scale <= 0) return;
        using var clip = context.PushClip(Frame);
        context.DrawRectangle(Brushes.Transparent, null, Frame);
        var gridPen = new Pen(GridBrush, .5);
        for (int i = 0; i <= 10; i++)
        {
            double x = plot.X + plot.Width * i / 10, y = plot.Y + plot.Height * i / 10;
            context.DrawLine(gridPen, new Point(x, plot.Top), new Point(x, plot.Bottom));
            context.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
        }
        if (Buildings is not { Count: > 0 } items) return;
        var transform = new Matrix(scale, 0, 0, -scale, plot.Left, plot.Bottom);
        _layer.Draw(context, Bounds.Size, transform, items.Count, TopLevel.GetTopLevel(this)?.RenderScaling ?? 1, drawing =>
        {
            var normal = new Pen(TextBrush, .6 / scale);
            foreach (int i in _index.Query((-plot.Left - 2) / scale, (plot.Bottom - Frame.Height - 2) / scale,
                         (Frame.Width - plot.Left + 2) / scale, (plot.Bottom + 2) / scale))
            {
                var item = items[i];
                _layer.DrawPolygon(drawing, item.Building.Footprint, Fill(item), normal, scale, item.IsKii);
            }
        });
        if (SelectedBuilding is { } current)
        {
            using var selected = context.PushTransform(transform);
            _layer.DrawPolygon(context, current.Building.Footprint, Fill(current), new Pen(AccentBrush, 2.5 / scale), scale, true);
        }
        SceneView.DrawScale(context, Frame, scale, Brushes.White, Brushes.Black);
    }

    private IBrush Fill(OsmBuildingItemViewModel item) =>
        !item.Included ? Brushes.DimGray : item.IsKii ? AccentBrush : item.IsEstimated ? Brushes.DarkGoldenrod : Brushes.SlateGray;

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (Buildings is not { Count: > 0 } || e.Delta.Y == 0) return;
        ZoomAt(e.GetPosition(this), Math.Pow(1.25, Math.Clamp(e.Delta.Y, -4, 4)));
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_pointer is not null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _press = _last = e.GetPosition(this);
        _pointer = e.Pointer;
        _dragged = false;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point position = e.GetPosition(this);
        if (e.Pointer != _pointer)
        {
            var (area, ratio) = Layout();
            CursorMoved?.Invoke(Buildings is {Count: > 0} && ratio > 0 && area.Contains(position)
                ? new Point2D((position.X - area.X) / ratio, (area.Bottom - position.Y) / ratio) : null);
            return;
        }
        if (!_dragged && ((Vector)(position - _press)).Length < 4) return;
        _dragged = true;
        var (plot, scale) = Layout();
        if (scale <= 0) return;
        var delta = position - _last;
        _last = position;
        SetView(_zoom, _center - new Vector(delta.X / plot.Width, delta.Y / plot.Height));
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _pointer = null;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer != _pointer || e.InitialPressMouseButton != MouseButton.Left) return;
        _pointer = null;
        e.Pointer.Capture(null);
        e.Handled = true;
        var (plot, scale) = Layout();
        var position = e.GetPosition(this);
        if (_dragged || scale <= 0 || ((Vector)(position - _press)).Length >= 4) return;
        var point = new Point2D((position.X - plot.X) / scale, (plot.Bottom - position.Y) / scale);
        var hit = _index.Query(point.X, point.Y, point.X, point.Y)
            .Select(i => Buildings![i]).LastOrDefault(b => b.Building.Footprint.Contains(point));
        BuildingPicked?.Invoke(hit);
    }
}

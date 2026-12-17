using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using RadarPlacement.Core.Results;
using SceneGenerator.Core.Geometry;
using SceneGenerator.Core.Models;
using SceneGenerator.Desktop.Controls.Rendering;
using SceneGenerator.Desktop.Services;

namespace SceneGenerator.Desktop.Controls;

public class SceneView : Control
{
    public static readonly StyledProperty<bool> OnlyKiiProperty =
        AvaloniaProperty.Register<SceneView, bool>(nameof(OnlyKii));
    public bool OnlyKii { get => GetValue(OnlyKiiProperty); set => SetValue(OnlyKiiProperty, value); }
    public static readonly StyledProperty<SceneGenerator.OpenStreetMap.LocalCoordinateProjector?> ProjectorProperty =
        AvaloniaProperty.Register<SceneView, SceneGenerator.OpenStreetMap.LocalCoordinateProjector?>(nameof(Projector));
    public SceneGenerator.OpenStreetMap.LocalCoordinateProjector? Projector
    {
        get => GetValue(ProjectorProperty);
        set => SetValue(ProjectorProperty, value);
    }
    public static readonly DirectProperty<SceneView, string> CoordinatesProperty =
        AvaloniaProperty.RegisterDirect<SceneView, string>(nameof(Coordinates), v => v.Coordinates);
    private string _coordinates = "";
    public string Coordinates => _coordinates;

    public static readonly StyledProperty<Scene?> SceneProperty =
        AvaloniaProperty.Register<SceneView, Scene?>(nameof(Scene));
    public static readonly StyledProperty<ScenePlacement2D?> PlacementProperty =
        AvaloniaProperty.Register<SceneView, ScenePlacement2D?>(nameof(Placement));
    public static readonly StyledProperty<ScenePlacement3D?> SpatialPlacementProperty =
        AvaloniaProperty.Register<SceneView, ScenePlacement3D?>(nameof(SpatialPlacement));
    public static readonly StyledProperty<IBrush> KiiBrushProperty =
        AvaloniaProperty.Register<SceneView, IBrush>(nameof(KiiBrush), Brushes.DodgerBlue);
    public static readonly StyledProperty<IBrush> ObstacleBrushProperty =
        AvaloniaProperty.Register<SceneView, IBrush>(nameof(ObstacleBrush), Brushes.Gray);
    public static readonly StyledProperty<IBrush> GridBrushProperty =
        AvaloniaProperty.Register<SceneView, IBrush>(nameof(GridBrush), Brushes.LightGray);
    public static readonly StyledProperty<IBrush> TextBrushProperty =
        AvaloniaProperty.Register<SceneView, IBrush>(nameof(TextBrush), Brushes.Gray);
    public static readonly StyledProperty<IBrush> InfoBackgroundProperty =
        AvaloniaProperty.Register<SceneView, IBrush>(nameof(InfoBackground), Brushes.White);
    public static readonly DirectProperty<SceneView, string> ZoomTextProperty =
        AvaloniaProperty.RegisterDirect<SceneView, string>(nameof(ZoomText), view => view.ZoomText);

    public static readonly StyledProperty<bool> Show3DProperty =
        AvaloniaProperty.Register<SceneView, bool>(nameof(Show3D), true);
    public static readonly StyledProperty<int> SelectedRadarIndexProperty =
        AvaloniaProperty.Register<SceneView, int>(nameof(SelectedRadarIndex));
    public static readonly StyledProperty<bool> ShowCoverageVolumeProperty =
        AvaloniaProperty.Register<SceneView, bool>(nameof(ShowCoverageVolume), true);
    public static readonly StyledProperty<bool> ShowShadowSliceProperty =
        AvaloniaProperty.Register<SceneView, bool>(nameof(ShowShadowSlice));
    public static readonly StyledProperty<bool> ShowRadioShadowsProperty =
        AvaloniaProperty.Register<SceneView, bool>(nameof(ShowRadioShadows), true);
    public static readonly StyledProperty<int> RadioShadowSourceCountProperty =
        AvaloniaProperty.Register<SceneView, int>(nameof(RadioShadowSourceCount));
    public static readonly DirectProperty<SceneView, string> RadioShadowLabelProperty =
        AvaloniaProperty.RegisterDirect<SceneView, string>(nameof(RadioShadowLabel), view => view.RadioShadowLabel);
    public static readonly StyledProperty<double> ShadowHeightProperty =
        AvaloniaProperty.Register<SceneView, double>(nameof(ShadowHeight), 0,
            validate: height => double.IsFinite(height) && height >= 0);
    public static readonly DirectProperty<SceneView, bool> HasShadowSliceProperty =
        AvaloniaProperty.RegisterDirect<SceneView, bool>(nameof(HasShadowSlice), view => view.HasShadowSlice);
    public static readonly DirectProperty<SceneView, string> CoverageLabelProperty =
        AvaloniaProperty.RegisterDirect<SceneView, string>(nameof(CoverageLabel), view => view.CoverageLabel);
    public static readonly DirectProperty<SceneView, double> ShadowHeightLimitProperty =
        AvaloniaProperty.RegisterDirect<SceneView, double>(nameof(ShadowHeightLimit), view => view.ShadowHeightLimit);
    public static readonly StyledProperty<int> HeightScaleIndexProperty =
        AvaloniaProperty.Register<SceneView, int>(nameof(HeightScaleIndex), 0, validate: value => value >= 0 && value <= 2);
    public static readonly DirectProperty<SceneView, bool> Has3DSceneProperty =
        AvaloniaProperty.RegisterDirect<SceneView, bool>(nameof(Has3DScene), view => view.Has3DScene);
    public static readonly DirectProperty<SceneView, bool> Is3DActiveProperty =
        AvaloniaProperty.RegisterDirect<SceneView, bool>(nameof(Is3DActive), view => view.Is3DActive);
    public static readonly DirectProperty<SceneView, string> ViewTitleProperty =
        AvaloniaProperty.RegisterDirect<SceneView, string>(nameof(ViewTitle), view => view.ViewTitle);
    public static readonly DirectProperty<SceneView, string> NavigationHintProperty =
        AvaloniaProperty.RegisterDirect<SceneView, string>(nameof(NavigationHint), view => view.NavigationHint);

    public bool Show3D { get => GetValue(Show3DProperty); set => SetValue(Show3DProperty, value); }
    /// <summary>Индекс в списке интерфейса. Ноль означает все радары, первый радар имеет индекс 1.</summary>
    public int SelectedRadarIndex { get => GetValue(SelectedRadarIndexProperty); set => SetValue(SelectedRadarIndexProperty, value); }
    private int RadarIndex => SelectedRadarIndex > 0 ? SelectedRadarIndex - 1 : -1;
    public bool ShowCoverageVolume { get => GetValue(ShowCoverageVolumeProperty); set => SetValue(ShowCoverageVolumeProperty, value); }
    public bool ShowShadowSlice { get => GetValue(ShowShadowSliceProperty); set => SetValue(ShowShadowSliceProperty, value); }
    public bool HasVolumetricShadows => _shadowVolume is { Triangles.Length: > 0 };
    public bool ShowRadioShadows { get => GetValue(ShowRadioShadowsProperty); set => SetValue(ShowRadioShadowsProperty, value); }
    public int RadioShadowSourceCount { get => GetValue(RadioShadowSourceCountProperty); set => SetValue(RadioShadowSourceCountProperty, value); }
    public string RadioShadowLabel => _radioShadowLabel;
    public double ShadowHeight { get => GetValue(ShadowHeightProperty); set => SetValue(ShadowHeightProperty, value); }
    public bool HasShadowSlice => _hasShadowSlice;
    public string CoverageLabel => _coverageLabel;
    public double ShadowHeightLimit => _shadowHeightLimit;
    public int HeightScaleIndex { get => GetValue(HeightScaleIndexProperty); set => SetValue(HeightScaleIndexProperty, value); }
    public bool Has3DScene => _has3DScene;
    public bool Is3DActive => _is3DActive;
    public string ViewTitle => _viewTitle;
    public string NavigationHint => _navigationHint;
    public double CameraAzimuth => _azimuth;
    public double CameraElevation => _elevation;
    public double HeightMultiplier => HeightScaleIndex switch { 0 => 1, 1 => 10, _ => 25 };

    public Scene? Scene { get => GetValue(SceneProperty); set => SetValue(SceneProperty, value); }
    public ScenePlacement2D? Placement { get => GetValue(PlacementProperty); set => SetValue(PlacementProperty, value); }
    public ScenePlacement3D? SpatialPlacement { get => GetValue(SpatialPlacementProperty); set => SetValue(SpatialPlacementProperty, value); }
    public IBrush KiiBrush { get => GetValue(KiiBrushProperty); set => SetValue(KiiBrushProperty, value); }
    public IBrush ObstacleBrush { get => GetValue(ObstacleBrushProperty); set => SetValue(ObstacleBrushProperty, value); }
    public IBrush GridBrush { get => GetValue(GridBrushProperty); set => SetValue(GridBrushProperty, value); }
    public IBrush TextBrush { get => GetValue(TextBrushProperty); set => SetValue(TextBrushProperty, value); }
    public IBrush InfoBackground { get => GetValue(InfoBackgroundProperty); set => SetValue(InfoBackgroundProperty, value); }
    public string ZoomText => _zoomText;

    private readonly FootprintLayer _mapLayer = new();
    private readonly Scene3DRenderer _renderer3D = new();
    private static readonly IBrush CoverageBrush = new SolidColorBrush(Color.Parse("#5031B783"));
    private static readonly IBrush CoverageOutline = new SolidColorBrush(Color.Parse("#6631876E"));
    private static readonly IBrush ShadowBrush = new SolidColorBrush(Color.Parse("#BFCE7947"));
    private static readonly IBrush ShadowOutline = new SolidColorBrush(Color.Parse("#AE884331"));
    private static readonly IBrush RadarBrush = new SolidColorBrush(Color.Parse("#9C5316"));
    private static readonly Pen RadarOutline = new(Brushes.White, 1.5);
    private static readonly Pen TowerPen = new(RadarBrush, 1.7);
    private Geometry? _coverageOverlay;
    private bool _coverageOverlayReady;
    private SpatialCoverageSurface? _coverageSurface;
    private string _radioShadowLabel = "Радиотени 3D";
    private SpatialBlindZones? _blindZones;
    private SpatialCoverageSurface? _shadowVolume;
    private bool _shadowVolumeReady;
    private Geometry? _radioShadows;
    private bool _shadowsDirty = true;
    private bool _hasShadowSlice;
    private string _coverageLabel = "Покрытие";
    private double _shadowHeightLimit;
    private bool _has3DScene, _is3DActive;
    private string _viewTitle = "Вид сверху";
    private string _navigationHint = "Колесо — масштаб · Перетаскивание — перемещение";
    private double _azimuth = -55, _elevation = 35;
    private bool _isRotating;
    private Point3D? _rotationAnchor;
    private IPointer? _dragPointer;
    private MouseButton _dragButton;
    private double _zoom = 1;
    private Vector _pan;
    private string _zoomText = "100%";
    private bool _isPanning;
    private Point _dragPosition;
    private Point? _hoverPosition;
    private SceneObject? _hoveredObject;

    static SceneView()
    {
        AffectsRender<SceneView>(SceneProperty, PlacementProperty, SpatialPlacementProperty, KiiBrushProperty, ObstacleBrushProperty,
            GridBrushProperty, TextBrushProperty, InfoBackgroundProperty, BoundsProperty, Show3DProperty, HeightScaleIndexProperty,
            ShowRadioShadowsProperty, ShowCoverageVolumeProperty, ShowShadowSliceProperty, ShadowHeightProperty,
            SelectedRadarIndexProperty, RadioShadowSourceCountProperty);
    }

    public void ZoomIn() => ZoomAt(PlotCenter(), 1.4);
    public void ZoomOut() => ZoomAt(PlotCenter(), 1 / 1.4);

    public void FitScene()
    {
        _zoom = 1;
        _pan = default;
        _azimuth = -55;
        _elevation = 35;
        _isPanning = _isRotating = false;
        _rotationAnchor = null;
        _dragPointer?.Capture(null);
        _dragPointer = null;
        Cursor = null;
        SetAndRaise(ZoomTextProperty, ref _zoomText, "100%");
        ClearHover();
        InvalidateVisual();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == RadioShadowSourceCountProperty)
            SetAndRaise(RadioShadowLabelProperty, ref _radioShadowLabel,
                RadioShadowSourceCount > 1 ? "Общие слепые зоны 3D" : "Радиотени 3D");
        if (change.Property == OnlyKiiProperty)
        {
            _mapLayer.Invalidate();
            ClearHover();
        }
        if (change.Property == KiiBrushProperty || change.Property == ObstacleBrushProperty) _mapLayer.Invalidate();
        if (change.Property == SceneProperty || change.Property == Show3DProperty)
        {
            SetAndRaise(CoordinatesProperty, ref _coordinates, "");
            if (change.Property == SceneProperty) ResetPlacementRendering();
            _mapLayer.Dispose();
            RefreshViewInfo();
            RefreshShadowControls();
            if (change.Property == SceneProperty || !Is3DActive) _renderer3D.Dispose();
            FitScene();
        }
        else if (change.Property == PlacementProperty)
        {
            _coverageOverlay = null;
            _coverageOverlayReady = false;
        }
        else if (change.Property == SpatialPlacementProperty || change.Property == SelectedRadarIndexProperty)
        {
            ResetPlacementRendering(keepBlindZones: change.Property == SelectedRadarIndexProperty);
            RefreshShadowControls();
        }
        else if (change.Property == ShadowHeightProperty)
        {
            _shadowsDirty = true;
        }
        else if (change.Property == HeightScaleIndexProperty)
        {
            ClampPan();
            ClearHover();
        }
        else if (change.Property == BoundsProperty)
        {
            ClampPan();
            ClearHover();
        }
    }

    private void RefreshViewInfo()
    {
        SetAndRaise(Has3DSceneProperty, ref _has3DScene, Scene?.Mode == SceneMode.ThreeD);
        SetAndRaise(Is3DActiveProperty, ref _is3DActive, _has3DScene && Show3D);
        SetAndRaise(ViewTitleProperty, ref _viewTitle, Is3DActive ? "Объёмный вид" : "Вид сверху");
        SetAndRaise(NavigationHintProperty, ref _navigationHint, Is3DActive
            ? "ЛКМ — вращение · ПКМ — перемещение · Колесо — масштаб"
            : "Колесо — масштаб · Перетаскивание — перемещение");
    }

    private void RefreshShadowControls()
    {
        var result = GetSpatialResult();
        double limit = 0;
        if (result?.Radars.Count > 1)
            limit = result.Coverage.SampledUpperElevation - result.Scene.GroundElevation;
        else if (result is not null)
        {
            double ground = result.Scene.GroundElevation;
            foreach (var obstacle in result.Scene.Obstacles)
                limit = Math.Max(limit, obstacle.RoofElevation - ground);
            limit = Math.Min(limit, result.Coverage.SampledUpperElevation - ground);
        }
        SetAndRaise(ShadowHeightLimitProperty, ref _shadowHeightLimit, limit);
        SetAndRaise(HasShadowSliceProperty, ref _hasShadowSlice, result is not null && Is3DActive);
        SetAndRaise(CoverageLabelProperty, ref _coverageLabel, Is3DActive && result?.Coverage.IsUnbounded == true
            ? "Купол дальности" : "Покрытие");
        if (result is not null && ShadowHeight > limit) SetCurrentValue(ShadowHeightProperty, limit);
    }

    private void ResetPlacementRendering(bool keepBlindZones = false)
    {
        _coverageOverlay = null;
        _coverageOverlayReady = false;
        _coverageSurface = null;
        _shadowVolume = null;
        _shadowVolumeReady = false;
        if (!keepBlindZones) _blindZones = null;
        _radioShadows = null;
        _shadowsDirty = true;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _renderer3D.Dispose();
        ResetPlacementRendering();
        _mapLayer.Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    public void RotateView(double azimuthDelta, double elevationDelta)
    {
        if (!Is3DActive || !double.IsFinite(azimuthDelta) || !double.IsFinite(elevationDelta) ||
            !TryGetProjection3D(out SceneProjection3D before)) return;

        Point3D anchor = _isRotating && _rotationAnchor is { } dragAnchor
            ? dragAnchor : Anchor3D(before, before.Plot.Center);
        _azimuth = ((_azimuth + azimuthDelta) % 360 + 540) % 360 - 180;
        _elevation = Math.Clamp(_elevation + elevationDelta, 10, 80);
        if (TryGetProjection3D(out SceneProjection3D after)) _pan += before.Plot.Center - after.ToScreen(anchor);
        ClampPan();
        ClearHover();
    }

    public void FocusKii()
    {
        if (Scene is not { } scene) return;
        var kii = scene.KiiObjects.Select(o => o.Geometry).ToArray();
        _zoom = 1;
        _pan = default;
        Rect plot;
        if (Is3DActive && TryGetProjection3D(out SceneProjection3D projection)) plot = projection.Plot;
        else if (TryGetViewport(out Viewport view)) plot = view.Plot;
        else return;

        Rect initial = ProjectedKiiBounds(kii);
        double preferred = Math.Min(scene.Bounds.Size.Length, scene.Bounds.Size.Width) /
            Math.Max(800, Math.Max(kii.Max(g => g.Footprint.MaxX) - kii.Min(g => g.Footprint.MinX), kii.Max(g => g.Footprint.MaxY) - kii.Min(g => g.Footprint.MinY)) * 3);
        double fit = .7 * Math.Min(plot.Width / Math.Max(1, initial.Width), plot.Height / Math.Max(1, initial.Height));
        _zoom = Math.Clamp(Math.Min(preferred, fit), 1, 64);
        _pan = plot.Center - ProjectedKiiBounds(kii).Center;
        ClampPan();
        SetAndRaise(ZoomTextProperty, ref _zoomText, $"{_zoom * 100:0}%");
        ClearHover();
    }

    private Rect ProjectedKiiBounds(PolygonPrism3D[] kii)
    {
        Point[] points = kii.SelectMany(g => g.GetBasePoints().Concat(g.GetRoofPoints())).Select(point =>
        {
            TryProjectPoint(point, out Point screen);
            return screen;
        }).ToArray();
        double minX = points.Min(p => p.X), minY = points.Min(p => p.Y);
        return new Rect(minX, minY, points.Max(p => p.X) - minX, points.Max(p => p.Y) - minY);
    }

    public bool TryProjectPoint(Point3D point, out Point screen)
    {
        ArgumentNullException.ThrowIfNull(point);
        screen = default;
        if (Is3DActive && TryGetProjection3D(out SceneProjection3D projection))
        {
            screen = projection.ToScreen(point);
            return true;
        }
        if (!TryGetViewport(out Viewport view)) return false;
        screen = view.ToScreen(new Point2D(point.X, point.Y));
        return true;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        context.DrawRectangle(InfoBackground, null, new Rect(Bounds.Size));
        if (Is3DActive)
        {
            Render3D(context);
            DrawHoverInfo(context);
            return;
        }
        if (Scene is not { } scene || !TryGetViewport(out Viewport view)) return;

        var placement = Placement;
        RadarPlacementResult2D? result = ReferenceEquals(scene, placement?.Scene) ? placement?.Result : null;
        RadarPlacementResult3D? spatial = GetSpatialResult();
        using (context.PushClip(view.Plot))
        {
            if (!OnlyKii && (result is not null || spatial is not null)) DrawCoverage(context, view, result, spatial);
            DrawGrid(context, view, labels: false);
            context.DrawRectangle(null, new Pen(TextBrush, 1), view.Frame);
            _mapLayer.Draw(context, Bounds.Size, view.WorldToScreen, scene.Objects.Count,
                TopLevel.GetTopLevel(this)?.RenderScaling ?? 1, drawing =>
            {
                var min = view.ToWorld(new Point(view.Plot.Left - 4, view.Plot.Bottom + 4));
                var max = view.ToWorld(new Point(view.Plot.Right + 4, view.Plot.Top - 4));
                foreach (int i in scene.QueryObjectIndices(min.X, min.Y, max.X, max.Y))
                    DrawObject(drawing, scene.Objects[i], null);
            });
            if (_hoveredObject is { } hovered)
            {
                using var transform = context.PushTransform(view.WorldToScreen);
                DrawObject(context, hovered, new Pen(KiiBrush, 2 / view.Scale));
            }

            void DrawObject(DrawingContext drawing, SceneObject item, Pen? outline)
            {
                bool kii = item.Type == SceneObjectType.Kii;
                if (OnlyKii && !kii) return;
                IBrush fill = kii ? KiiBrush : ObstacleBrush;
                var polygon = item.Geometry.Footprint;
                _mapLayer.DrawPolygon(drawing, polygon, fill, outline, view.Scale, kii || outline is not null);
                if (IsTiny(item, view) && (kii || outline is not null || scene.Objects.Count < 500))
                {
                    var center = polygon.GetCenterPoint();
                    double radius = 2.5 / view.Scale;
                    drawing.DrawEllipse(fill, outline, new Point(center.X, center.Y), radius, radius);
                }
            }

            if (result is not null)
                DrawRadarMarkers(context, VisibleRadars(result.Radars).Select(radar => view.ToScreen(new Point2D(radar.Position.X, radar.Position.Y))));
            if (spatial is not null)
                DrawRadarMarkers(context, VisibleRadars(spatial.Radars).Select(radar => view.ToScreen(new Point2D(radar.Position.X, radar.Position.Y))));
        }

        DrawGrid(context, view, labels: true);
        DrawScale(context, view.Plot, view.Scale, InfoBackground, TextBrush);
        DrawText(context, "Y, м", new Point(4, 2));
        FormattedText xTitle = Text("X, м");
        context.DrawText(xTitle, new Point(view.Plot.Right - xTitle.Width, Bounds.Height - xTitle.Height - 2));
        DrawHoverInfo(context);
    }

    private void DrawCoverage(DrawingContext context, Viewport view, RadarPlacementResult2D? result, RadarPlacementResult3D? spatial)
    {
        if (!_coverageOverlayReady)
        {
            _coverageOverlay = result is not null
                ? CoverageOverlay.Create(result, RadarIndex)
                : CoverageOverlay.Create(spatial!, RadarIndex);
            _coverageOverlayReady = true;
        }
        if (_coverageOverlay is null) return;

        // Проекция 3D собрана из смежных строк сетки. Обводка выделяла бы каждую строку.
        Pen? outline = result is null ? null : new Pen(CoverageOutline, 0.9 / view.Scale);
        using (context.PushClip(view.Frame))
        using (context.PushTransform(view.WorldToScreen))
            context.DrawGeometry(CoverageBrush, outline, _coverageOverlay);
    }

    private static void DrawRadarMarkers(DrawingContext context, IEnumerable<Point> positions)
    {
        const double spacing = 19;
        var markers = new List<(Point Center, int Count)>();
        foreach (Point screen in positions)
        {
            int index = markers.FindIndex(marker => ((Vector)(screen - marker.Center)).Length < spacing);
            if (index < 0)
            {
                markers.Add((screen, 1));
                continue;
            }
            var (center, count) = markers[index];
            markers[index] = (center + (screen - center) / (count + 1), count + 1);
        }

        foreach (var (center, count) in markers)
        {
            double radius = count == 1 ? 5 : 9;
            context.DrawEllipse(RadarBrush, RadarOutline, center, radius, radius);
            if (count == 1) continue;

            var label = new FormattedText(count.ToString(CultureInfo.CurrentCulture), CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, Typeface.Default, 10, Brushes.White);
            context.DrawText(label, center - new Vector(label.Width / 2, label.Height / 2));
        }
    }

    private void Render3D(DrawingContext context)
    {
        if (Scene is not { } scene || !TryGetProjection3D(out SceneProjection3D projection)) return;
        using (context.PushClip(projection.Plot))
        {
            var floor = new StreamGeometry();
            using (StreamGeometryContext drawing = floor.Open())
            {
                IReadOnlyList<Point2D> corners = scene.Bounds.Footprint.Outer;
                drawing.BeginFigure(projection.ToScreen(corners[0].X, corners[0].Y, projection.GroundZ), true);
                foreach (Point2D point in corners.Skip(1)) drawing.LineTo(projection.ToScreen(point.X, point.Y, projection.GroundZ));
                drawing.EndFigure(true);
            }
            using (context.PushOpacity(.12)) context.DrawGeometry(GridBrush, null, floor);
            context.DrawGeometry(null, new Pen(GridBrush, 1.25), floor);
            using (context.PushOpacity(.8)) DrawGroundGrid(context, scene, projection);
            var placement = GetSpatialResult();
            if (!OnlyKii && ShowShadowSlice && placement?.Radars.Count == 1) DrawRadioShadows(context, projection, placement);
            UpdateRenderer3D(projection);
            context.DrawImage(_renderer3D.GetImage(_hoveredObject), projection.Plot);
            if (placement is not null) DrawSpatialPlacement(context, projection, placement);
        }
        DrawAxes3D(context, projection);
        DrawScale(context, projection.Plot, projection.Scale, InfoBackground, TextBrush);
    }

    /// <summary>Возвращает расчёт только для сцены, которая сейчас отображается.</summary>
    private RadarPlacementResult3D? GetSpatialResult() => SpatialPlacement is { } placement && ReferenceEquals(Scene, placement.Scene)
        ? placement.Result : null;

    /// <summary>Перестраивает и рисует горизонтальный срез при изменении высоты, сцены или выбора радара.</summary>
    private void DrawRadioShadows(DrawingContext context, SceneProjection3D projection, RadarPlacementResult3D result)
    {
        double elevation = result.Scene.GroundElevation + Math.Min(ShadowHeight, ShadowHeightLimit);
        if (_shadowsDirty)
        {
            _radioShadows = SpatialRadioShadows.Create(result.Scene, result.Radars, elevation);
            _shadowsDirty = false;
        }
        if (_radioShadows is null) return;

        Point origin = projection.ToScreen(0, 0, elevation);
        double scale = projection.Scale;
        var matrix = new Matrix(projection.RightX * scale, -projection.UpX * scale,
            projection.RightY * scale, -projection.UpY * scale, origin.X, origin.Y);
        using (context.PushTransform(matrix))
            context.DrawGeometry(ShadowBrush, new Pen(ShadowOutline, 1.15 / scale), _radioShadows);
    }

    private SpatialBlindZones GetBlindZones(RadarPlacementResult3D result) => _blindZones ??= new(result);

    private void DrawSpatialPlacement(DrawingContext context, SceneProjection3D projection, RadarPlacementResult3D result)
    {
        var radars = VisibleRadars(result.Radars);
        foreach (var radar in radars)
        {
            var position = radar.Position;
            if (radar.TowerHeight > 0)
                context.DrawLine(TowerPen, projection.ToScreen(position.X, position.Y, position.Z - radar.TowerHeight),
                    projection.ToScreen(position.X, position.Y, position.Z));
        }
        DrawRadarMarkers(context, radars.Select(radar =>
            projection.ToScreen(radar.Position.X, radar.Position.Y, radar.Position.Z)));
    }

    private IReadOnlyList<T> VisibleRadars<T>(IReadOnlyList<T> radars) =>
        RadarIndex >= 0 && RadarIndex < radars.Count ? new[] { radars[RadarIndex] } : radars;

    private void DrawGroundGrid(DrawingContext context, Scene scene, SceneProjection3D projection)
    {
        Point2D[] visible = [projection.ToGround(projection.Plot.TopLeft), projection.ToGround(projection.Plot.TopRight),
            projection.ToGround(projection.Plot.BottomLeft), projection.ToGround(projection.Plot.BottomRight)];
        double minX = Math.Max(scene.Bounds.Footprint.MinX, visible.Min(p => p.X));
        double maxX = Math.Min(scene.Bounds.Footprint.MaxX, visible.Max(p => p.X));
        double minY = Math.Max(scene.Bounds.Footprint.MinY, visible.Min(p => p.Y));
        double maxY = Math.Min(scene.Bounds.Footprint.MaxY, visible.Max(p => p.Y));
        double step = GridStep(75 / projection.Scale);
        var pen = new Pen(GridBrush, 1);
        for (double x = Math.Ceiling(minX / step) * step; x <= maxX; x += step)
            context.DrawLine(pen, projection.ToScreen(x, scene.Bounds.Footprint.MinY, projection.GroundZ),
                projection.ToScreen(x, scene.Bounds.Footprint.MaxY, projection.GroundZ));
        for (double y = Math.Ceiling(minY / step) * step; y <= maxY; y += step)
            context.DrawLine(pen, projection.ToScreen(scene.Bounds.Footprint.MinX, y, projection.GroundZ),
                projection.ToScreen(scene.Bounds.Footprint.MaxX, y, projection.GroundZ));
    }

    private void DrawAxes3D(DrawingContext context, SceneProjection3D projection)
    {
        Point origin = new(52, Bounds.Height - 52);
        using (context.PushOpacity(.94))
            context.DrawRectangle(InfoBackground, null, new Rect(4, Bounds.Height - 108, 106, 104), 6, 6);
        DrawAxis(projection.RightX, -projection.UpX, "X");
        DrawAxis(projection.RightY, -projection.UpY, "Y");
        DrawAxis(0, -projection.UpZ, "Z");
        void DrawAxis(double x, double y, string label)
        {
            Point end = origin + new Vector(x * 32, y * 32);
            context.DrawLine(new Pen(TextBrush, 1.5), origin, end);
            DrawText(context, label, end + new Vector(3, -5));
        }
    }

    /// <summary>Подбирает проекцию с учётом верхней границы видимой геометрии, вышек и слоёв расчёта.</summary>
    private bool TryGetProjection3D(out SceneProjection3D projection)
    {
        projection = default;
        if (Scene is not { } scene || Bounds.Width <= 100 || Bounds.Height <= 90) return false;
        var result = GetSpatialResult();
        double? displayTop = null;
        SpatialCoverageSurface? rangeDomes = null;
        if (result is not null)
        {
            double top = result.Radars.Max(radar => radar.Position.Z);
            if (!OnlyKii && ShowCoverageVolume)
            {
                if (result.Coverage.IsUnbounded)
                    rangeDomes = _coverageSurface ??= SpatialCoverageSurface.Create(result, RadarIndex);
                else top = Math.Max(top, result.Coverage.SampledUpperElevation);
            }
            if (!OnlyKii && ShowRadioShadows && result.Radars.Count > 1)
                top = Math.Max(top, GetBlindZones(result).UpperElevation);
            if (ShowShadowSlice) top = Math.Max(top, result.Scene.GroundElevation + Math.Min(ShadowHeight, ShadowHeightLimit));
            displayTop = top;
        }
        projection = new SceneProjection3D(scene, new Rect(18, 18, Bounds.Width - 36, Bounds.Height - 36),
            _zoom, _pan, _azimuth, _elevation, HeightMultiplier, displayTop, rangeDomes);
        return true;
    }

    private void UpdateRenderer3D(SceneProjection3D projection)
    {
        var result = OnlyKii ? null : GetSpatialResult();
        if (result is not null && ShowCoverageVolume) _coverageSurface ??= SpatialCoverageSurface.Create(result, RadarIndex);
        if (result is not null && ShowRadioShadows && !_shadowVolumeReady)
        {
            _shadowVolume = result.Radars.Count > 1
                ? GetBlindZones(result).Surface
                : SpatialShadowVolume.Create(result, RadarIndex);
            _shadowVolumeReady = true;
        }
        var common = result?.Radars.Count > 1 && (ShowRadioShadows || ShowShadowSlice) ? GetBlindZones(result) : null;
        double? slice = common is not null && ShowShadowSlice
            ? projection.GroundZ + Math.Min(ShadowHeight, ShadowHeightLimit) : null;
        _renderer3D.Update(Scene!, projection, BrushColor(KiiBrush, Colors.DodgerBlue),
            BrushColor(ObstacleBrush, Colors.Gray), result is not null && ShowCoverageVolume ? _coverageSurface : null,
            result is not null && ShowRadioShadows ? _shadowVolume : null, OnlyKii, common, slice);
    }

    private static Color BrushColor(IBrush brush, Color fallback) => brush is ISolidColorBrush solid
        ? Color.FromArgb((byte)Math.Clamp(Math.Round(solid.Color.A * solid.Opacity), 0, 255), solid.Color.R, solid.Color.G, solid.Color.B)
        : fallback;

    private Point3D Anchor3D(SceneProjection3D projection, Point screen)
    {
        UpdateRenderer3D(projection);
        if (_renderer3D.TryGetHitPoint(screen, out Point3D point)) return point;
        Point2D ground = projection.ToGround(screen);
        return new Point3D(ground.X, ground.Y, projection.GroundZ);
    }

    private void DrawGrid(DrawingContext context, Viewport view, bool labels)
    {
        Rect visible = view.Plot.Intersect(view.Frame);
        if (visible.Width <= 0 || visible.Height <= 0) return;
        Point2D min = view.ToWorld(new Point(visible.Left, visible.Bottom));
        Point2D max = view.ToWorld(new Point(visible.Right, visible.Top));
        double step = GridStep(70 / view.Scale);
        var pen = new Pen(GridBrush, 1);

        for (double x = Math.Ceiling(min.X / step) * step; x <= max.X + step * 1e-8; x += step)
        {
            double px = view.ToScreen(new Point2D(x, min.Y)).X;
            if (labels)
            {
                FormattedText text = Text(x.ToString("0.##", CultureInfo.CurrentCulture));
                context.DrawText(text, new Point(px - text.Width / 2, view.Plot.Bottom + 7));
            }
            else context.DrawLine(pen, new Point(px, visible.Top), new Point(px, visible.Bottom));
        }
        for (double y = Math.Ceiling(min.Y / step) * step; y <= max.Y + step * 1e-8; y += step)
        {
            double py = view.ToScreen(new Point2D(min.X, y)).Y;
            if (labels)
            {
                FormattedText text = Text(y.ToString("0.##", CultureInfo.CurrentCulture));
                context.DrawText(text, new Point(view.Plot.Left - text.Width - 8, py - text.Height / 2));
            }
            else context.DrawLine(pen, new Point(visible.Left, py), new Point(visible.Right, py));
        }
    }

    internal static void DrawScale(DrawingContext context, Rect plot, double scale, IBrush background, IBrush foreground)
    {
        if (plot.Width < 135 || plot.Height < 70 || scale <= 0) return;
        double meters = GridStep(76 / scale);
        double length = meters * scale;
        var label = new FormattedText(meters >= 1000 ? $"{meters / 1000:0.##} км" : $"{meters:0.###} м",
            CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 11, foreground);
        double x = plot.Right - length - 12, y = plot.Bottom - 11;
        using (context.PushOpacity(.92))
            context.DrawRectangle(background, null, new Rect(x - 7, y - 25, length + 14, 33), 4, 4);
        var pen = new Pen(foreground, 1.5);
        context.DrawLine(pen, new Point(x, y), new Point(x + length, y));
        context.DrawLine(pen, new Point(x, y - 5), new Point(x, y));
        context.DrawLine(pen, new Point(x + length, y - 5), new Point(x + length, y));
        context.DrawText(label, new Point(x + (length - label.Width) / 2, y - 21));
    }

    private static double GridStep(double target)
    {
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(target)));
        double fraction = target / magnitude;
        return magnitude * (fraction < 1.5 ? 1 : fraction < 3.5 ? 2 : fraction < 7.5 ? 5 : 10);
    }

    public SceneObject? FindObjectAt(Point position)
    {
        if (Is3DActive && TryGetProjection3D(out SceneProjection3D projection))
        {
            UpdateRenderer3D(projection);
            return _renderer3D.FindObjectAt(position);
        }
        if (Scene is not { } scene || !TryGetViewport(out Viewport view) || !view.Plot.Contains(position)) return null;
        Point2D world = view.ToWorld(position);
        double radius = 7 / view.Scale;
        var candidates = scene.QueryObjectIndices(world.X - radius, world.Y - radius, world.X + radius, world.Y + radius);
        if (OnlyKii) candidates.RemoveAll(i => scene.Objects[i].Type != SceneObjectType.Kii);
        foreach (int i in candidates)
            if (scene.Objects[i].Geometry.Footprint.Contains(world)) return scene.Objects[i];

        SceneObject? nearest = null;
        double bestDistance = 7;
        foreach (int i in candidates)
        {
            var item = scene.Objects[i];
            if (!IsTiny(item, view)) continue;
            Point center = view.ToScreen(item.Geometry.Footprint.GetCenterPoint());
            double distance = double.Hypot(center.X - position.X, center.Y - position.Y);
            if (distance < bestDistance)
            {
                nearest = item;
                bestDistance = distance;
            }
        }
        return nearest;
    }

    private static bool IsTiny(SceneObject item, Viewport view) =>
        Math.Max(item.Geometry.Size.Length, item.Geometry.Size.Width) * view.Scale < 5;

    internal void UpdateCoordinates(Point screen)
    {
        Point2D? location = null;
        string altitude = "";
        if (Is3DActive && TryGetProjection3D(out var projection) && projection.Plot.Contains(screen))
        {
            var hit = Anchor3D(projection, screen);
            location = new Point2D(hit.X, hit.Y);
            altitude = $"   Z {hit.Z:0.#} м";
            if (!OnlyKii && (ShowRadioShadows || ShowShadowSlice) && GetSpatialResult() is { Radars.Count: > 1 } result)
                altitude += "   ·   " + GetBlindZones(result).DescribePoint(new(hit.X, hit.Y, hit.Z));
        }
        else if (!Is3DActive && TryGetViewport(out var view) && view.Plot.Contains(screen))
            location = view.ToWorld(screen);
        string label = "";
        if (location is { } p && Scene?.Bounds.Footprint.Contains(p) == true)
        {
            label = $"X {p.X:0.#} м   Y {p.Y:0.#} м{altitude}";
            if (Projector?.Unproject(p) is { } geo)
                label += $"   ·   {geo.Latitude:F6}°   {geo.Longitude:F6}°";
        }
        SetAndRaise(CoordinatesProperty, ref _coordinates, label);
    }

    private void UpdateHover(Point position)
    {
        _hoveredObject = FindObjectAt(position);
        _hoverPosition = _hoveredObject is null ? null : position;
        InvalidateVisual();
    }

    private void ClearHover()
    {
        _hoveredObject = null;
        _hoverPosition = null;
        InvalidateVisual();
    }

    private void DrawHoverInfo(DrawingContext context)
    {
        if (_hoveredObject is not { } item || _hoverPosition is not { } pointer) return;
        string kind = item.Type == SceneObjectType.Kii ? "КИИ" : "Помеха";
        Point3D origin = item.Geometry.Origin;
        Size3D size = item.Geometry.Size;
        string description = $"{kind} · {item.Id}\n" +
            $"Xmin: {origin.X:0.##} м · Ymin: {origin.Y:0.##} м\n" +
            $"Основание Z: {origin.Z:0.##} м\n" +
            $"Габариты: {size.Length:0.##} × {size.Width:0.##} × {size.Height:0.##} м";
        FormattedText text = Text(description);
        text.MaxTextWidth = Math.Max(40, Bounds.Width - 36);
        double width = text.Width + 20;
        double height = text.Height + 20;
        double left = Math.Clamp(pointer.X + 14, 8, Math.Max(8, Bounds.Width - width - 8));
        double top = Math.Clamp(pointer.Y + 14, 8, Math.Max(8, Bounds.Height - height - 8));
        var box = new Rect(left, top, width, height);
        context.DrawRectangle(InfoBackground, new Pen(KiiBrush, 1), box, 6, 6);
        context.DrawText(text, new Point(left + 10, top + 10));
    }

    private FormattedText Text(string value) => new(value, CultureInfo.CurrentCulture,
        FlowDirection.LeftToRight, Typeface.Default, 11, TextBrush);
    private void DrawText(DrawingContext context, string value, Point position) => context.DrawText(Text(value), position);

    private bool IsPlain3DView => Is3DActive && Placement is null && SpatialPlacement is null;

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        Point position = e.GetPosition(this);
        if (_isRotating)
        {
            Vector delta = position - _dragPosition;
            _dragPosition = position;
            RotateView(delta.X * .4, -delta.Y * .3);
            e.Handled = true;
        }
        else if (_isPanning)
        {
            _pan += position - _dragPosition;
            _dragPosition = position;
            ClampPan();
            ClearHover();
            e.Handled = true;
        }
        else UpdateHover(position);
        if (!IsPlain3DView || (!_isRotating && !_isPanning)) UpdateCoordinates(position);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetAndRaise(CoordinatesProperty, ref _coordinates, "");
        ClearHover();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (Scene is null) return;
        PointerPointProperties buttons = e.GetCurrentPoint(this).Properties;
        if (!buttons.IsLeftButtonPressed && !buttons.IsRightButtonPressed && !buttons.IsMiddleButtonPressed) return;
        _dragButton = buttons.IsLeftButtonPressed ? MouseButton.Left : buttons.IsRightButtonPressed ? MouseButton.Right : MouseButton.Middle;
        _isRotating = Is3DActive && _dragButton == MouseButton.Left && !e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        _isPanning = !_isRotating;
        _rotationAnchor = _isRotating && TryGetProjection3D(out var rotationProjection)
            ? Anchor3D(rotationProjection, rotationProjection.Plot.Center) : null;
        _dragPosition = e.GetPosition(this);
        _dragPointer = e.Pointer;
        e.Pointer.Capture(this);
        Cursor = new Cursor(_isRotating ? StandardCursorType.Hand : StandardCursorType.SizeAll);
        if (IsPlain3DView) SetAndRaise(CoordinatesProperty, ref _coordinates, "");
        ClearHover();
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if ((!_isPanning && !_isRotating) || e.InitialPressMouseButton != _dragButton) return;
        _isPanning = _isRotating = false;
        _rotationAnchor = null;
        _dragPointer = null;
        e.Pointer.Capture(null);
        Cursor = null;
        Point position = e.GetPosition(this);
        UpdateHover(position);
        if (IsPlain3DView) UpdateCoordinates(position);
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _isPanning = _isRotating = false;
        _rotationAnchor = null;
        _dragPointer = null;
        Cursor = null;
        ClearHover();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (Scene is null || e.Delta.Y == 0) return;
        Point position = e.GetPosition(this);
        ZoomAt(position, Math.Pow(1.15, Math.Clamp(e.Delta.Y, -4, 4)));
        UpdateHover(position);
        e.Handled = true;
    }

    private Point PlotCenter() => Is3DActive && TryGetProjection3D(out SceneProjection3D projection)
        ? projection.Plot.Center : TryGetViewport(out Viewport view) ? view.Plot.Center : Bounds.Center;

    private void ZoomAt(Point anchor, double factor)
    {
        if (Is3DActive && TryGetProjection3D(out SceneProjection3D before3D))
        {
            Point3D world3D = Anchor3D(before3D, anchor);
            _zoom = Math.Clamp(_zoom * factor, 1, 64);
            if (TryGetProjection3D(out SceneProjection3D after3D)) _pan += anchor - after3D.ToScreen(world3D);
            ClampPan();
            SetAndRaise(ZoomTextProperty, ref _zoomText, $"{_zoom * 100:0}%");
            ClearHover();
            return;
        }
        if (!TryGetViewport(out Viewport before)) return;
        Point2D world = before.ToWorld(anchor);
        _zoom = Math.Clamp(_zoom * factor, 1, 64);
        if (TryGetViewport(out Viewport after)) _pan += anchor - after.ToScreen(world);
        ClampPan();
        SetAndRaise(ZoomTextProperty, ref _zoomText, $"{_zoom * 100:0}%");
        ClearHover();
    }

    private void ClampPan()
    {
        Rect plot, frame;
        if (Is3DActive && TryGetProjection3D(out SceneProjection3D projection))
        {
            plot = projection.Plot; frame = projection.Frame;
        }
        else if (TryGetViewport(out Viewport view))
        {
            plot = view.Plot; frame = view.Frame;
        }
        else return;
        double dx = frame.Right < plot.Left + 24 ? plot.Left + 24 - frame.Right
            : frame.Left > plot.Right - 24 ? plot.Right - 24 - frame.Left : 0;
        double dy = frame.Bottom < plot.Top + 24 ? plot.Top + 24 - frame.Bottom
            : frame.Top > plot.Bottom - 24 ? plot.Bottom - 24 - frame.Top : 0;
        _pan += new Vector(dx, dy);
    }

    private bool TryGetViewport(out Viewport view)
    {
        view = default;
        if (Scene is not { } scene || Bounds.Width <= 100 || Bounds.Height <= 90) return false;
        var plot = new Rect(60, 24, Bounds.Width - 80, Bounds.Height - 72);
        double scale = Math.Min(plot.Width / scene.Bounds.Size.Length, plot.Height / scene.Bounds.Size.Width) * _zoom;
        var frame = new Rect(plot.Center.X - scene.Bounds.Size.Length * scale / 2 + _pan.X,
            plot.Center.Y - scene.Bounds.Size.Width * scale / 2 + _pan.Y,
            scene.Bounds.Size.Length * scale, scene.Bounds.Size.Width * scale);
        view = new Viewport(plot, frame, scale, scene.Bounds.Footprint.MinX, scene.Bounds.Footprint.MaxY);
        return true;
    }

    private readonly record struct Viewport(Rect Plot, Rect Frame, double Scale, double MinX, double MaxY)
    {
        public Matrix WorldToScreen => new(Scale, 0, 0, -Scale, Frame.Left - MinX * Scale, Frame.Top + MaxY * Scale);

        public Point ToScreen(Point2D point) => new(Frame.Left + (point.X - MinX) * Scale,
            Frame.Top + (MaxY - point.Y) * Scale);
        public Point2D ToWorld(Point point) => new(MinX + (point.X - Frame.Left) / Scale,
            MaxY - (point.Y - Frame.Top) / Scale);
    }
}

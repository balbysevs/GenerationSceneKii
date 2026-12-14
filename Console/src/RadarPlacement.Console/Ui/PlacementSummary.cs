using RadarPlacement.Serialization;

namespace RadarPlacement.ConsoleApp;

internal static class PlacementSummary
{
    internal static void Show(ConsoleUi ui, SceneFilePlacement placement, TimeSpan elapsed)
    {
        switch (placement)
        {
            case PlanarFilePlacement planar:
                var result2D = planar.Result;
                ui.Line($"2D | Радаров: {result2D.Radars.Count} | Площадь покрытия: {ConsoleUi.Number(result2D.Coverage.CoveredArea)} м² ({ConsoleUi.Percentage(result2D.Coverage.CoveragePercent)})");
                for (int i = 0; i < result2D.Radars.Count; i++)
                {
                    var point = result2D.Radars[i].Position;
                    ui.Line($"  Радар {i + 1} — X {ConsoleUi.Number(point.X)}, Y {ConsoleUi.Number(point.Y)} м");
                }
                break;
            case SpatialFilePlacement spatial:
                var result3D = spatial.Result;
                string coverage = result3D.Coverage.IsUnbounded ? "без верхней границы сцены"
                    : ConsoleUi.Percentage(result3D.Coverage.CoveragePercent);
                ui.Line($"3D | Радаров: {result3D.Radars.Count} | Объём покрытия: {ConsoleUi.Number(result3D.Coverage.CoveredVolume)} м³ ({coverage})");
                for (int i = 0; i < result3D.Radars.Count; i++)
                {
                    var radar = result3D.Radars[i];
                    ui.Line($"  Радар {i + 1} — X {ConsoleUi.Number(radar.Position.X)}, Y {ConsoleUi.Number(radar.Position.Y)}, Z {ConsoleUi.Number(radar.Position.Z)} м, высота вышки {ConsoleUi.Number(radar.TowerHeight)} м");
                }
                ui.Line($"Итоговая стоимость вышек: {result3D.TotalTowerCost.ToString("N2", ConsoleUi.Russian)} ₽");
                break;
        }
        ui.Line($"Время расчёта: {ConsoleUi.Number(elapsed.TotalSeconds)} с");
    }
}

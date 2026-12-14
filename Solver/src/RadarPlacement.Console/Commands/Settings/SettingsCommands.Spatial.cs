using System.Globalization;

namespace RadarPlacement.ConsoleApp;

internal sealed partial class SettingsCommands
{
    /// <summary>Считывает шаги по Z и цену вышки, затем применяет все три значения вместе.</summary>
    private void EditSpatialSettings()
    {
        var current = Session.Settings.Spatial ?? new RadarPlacement.Core.Configuration.SpatialSettings();
        double vertical = _ui.ReadNumber("Шаг покрытия по Z, м", current.VerticalCoverageStep, double.Epsilon, double.MaxValue);
        double tower = _ui.ReadNumber("Шаг перебора высот вышек 0–30 м", current.TowerHeightStep, double.Epsilon, double.MaxValue);
        decimal cost = ReadTowerCost(current.TowerCostAt30Meters);
        SetSettings(Session.Settings with
        {
            Spatial = current with { VerticalCoverageStep = vertical, TowerHeightStep = tower, TowerCostAt30Meters = cost }
        });
    }

    /// <summary>Читает неотрицательную цену в Decimal с точкой или запятой и оставляет старую по Enter.</summary>
    private decimal ReadTowerCost(decimal current)
    {
        while (true)
        {
            string value = _ui.Read($"Цена вышки 30 м, ₽ [{current}; Enter — оставить]: ");
            if (value.Length == 0) return current;
            if (decimal.TryParse(value.Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out decimal cost) && cost >= 0 && cost <= decimal.MaxValue / 10)
                return cost;
            _ui.Line("Введите неотрицательную цену в допустимом диапазоне Decimal.");
        }
    }
}

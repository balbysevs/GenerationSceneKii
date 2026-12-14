using RadarPlacement.Core.Results;
using RadarPlacement.Serialization;

namespace RadarPlacement.Features;

/// <summary>Снимок загруженного файла и последний успешно завершённый расчёт этой сцены.</summary>
public sealed class SceneEntry
{
    public string SourcePath { get; }
    public SceneSnapshot Document { get; }

    public SceneEntry(string sourcePath, SceneSnapshot document)
    {
        SourcePath = sourcePath;
        Document = document;
    }

    public RadarPlacementResult2D? Result { get; internal set; }
    /// <summary>Последний завершённый пространственный расчёт.</summary>
    public RadarPlacementResult3D? SpatialResult { get; internal set; }
    /// <summary>Наличие готового результата любого режима.</summary>
    public bool HasResult => Result is not null || SpatialResult is not null;
    /// <summary>Доля покрытия конечной области, null при отсутствии результата или неопределённой доле.</summary>
    public double? CoveragePercent => SpatialResult?.Coverage.CoveragePercent ?? Result?.Coverage.CoveragePercent;
    public string? SavedPath { get; internal set; }
    public string? LastFailure { get; internal set; }
    public TimeSpan CalculationTime { get; internal set; }

    /// <summary>Заменяет результат завершённого расчёта и сбрасывает прежний путь сохранения и сообщение об ошибке.</summary>
    internal void CompleteCalculation(RadarPlacementResult2D result, TimeSpan elapsed)
    {
        Result = result;
        SpatialResult = null;
        CalculationTime = elapsed;
        SavedPath = null;
        LastFailure = null;
    }

    /// <summary>Проверяет, совпадают ли параметры готового результата с заданными настройками.</summary>
    public bool UsesSettings(SolverSettings2D settings)
    {
        if (SpatialResult is not null)
        {
            var spatialSettings = settings.Spatial ?? new RadarPlacement.Core.Configuration.SpatialSettings();
            return SpatialResult.RadarSettings == settings.Radars &&
                SpatialResult.Discretization == settings.Discretization &&
                SpatialResult.Spatial == spatialSettings;
        }

        return Result is not null && Result.RadarSettings == settings.Radars && Result.Discretization == settings.Discretization;
    }

    /// <summary>Публикует новый 3D-результат после успешного расчёта и сбрасывает прежнее состояние записи.</summary>
    internal void CompleteCalculation(RadarPlacementResult3D result, TimeSpan elapsed)
    {
        SpatialResult = result;
        Result = null;
        CalculationTime = elapsed;
        SavedPath = null;
        LastFailure = null;
    }
}

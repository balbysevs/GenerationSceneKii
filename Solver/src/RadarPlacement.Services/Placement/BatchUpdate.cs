namespace RadarPlacement.Features;

/// <summary>Этап обработки одной сцены при расчёте серии.</summary>
public enum BatchStage { Started, Calculated, Saved, Failed, Cancelled }

/// <summary>Этап обработки сцены, её место в серии и сведения о готовом результате или ошибке.</summary>
public sealed record BatchUpdate(BatchStage Stage, SceneEntry Entry, int Index, int Total, bool NewResultReady = false, Exception? Error = null);

/// <summary>Количество рассчитанных, сохранённых и неудачных сцен и признак отмены серии.</summary>
public sealed record BatchSummary(int Calculated, int Saved, int Failed, bool Cancelled);

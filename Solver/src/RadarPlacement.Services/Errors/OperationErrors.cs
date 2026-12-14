using RadarPlacement.Core;
namespace RadarPlacement.Features;
internal static class OperationErrors
{
    /// <summary>Определяет, может ли приложение обработать ошибку отдельной операции и продолжить работу.</summary>
    internal static bool IsExpected(Exception error) => error is IOException or UnauthorizedAccessException or
        FormatException or ArgumentException or NotSupportedException or DiscretizationLimitExceededException;
}

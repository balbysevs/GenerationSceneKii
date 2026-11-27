using RadarPlacement.Core;
namespace RadarPlacement.Features;
internal static class OperationErrors
{
    internal static bool IsExpected(Exception error) => error is IOException or UnauthorizedAccessException or
        FormatException or ArgumentException or NotSupportedException or DiscretizationLimitExceededException;
}

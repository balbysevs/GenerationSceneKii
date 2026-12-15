using RadarPlacement.Features;

namespace RadarPlacement.ConsoleApp;

/// <summary>Ошибки ввода, файлов и настроенных лимитов возвращают пользователя в меню.</summary>
internal static class ConsoleErrors
{
    internal static bool IsExpected(Exception exception) => OperationErrors.IsExpected(exception);
}

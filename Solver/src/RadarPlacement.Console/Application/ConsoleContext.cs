using RadarPlacement.Features;
using RadarPlacement.Serialization;
namespace RadarPlacement.ConsoleApp;

/// <summary>Общие зависимости консольных команд текущего сеанса.</summary>
internal sealed record ConsoleContext(ConsoleUi Ui, OperationCancellation Cancellation, IApplicationSession Session,
    string DemoDirectory);
/// <summary>Даёт обработчикам команд доступ к диалогу, отмене, сеансу и папке примера.</summary>
internal abstract class ConsoleFeature
{
    private readonly ConsoleContext _context;

    protected ConsoleFeature(ConsoleContext context)
    {
        _context = context;
    }

    protected ConsoleUi _ui => _context.Ui;
    protected OperationCancellation _cancellation => _context.Cancellation;
    protected IApplicationSession Session => _context.Session;
    protected string _demoDirectory => _context.DemoDirectory;
}

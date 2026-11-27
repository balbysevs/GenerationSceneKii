using RadarPlacement.Features;
using RadarPlacement.Serialization;
namespace RadarPlacement.ConsoleApp;

internal sealed record ConsoleContext(ConsoleUi Ui, OperationCancellation Cancellation, IApplicationSession Session,
    string DemoDirectory);
internal abstract class ConsoleFeature(ConsoleContext context)
{
    protected ConsoleUi _ui => context.Ui;
    protected OperationCancellation _cancellation => context.Cancellation;
    protected IApplicationSession Session => context.Session;
    protected string _demoDirectory => context.DemoDirectory;
}

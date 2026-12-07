using OpcUa.Lads.Foundation.Server.Helpers;
using Serilog;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 10: Implement cover state-machine
//---------------------------------------------------------------
internal sealed class Step10Cover(LuminescenceReaderNodeManager nodeManager) : IWorkshopStep
{
    // raises an event when the cover opens or closes
    private readonly EventPublisher _events = new();

    private string _coverName = "Cover";

    public int Number => 10;

    /// <summary>
    /// The cover's state machine.
    /// </summary>
    public LadsStateMachine StateMachine { get; } = new(CoverStates.Closed);

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        var cover = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit.FunctionSet.Cover;
        _coverName = cover.Node.DisplayName.Text ?? _coverName;

        StateMachine.Bind(cover.CoverState.CurrentState);

        // In the LuminescenceReader nodeset, the Open and Close methods belong to the cover's
        // Operational group, and CoverState only references them: bind them there. The
        // nodeset has no Lock and Unlock methods, so the cover can't be locked.
        cover.Operational.Open.OnCall(() => Transit(CoverStates.Closed, CoverStates.Opened));
        cover.Operational.Close.OnCall(() => Transit(CoverStates.Opened, CoverStates.Closed));

        nodeManager.ConfigureWhenServerIsReady(builder, readyBuilder => _events.PublishOn(
            readyBuilder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit.FunctionSet.Cover.Builder,
            registerAsRootNotifier: !Step12DeviceHelper.PropagatesEvents));
    }

    public void Run()
    {
        StateMachine.SetState(CoverStates.Closed);
        Log.Information("Step 10: initialized cover state machine to \"Closed\"");
    }

    // a cover transition: from one state to another, with an event
    private void Transit(LadsState fromState, LadsState toState)
    {
        StateMachine.ChangeState(toState, fromState);
        _events.Raise($"{_coverName} {toState.Name.ToLowerInvariant()}");
        Log.Information("Step 10: cover {State}", toState.Name.ToLowerInvariant());
    }
}

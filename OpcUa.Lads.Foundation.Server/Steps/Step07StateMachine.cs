using Opc.Ua;
using Opc.Ua.Server.Fluent;
using Serilog;
using LadsObjectIds = Opc.Ua.LADS.ObjectIds;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 7: utilize OPC UA state-machines and its methods
//---------------------------------------------------------------
internal sealed class Step07StateMachine(LuminescenceReaderNodeManager nodeManager, LuminescenceReaderSimulation device)
    : IWorkshopStep
{
    // The states of the LADS FunctionalStateMachineType used by the temperature controller:
    // the name shown in CurrentState and the state node it refers to.
    private sealed record FunctionalState(string Name, ExpandedNodeId Id);

    private static readonly FunctionalState Stopped = new("Stopped", LadsObjectIds.FunctionalStateMachineType_Stopped);
    private static readonly FunctionalState Running = new("Running", LadsObjectIds.FunctionalStateMachineType_Running);
    private static readonly FunctionalState Stopping = new("Stopping", LadsObjectIds.FunctionalStateMachineType_Stopping);

    // how long the temperature controller stays in the Stopping state
    private static readonly TimeSpan StoppingDuration = TimeSpan.FromSeconds(1);

    // the method handlers run on several threads at the same time, so a lock guards the state
    private readonly Lock _stateLock = new();
    private FunctionalState _state = Stopped;

    // handles to publish the current state (its name and the id of the state node)
    private IValueUpdater<LocalizedText>? _currentStateName;
    private IValueUpdater<NodeId>? _currentStateId;

    public int Number => 7;

    /// <summary>
    /// Raised when the state machine has changed its state, with the name of the new state.
    /// </summary>
    public event Action<string>? StateChanged;

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        var controlFunctionState = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
            .FunctionSet.TemperatureController.ControlFunctionState;

        // first step: "promoting" the state machine (this depends on the tech/stacks capabilities).
        // The OPC Foundation classes for the LADS state machines describe their nodes, not their
        // states and transitions, so this step brings the few states it uses (see above) and
        // publishes the current one through the CurrentState variable and its Id property.
        controlFunctionState.CurrentState.Bind(out _currentStateName);
        controlFunctionState.CurrentState.Variable<NodeId>(new QualifiedName("Id")).Bind(out _currentStateId);

        // second step: bind functions for starting and stopping to OPC UA methods
        controlFunctionState.Start.OnCall(() => Start());
        controlFunctionState.StartWithTargetValue.OnCall(targetValue => Start(targetValue));
        controlFunctionState.Stop.OnCall(Stop);
    }

    public void Run()
    {
        // the controller is off until a client starts it
        device.TemperatureControllerIsOn = false;
        PublishState(Stopped);
        Log.Information("Step 7: initialized state machine to \"Stopped\"");
    }

    // callback functions associated to OPC UA method calls
    private void Start(Variant? targetValue = null)
    {
        double? targetTemperature = null;
        if (targetValue is { } value)
        {
            if (!value.TryGetValue(out double temperature))
            {
                throw new ServiceResultException(StatusCodes.BadTypeMismatch);
            }
            targetTemperature = temperature;
        }

        ChangeState(from: Stopped, to: Running);
        if (targetTemperature is { } target)
        {
            device.SetTargetTemperature(target);
        }
        Log.Information("Step 7: changed state machine to Running");
    }

    private void Stop()
    {
        ChangeState(from: Running, to: Stopping);
        Log.Information("Step 7: changed state machine to Stopping");

        // the device needs some time to stop: finish in the background, so the method call returns now
        _ = FinishStoppingAsync();
    }

    private async Task FinishStoppingAsync()
    {
        await Task.Delay(StoppingDuration);
        ChangeState(from: Stopping, to: Stopped);
        Log.Information("Step 7: changed state machine to Stopped");
    }

    // A state machine only allows the transitions of its type, such as Stopped to Running. When a
    // method is called in another state (like Stop while the controller is Stopped), the client
    // gets BadInvalidState.
    private void ChangeState(FunctionalState from, FunctionalState to)
    {
        lock (_stateLock)
        {
            if (_state != from)
            {
                throw new ServiceResultException(StatusCodes.BadInvalidState);
            }
            _state = to;

            // third step: bind the internal state variable to the state machine's current state
            device.TemperatureControllerIsOn = to == Running;
        }
        PublishState(to);
    }

    private void PublishState(FunctionalState state)
    {
        _currentStateName?.SetValue(new LocalizedText(state.Name));
        _currentStateId?.SetValue(ExpandedNodeId.ToNodeId(state.Id, nodeManager.SystemContext.NamespaceUris));
        StateChanged?.Invoke(state.Name);
    }
}

using Opc.Ua;
using Opc.Ua.Server.Fluent;
using Serilog;
using LadsObjectIds = Opc.Ua.LADS.ObjectIds;

namespace OpcUa.Lads.Foundation.Server;

public partial class LuminescenceReaderNodeManager
{
    //---------------------------------------------------------------
    // Step 7: utilize OPC UA state-machines and its methods
    //---------------------------------------------------------------
    // The states of the LADS FunctionalStateMachineType used by the temperature controller:
    // the name shown in CurrentState and the state node it refers to.
    private sealed record FunctionalState(string Name, ExpandedNodeId Id);

    private static readonly FunctionalState Stopped = new("Stopped", LadsObjectIds.FunctionalStateMachineType_Stopped);
    private static readonly FunctionalState Running = new("Running", LadsObjectIds.FunctionalStateMachineType_Running);
    private static readonly FunctionalState Stopping = new("Stopping", LadsObjectIds.FunctionalStateMachineType_Stopping);

    // how long the temperature controller stays in the Stopping state
    private static readonly TimeSpan StoppingDuration = TimeSpan.FromSeconds(1);

    private FunctionalState _temperatureControllerState = Stopped;

    // handles to publish the current state (its name and the id of the state node)
    private IValueUpdater<LocalizedText>? _currentStateName;
    private IValueUpdater<NodeId>? _currentStateId;

    // raised when the state machine has changed its state, with the name of the new state
    private event Action<string>? TemperatureControllerStateChanged;

    private void ConfigureStep07(ILuminescenceReaderNodeManagerBuilder builder)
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
        controlFunctionState.Start.OnCall(() => StartTemperatureController());
        controlFunctionState.StartWithTargetValue.OnCall(targetValue => StartTemperatureController(targetValue));
        controlFunctionState.Stop.OnCall(StopTemperatureController);
    }

    private void RunStep07()
    {
        // the controller is off until a client starts it
        lock (_deviceLock)
        {
            _temperatureControllerIsOn = false;
        }
        PublishTemperatureControllerState(Stopped);
        Log.Information("Step 7: initialized state machine to \"Stopped\"");
    }

    // callback functions associated to OPC UA method calls
    private void StartTemperatureController(Variant? targetValue = null)
    {
        double? targetTemperature = null;
        if (targetValue is { } value)
        {
            if (!value.TryGetValue(out double temperature))
            {
                throw new ServiceResultException(StatusCodes.BadTypeMismatch);
            }
            targetTemperature = ClampTargetTemperature(temperature);
        }

        ChangeTemperatureControllerState(from: Stopped, to: Running);
        if (targetTemperature is { } target)
        {
            UpdateTargetTemperature(target);
        }
        Log.Information("Step 7: changed state machine to Running");
    }

    private void StopTemperatureController()
    {
        ChangeTemperatureControllerState(from: Running, to: Stopping);
        Log.Information("Step 7: changed state machine to Stopping");

        // the device needs some time to stop: finish in the background, so the method call returns now
        _ = FinishStoppingAsync();
    }

    private async Task FinishStoppingAsync()
    {
        await Task.Delay(StoppingDuration);
        ChangeTemperatureControllerState(from: Stopping, to: Stopped);
        Log.Information("Step 7: changed state machine to Stopped");
    }

    // A state machine only allows the transitions of its type, such as Stopped to Running. When a
    // method is called in another state (like Stop while the controller is Stopped), the client
    // gets BadInvalidState.
    private void ChangeTemperatureControllerState(FunctionalState from, FunctionalState to)
    {
        lock (_deviceLock)
        {
            if (_temperatureControllerState != from)
            {
                throw new ServiceResultException(StatusCodes.BadInvalidState);
            }
            _temperatureControllerState = to;

            // third step: bind the internal state variable to the state machine's current state
            _temperatureControllerIsOn = to == Running;
        }
        PublishTemperatureControllerState(to);
    }

    private void PublishTemperatureControllerState(FunctionalState state)
    {
        _currentStateName?.SetValue(new LocalizedText(state.Name));
        _currentStateId?.SetValue(ExpandedNodeId.ToNodeId(state.Id, SystemContext.NamespaceUris));
        TemperatureControllerStateChanged?.Invoke(state.Name);
    }
}

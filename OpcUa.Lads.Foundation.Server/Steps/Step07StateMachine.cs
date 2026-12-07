using Opc.Ua;
using OpcUa.Lads.Foundation.Server.Helpers;
using Serilog;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 7: utilize OPC UA state-machines and its methods
//---------------------------------------------------------------
internal sealed class Step07StateMachine(LuminescenceReaderSimulation device) : IWorkshopStep
{
    // how long the temperature controller stays in the Stopping state
    private static readonly TimeSpan StoppingDuration = TimeSpan.FromSeconds(1);

    public int Number => 7;

    /// <summary>
    /// The temperature controller's state machine.
    /// </summary>
    public LadsStateMachine StateMachine { get; } = new(FunctionalStates.Stopped);

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        var controlFunctionState = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
            .FunctionSet.TemperatureController.ControlFunctionState;

        // first step: "promoting" the state machine (this depends on the tech/stacks capabilities).
        // The OPC Foundation classes for the LADS state machines describe their nodes, not their
        // states and transitions: LadsStateMachine keeps the state and publishes it (see Helpers).
        StateMachine.Bind(controlFunctionState.CurrentState);

        // second step: bind functions for starting and stopping to OPC UA methods
        controlFunctionState.Start.OnCall(() => Start());
        controlFunctionState.StartWithTargetValue.OnCall(targetValue => Start(targetValue));
        controlFunctionState.Stop.OnCall(Stop);

        // third step: bind the internal state variable to the state machine's current state
        StateMachine.StateChanged += state => device.TemperatureControllerIsOn = state == FunctionalStates.Running;
    }

    public void Run()
    {
        StateMachine.SetState(FunctionalStates.Stopped);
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

        // the controller can only start when it is stopped (otherwise the client gets BadInvalidState)
        StateMachine.ChangeState(FunctionalStates.Running, FunctionalStates.Stopped);
        if (targetTemperature is { } target)
        {
            device.SetTargetTemperature(target);
        }
        Log.Information("Step 7: changed state machine to Running");
    }

    private void Stop()
    {
        StateMachine.ChangeState(FunctionalStates.Stopping, FunctionalStates.Running);
        Log.Information("Step 7: changed state machine to Stopping");

        // the device needs some time to stop: finish in the background, so the method call returns now
        _ = FinishStoppingAsync();
    }

    private async Task FinishStoppingAsync()
    {
        await Task.Delay(StoppingDuration);
        StateMachine.SetState(FunctionalStates.Stopped);
        Log.Information("Step 7: changed state machine to Stopped");
    }
}

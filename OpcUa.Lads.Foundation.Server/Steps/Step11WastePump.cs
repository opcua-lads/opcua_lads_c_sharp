using Opc.Ua;
using Opc.Ua.Server.Fluent;
using OpcUa.Lads.Foundation.Server.Helpers;
using Serilog;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 11: Implement waste-pump as two-state control-function
//---------------------------------------------------------------
internal sealed class Step11WastePump(LuminescenceReaderNodeManager nodeManager, LuminescenceReaderSimulation device)
    : IWorkshopStep
{
    // raises an event when the pump turns on or off
    private readonly EventPublisher _events = new();

    // the waste pump's control function state machine: it always runs
    private readonly LadsStateMachine _stateMachine = new(FunctionalStates.Running);

    private IValueUpdater<bool>? _currentValue;
    private string _wastePumpName = "WastePump";
    private string _trueStateName = "On";
    private string _falseStateName = "Off";

    public int Number => 11;

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        var wastePump = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit.FunctionSet.WastePump;
        _wastePumpName = wastePump.Node.DisplayName.Text ?? _wastePumpName;

        // the names of the pump's two states, from the target value's TrueState and FalseState
        if (wastePump.TargetValue.Node is TwoStateDiscreteState targetValue)
        {
            _trueStateName = targetValue.TrueState?.Value.Text ?? _trueStateName;
            _falseStateName = targetValue.FalseState?.Value.Text ?? _falseStateName;
        }

        _stateMachine.Bind(wastePump.ControlFunctionState.CurrentState);

        // the target value switches the pump, the current value follows it
        wastePump.CurrentValue.Bind(out _currentValue);
        wastePump.TargetValue
            .OnRead(() => device.WastePumpIsOn)
            .OnWrite(SwitchWastePump);

        nodeManager.ConfigureWhenServerIsReady(builder, readyBuilder => _events.PublishOn(
            readyBuilder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit.FunctionSet.WastePump.Builder,
            registerAsRootNotifier: !Step12DeviceHelper.PropagatesEvents));
    }

    public void Run()
    {
        _stateMachine.SetState(FunctionalStates.Running);
        _currentValue?.SetValue(device.WastePumpIsOn);
        Log.Information("Step 11: initialized waste pump to \"Running\", turned {State}",
            device.WastePumpIsOn ? _trueStateName : _falseStateName);
    }

    // a client wrote the target value
    private void SwitchWastePump(bool isOn)
    {
        if (!device.SwitchWastePump(isOn))
        {
            return;
        }

        _currentValue?.SetValue(isOn);
        var stateName = isOn ? _trueStateName : _falseStateName;
        _events.Raise($"{_wastePumpName} turned {stateName}");
        Log.Information("Step 11: waste pump turned {State}", stateName);
    }
}

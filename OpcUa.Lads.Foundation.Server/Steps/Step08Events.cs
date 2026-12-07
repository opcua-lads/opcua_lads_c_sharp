using OpcUa.Lads.Foundation.Server.Helpers;
using Serilog;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 8: generate OPC UA events on selected state changes (use case: Audit trails)
//---------------------------------------------------------------
internal sealed class Step08Events(LuminescenceReaderNodeManager nodeManager,
    LuminescenceReaderSimulation device, Step07StateMachine stateMachine) : IWorkshopStep
{
    // raises events on the temperature controller (see Helpers)
    private readonly EventPublisher _events = new();

    private string _temperatureControllerName = "TemperatureController";

    public int Number => 8;

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        _temperatureControllerName = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
            .FunctionSet.TemperatureController.Node.DisplayName.Text ?? _temperatureControllerName;

        // The temperature controller becomes an event source. Like history, events are a
        // server-wide service, so the registration waits until the server is ready. Clients
        // receive the events through the Server object: from the temperature controller
        // directly, or from step 12 on, through the device.
        nodeManager.ConfigureWhenServerIsReady(builder, readyBuilder => _events.PublishOn(
            readyBuilder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
                .FunctionSet.TemperatureController.Builder,
            registerAsRootNotifier: !Step12DeviceHelper.PropagatesEvents));
    }

    public void Run()
    {
        // raise event whenever the state of the temperature-controller state machine has changed
        stateMachine.StateMachine.StateChanged += state =>
        {
            _events.Raise($"{_temperatureControllerName} state changed to \"{state}\".");
            Log.Information("Step 8: raised state-changed event");
        };

        // raise event whenever the target-value of the temperature-controller has changed
        device.TargetTemperatureChanged += value =>
        {
            _events.Raise($"{_temperatureControllerName} value changed to \"{value}\".");
            Log.Information("Step 8: raised value-changed event");
        };

        Log.Information("Step 8: raising events on temperature controller state and value changes");
    }
}

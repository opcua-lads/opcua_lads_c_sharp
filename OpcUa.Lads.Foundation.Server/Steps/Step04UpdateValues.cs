using Opc.Ua;
using Opc.Ua.Server.Fluent;
using Serilog;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 4: set OPC UA variable values from internal variables (use case: read values from the device)
//---------------------------------------------------------------
internal sealed class Step04UpdateValues(LuminescenceReaderSimulation device) : IWorkshopStep
{
    // how often the values are updated
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    // a handle to update the target value from code (the C# counterpart of setValueFromSource)
    private IValueUpdater<double>? _targetValue;

    public int Number => 4;

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        // first step: get selected LADS OPC UA objects through the typed builder
        var functionSet = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit.FunctionSet;
        var luminescenceSensor = functionSet.LuminescenceSensor;
        var temperatureController = functionSet.TemperatureController;

        // keep a handle on the target value, to publish it once the server runs (see Run)
        temperatureController.TargetValue.Bind(out _targetValue);

        // second step: periodically read values from the device and update their OPC UA peer
        // variables. PollEvery calls the function at every interval and publishes the result to
        // readers and subscribers.
        temperatureController.CurrentValue.PollEvery(UpdateInterval, device.MeasureTemperature);
        luminescenceSensor.SensorValue.PollEvery(UpdateInterval,
            () => new ArrayOf<double>(LuminescenceReaderSimulation.MeasureLuminescence()));
    }

    public void Run()
    {
        // initialize the target temperature in the server with the internal value, and publish
        // it again whenever it changes (the next steps change it)
        device.TargetTemperatureChanged += value => _targetValue?.SetValue(value);
        _targetValue?.SetValue(device.TargetTemperature);

        Log.Information("Step 4: setting temperature and luminescence values in a {Interval} second interval",
            UpdateInterval.TotalSeconds);
    }
}

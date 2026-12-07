using Opc.Ua;
using Opc.Ua.Server.Fluent;
using Serilog;

namespace OpcUa.Lads.Foundation.Server;

public partial class LuminescenceReaderNodeManager
{
    //---------------------------------------------------------------
    // Step 4: set OPC UA variable values from internal variables (use case: read values from the device)
    //---------------------------------------------------------------
    // luminescence sensor
    private const int Wells = 96;
    
    // temperature controller
    private const double Damping = 0.8;
    private const double AmbientTemperature = 25.0;
    private double _targetTemperature = 37.0;
    private double _currentTemperature = AmbientTemperature;
    private bool _temperatureControllerIsOn = true;
    
    // The server calls the value callbacks of the next steps from several threads at the same
    // time, so this lock guards the internal variables above.
    private readonly Lock _deviceLock = new();

    // how often the values are updated
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    // a handle to update the target value from code (the C# counterpart of setValueFromSource)
    private IValueUpdater<double>? _targetValue;

    // raised when the target temperature changes (the C# counterpart of on("value_changed"))
    private event Action<double>? TargetTemperatureChanged;

    private void ConfigureStep04(ILuminescenceReaderNodeManagerBuilder builder)
    {
        // first step: get selected LADS OPC UA objects through the typed builder
        var functionSet = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit.FunctionSet;
        var luminescenceSensor = functionSet.LuminescenceSensor;
        var temperatureController = functionSet.TemperatureController;

        // keep a handle on the target value, to initialize it once the server runs (see RunStep04)
        temperatureController.TargetValue.Bind(out _targetValue);

        // second step: periodically calculate values and update their OPC UA peer variables.
        // PollEvery calls the function at every interval and publishes the result to readers
        // and subscribers.
        temperatureController.CurrentValue.PollEvery(UpdateInterval, CalculateTemperature);
        luminescenceSensor.SensorValue.PollEvery(UpdateInterval, CalculateLuminescence);
    }

    private void RunStep04()
    {
        // initialize the target temperature in the server with the internal value
        lock (_deviceLock)
        {
            _targetValue?.SetValue(_targetTemperature);
        }

        Log.Information("Step 4: setting temperature and luminescence values in a {Interval} second interval",
            UpdateInterval.TotalSeconds);
    }

    // temperature with 1st order low pass filter and noise
    private double CalculateTemperature()
    {
        lock (_deviceLock)
        {
            var temperature = _temperatureControllerIsOn ? _targetTemperature : AmbientTemperature;
            _currentTemperature = Damping * _currentTemperature + (1 - Damping) * temperature;
            return _currentTemperature + 0.2 * (Random.Shared.NextDouble() - 0.5);
        }
    }

    // keep a new target temperature and publish it to OPC UA readers and subscribers
    private void UpdateTargetTemperature(double value)
    {
        lock (_deviceLock)
        {
            _targetTemperature = value;
            _targetValue?.SetValue(value);
        }
        TargetTemperatureChanged?.Invoke(value);
    }

    // array of luminescence readings with some noise
    private static ArrayOf<double> CalculateLuminescence()
    {
        var luminescence = new double[Wells];
        for (var index = 0; index < luminescence.Length; index++)
        {
            luminescence[index] = index * index + (Random.Shared.NextDouble() - 0.5);
        }
        return new ArrayOf<double>(luminescence);
    }
}

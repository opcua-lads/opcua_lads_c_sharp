namespace OpcUa.Lads.Foundation.Server;

/// <summary>
/// The simulated LuminescenceReader hardware: a temperature controller and a luminescence
/// sensor for a 96-well plate.
/// </summary>
/// <remarks>
/// This class holds the workshop's internal variables (<c>targetTemperature</c>,
/// <c>currentTemperature</c>, <c>temperatureControllerIsOn</c>). It knows nothing about
/// OPC UA: the workshop steps connect it to the OPC UA nodes of the device. The server calls
/// the steps from several threads at the same time, so a lock guards the variables.
/// </remarks>
public sealed class LuminescenceReaderSimulation
{
    /// <summary>
    /// The number of wells the luminescence sensor reads
    /// </summary>
    public const int Wells = 96;

    /// <summary>
    /// The temperature the device cools down to while the controller is off
    /// </summary>
    public const double AmbientTemperature = 25.0;

    // how fast the temperature follows the target (1st order low pass filter)
    private const double Damping = 0.8;

    private readonly Lock _lock = new();
    private double _targetTemperature = 37.0;
    private double _currentTemperature = AmbientTemperature;
    private double _minimumTargetTemperature = double.NegativeInfinity;
    private double _maximumTargetTemperature = double.PositiveInfinity;
    private bool _temperatureControllerIsOn = true;
    private bool _wastePumpIsOn;

    /// <summary>
    /// Raised when the target temperature has changed, with the new value. It is raised inside
    /// the lock, so subscribers see the changes in the order they were made.
    /// </summary>
    public event Action<double>? TargetTemperatureChanged;

    /// <summary>
    /// The temperature the controller heats or cools to
    /// </summary>
    public double TargetTemperature
    {
        get
        {
            lock (_lock)
            {
                return _targetTemperature;
            }
        }
    }

    /// <summary>
    /// Whether the temperature controller is on; when it is off, the device cools down
    /// </summary>
    public bool TemperatureControllerIsOn
    {
        get
        {
            lock (_lock)
            {
                return _temperatureControllerIsOn;
            }
        }
        set
        {
            lock (_lock)
            {
                _temperatureControllerIsOn = value;
            }
        }
    }

    /// <summary>
    /// Whether the waste pump is on
    /// </summary>
    public bool WastePumpIsOn
    {
        get
        {
            lock (_lock)
            {
                return _wastePumpIsOn;
            }
        }
    }

    /// <summary>
    /// Turns the waste pump on or off.
    /// </summary>
    /// <returns>Whether the pump has changed its state.</returns>
    public bool SwitchWastePump(bool isOn)
    {
        lock (_lock)
        {
            var changed = _wastePumpIsOn != isOn;
            _wastePumpIsOn = isOn;
            return changed;
        }
    }

    /// <summary>
    /// Limits the target temperatures the controller accepts.
    /// </summary>
    public void LimitTargetTemperature(double minimum, double maximum)
    {
        lock (_lock)
        {
            _minimumTargetTemperature = minimum;
            _maximumTargetTemperature = maximum;
        }
    }

    /// <summary>
    /// Sets the target temperature, clamped to the limits.
    /// </summary>
    /// <returns>The target temperature the controller uses.</returns>
    public double SetTargetTemperature(double value)
    {
        lock (_lock)
        {
            _targetTemperature = Math.Clamp(value, _minimumTargetTemperature, _maximumTargetTemperature);
            TargetTemperatureChanged?.Invoke(_targetTemperature);
            return _targetTemperature;
        }
    }

    /// <summary>
    /// Reads the current temperature: it follows the target (or the ambient temperature while
    /// the controller is off) with a 1st order low pass filter, plus some noise.
    /// </summary>
    public double MeasureTemperature()
    {
        lock (_lock)
        {
            var temperature = _temperatureControllerIsOn ? _targetTemperature : AmbientTemperature;
            _currentTemperature = Damping * _currentTemperature + (1 - Damping) * temperature;
            return _currentTemperature + 0.2 * (Random.Shared.NextDouble() - 0.5);
        }
    }

    /// <summary>
    /// Reads the luminescence of every well, with some noise.
    /// </summary>
    public static double[] MeasureLuminescence()
    {
        var luminescence = new double[Wells];
        for (var index = 0; index < luminescence.Length; index++)
        {
            luminescence[index] = index * index + (Random.Shared.NextDouble() - 0.5);
        }
        return luminescence;
    }
}

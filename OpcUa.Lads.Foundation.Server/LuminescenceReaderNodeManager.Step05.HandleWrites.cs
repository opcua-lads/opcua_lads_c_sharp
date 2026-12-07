using Opc.Ua;
using Serilog;

namespace OpcUa.Lads.Foundation.Server;

public partial class LuminescenceReaderNodeManager
{
    //---------------------------------------------------------------
    // Step 5: get value changes from OPC UA variables (use case: write values to the device)
    //---------------------------------------------------------------
    private Opc.Ua.Range? _targetTemperatureRange;

    private void ConfigureStep05(ILuminescenceReaderNodeManagerBuilder builder)
    {
        var temperatureController = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
            .FunctionSet.TemperatureController;

        // Without validation, it would be enough to copy written values to the internal variable:
        //     temperatureController.TargetValue.OnWrite(value => _targetTemperature = value);

        // get the range for the supplied value from the targetValue that was populated by the nodeset file
        _targetTemperatureRange = temperatureController.Node.TargetValue?.EURange?.Value;

        // bind a getter and a setter to the variable: the setter validates the value and keeps it
        // in the internal variable, the getter returns the internal variable
        temperatureController.TargetValue
            .OnRead(() => { lock (_deviceLock) { return _targetTemperature; } })
            .OnWrite(SetTargetTemperature);
    }

    private void RunStep05()
    {
        Log.Information("Step 5: validating target temperature writes (range {Low} to {High})",
            _targetTemperatureRange?.Low, _targetTemperatureRange?.High);
    }

    private void SetTargetTemperature(double value)
    {
        var clampedValue = ClampTargetTemperature(value);
        if (clampedValue != value)
        {
            // value clamped to euRange: publish the clamped value, so subscribers see it
            // instead of the written one
            UpdateTargetTemperature(clampedValue);
            Log.Information("Step 5: Clamped set variable to {TargetTemperature}", clampedValue);

            // A write handler reports its status code by throwing it. GoodClamped is a Good status:
            // the client learns that the write succeeded with a changed value.
            throw new ServiceResultException(StatusCodes.GoodClamped);
        }

        // value within euRange
        UpdateTargetTemperature(value);
        Log.Information("Step 5: Set variable to {TargetTemperature} without clamping", value);
    }

    // limit a target temperature to the range declared in the nodeset
    private double ClampTargetTemperature(double value)
    {
        var range = _targetTemperatureRange;
        return range is null ? value : Math.Clamp(value, range.Low, range.High);
    }
}

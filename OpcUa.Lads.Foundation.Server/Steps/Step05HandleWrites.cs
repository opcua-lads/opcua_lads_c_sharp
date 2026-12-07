using Opc.Ua;
using Serilog;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 5: get value changes from OPC UA variables (use case: write values to the device)
//---------------------------------------------------------------
internal sealed class Step05HandleWrites(LuminescenceReaderSimulation device) : IWorkshopStep
{
    private Opc.Ua.Range? _targetTemperatureRange;

    public int Number => 5;

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        var temperatureController = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
            .FunctionSet.TemperatureController;

        // Without validation, it would be enough to pass written values to the device:
        //     temperatureController.TargetValue.OnWrite(value => device.SetTargetTemperature(value));

        // get the range for the supplied value from the targetValue that was populated by the
        // nodeset file, and let the device only accept target temperatures within it
        _targetTemperatureRange = temperatureController.Node.TargetValue?.EURange?.Value;
        if (_targetTemperatureRange is { } range)
        {
            device.LimitTargetTemperature(range.Low, range.High);
        }

        // bind a getter and a setter to the variable: the setter passes the value to the device,
        // the getter returns the device's value
        temperatureController.TargetValue
            .OnRead(() => device.TargetTemperature)
            .OnWrite(SetTargetTemperature);
    }

    public void Run()
    {
        Log.Information("Step 5: validating target temperature writes (range {Low} to {High})",
            _targetTemperatureRange?.Low, _targetTemperatureRange?.High);
    }

    private void SetTargetTemperature(double value)
    {
        // the device clamps the value to the range (step 4 publishes the clamped value, so
        // subscribers see it instead of the written one)
        var appliedValue = device.SetTargetTemperature(value);
        if (!Equals(appliedValue, value))
        {
            Log.Information("Step 5: Clamped set variable to {TargetTemperature}", appliedValue);

            // A write handler reports its status code by throwing it. GoodClamped is a Good status:
            // the client learns that the write succeeded with a changed value.
            throw new ServiceResultException(StatusCodes.GoodClamped);
        }

        // value within euRange
        Log.Information("Step 5: Set variable to {TargetTemperature} without clamping", value);
    }
}

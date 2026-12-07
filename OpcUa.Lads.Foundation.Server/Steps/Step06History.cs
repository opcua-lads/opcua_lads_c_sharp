using Opc.Ua.Server.Fluent;
using Serilog;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 6: provide value history for internal variables (depends on tech stack)
//---------------------------------------------------------------
internal sealed class Step06History(LuminescenceReaderNodeManager nodeManager) : IWorkshopStep
{
    public int Number => 6;

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        // History is a server-wide service: the variable can only be connected to a historian
        // once the server is ready, so this registration waits until then.
        nodeManager.ConfigureWhenServerIsReady(builder, readyBuilder =>
        {
            var temperatureController = readyBuilder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
                .FunctionSet.TemperatureController;

            // Historize sets the Historizing attribute and records every value change. Without a
            // historian of our own, the server keeps the history in memory.
            temperatureController.CurrentValue.Historize();
        });
    }

    public void Run()
    {
        Log.Information("Step 6: enabled history on temperature value");
    }
}

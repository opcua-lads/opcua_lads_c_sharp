using Opc.Ua.Server.Fluent;
using Serilog;

namespace OpcUa.Lads.Foundation.Server;

public partial class LuminescenceReaderNodeManager
{
    //---------------------------------------------------------------
    // Step 6: provide value history for internal variables (depends on tech stack)
    //---------------------------------------------------------------
    private void ConfigureStep06(ILuminescenceReaderNodeManagerBuilder builder)
    {
        // History is a server-wide service: the variable can only be connected to a historian
        // once the server is ready, so this registration is deferred until then (see
        // OnServerReadyAsync in LuminescenceReaderNodeManager.cs).
        DeferPublishedAuthoringUntilReady(builder, (published, _) =>
        {
            var typedBuilder = new LuminescenceReaderNodeManagerTypedBuilder(published);
            var temperatureController = typedBuilder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
                .FunctionSet.TemperatureController;

            // Historize sets the Historizing attribute and records every value change. Without a
            // historian of our own, the server keeps the history in memory.
            temperatureController.CurrentValue.Historize();
            return default;
        });
    }

    private static void RunStep06()
    {
        Log.Information("Step 6: enabled history on temperature value");
    }
}

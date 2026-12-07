using Opc.Ua.Server;
using Opc.Ua.Server.Fluent;

namespace OpcUa.Lads.Foundation.Server;

/// <summary>
/// Node manager for the LuminescenceReader namespace.
/// </summary>
/// <remarks>
/// The <c>[NodeManager]</c> attribute asks the OPC Foundation source generator to complete
/// this partial class from <c>NodeSets/LuminescenceReader.xml</c>. The generated part loads
/// the LuminescenceReader types and the <c>LuminescenceReaderDevice</c> instance into the
/// server and creates a <c>LuminescenceReaderNodeManagerFactory</c> to register the manager
/// with. The LADS, Machinery, AMB and DI types the device uses come from the LADS package
/// (see <c>AddLadsToMachinery</c> in Program.cs).
///
/// Each workshop step is in its own file, <c>LuminescenceReaderNodeManager.StepNN.*.cs</c>,
/// next to this one (IDEs show them nested under it). The workshop runs all
/// steps after the server has started. Here they run in two phases:
/// <list type="bullet">
/// <item><see cref="Configure(ILuminescenceReaderNodeManagerBuilder)"/> runs while the server
/// builds its address space. Steps that attach application code to nodes (value updates,
/// write handlers, method handlers) register it here, through the typed builder the
/// generator creates from the nodeset.</item>
/// <item><see cref="OnServerStartedAsync"/> runs once the server is ready. It walks through the
/// steps in workshop order: it explores the address space (steps 2 and 3) and starts the
/// behavior the earlier phase prepared.</item>
/// </list>
/// </remarks>
[NodeManager(NamespaceUri = "http://spectaris.de/LuminescenceReader/")]
public partial class LuminescenceReaderNodeManager : INodeManagerReadinessNotification
{
    partial void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        if (Workshop.Step < 4) return;
        ConfigureStep04(builder);

        if (Workshop.Step < 5) return;
        ConfigureStep05(builder);

        if (Workshop.Step < 6) return;
        ConfigureStep06(builder);

        if (Workshop.Step < 7) return;
        ConfigureStep07(builder);

        if (Workshop.Step < 8) return;
        ConfigureStep08(builder);
    }

    /// <summary>
    /// Completes the registrations that need the running server (history and events, see
    /// steps 6 and 8), before the startup steps run.
    /// </summary>
    ValueTask INodeManagerReadinessNotification.OnServerReadyAsync(CancellationToken cancellationToken)
    {
        return CompletePublishedConfigurationAsync(cancellationToken);
    }

    /// <summary>
    /// Runs the workshop steps once the server is ready.
    /// </summary>
    /// <param name="cancellationToken">Cancels the startup.</param>
    public async Task OnServerStartedAsync(CancellationToken cancellationToken)
    {
        // stop here if we only want to show step 1
        if (Workshop.Step < 2) return;
        var devices = await RunStep02Async(cancellationToken);

        // stop here if we only want to show step 2
        if (Workshop.Step < 3) return;
        RunStep03(devices);

        // stop here if we only want to show step 3
        if (Workshop.Step < 4) return;
        RunStep04();

        // stop here if we only want to show step 4
        if (Workshop.Step < 5) return;
        RunStep05();

        // stop here if we only want to show step 5
        if (Workshop.Step < 6) return;
        RunStep06();

        // stop here if we only want to show step 6
        if (Workshop.Step < 7) return;
        RunStep07();

        // stop here if we only want to show step 7
        if (Workshop.Step < 8) return;
        RunStep08();
    }
}

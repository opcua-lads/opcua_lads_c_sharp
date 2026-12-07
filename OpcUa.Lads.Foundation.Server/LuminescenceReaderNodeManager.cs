using Opc.Ua.Server;
using Opc.Ua.Server.Fluent;
using OpcUa.Lads.Foundation.Server.Steps;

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
/// Each workshop step from step 2 on is a class in the <c>Steps</c> folder (see
/// <see cref="IWorkshopStep"/>). This class creates them, up to the selected
/// <see cref="Workshop.Step"/>, and runs them in workshop order.
/// </remarks>
[NodeManager(NamespaceUri = "http://spectaris.de/LuminescenceReader/")]
public partial class LuminescenceReaderNodeManager : INodeManagerReadinessNotification
{
    private IReadOnlyList<IWorkshopStep> _steps = [];

    partial void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        // "stop here if we only want to show step N": only keep the steps up to the selected one
        _steps = CreateSteps().TakeWhile(step => step.Number <= Workshop.Step).ToList();

        foreach (var step in _steps)
        {
            step.Configure(builder);
        }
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
        foreach (var step in _steps)
        {
            await step.RunAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Runs <paramref name="configure"/> once the server is ready, for registrations that need
    /// the running server (history in step 6, events in step 8).
    /// </summary>
    /// <param name="builder">The builder passed to <see cref="IWorkshopStep.Configure"/>.</param>
    /// <param name="configure">Attaches code to nodes, through a builder for the running server.</param>
    internal void ConfigureWhenServerIsReady(
        ILuminescenceReaderNodeManagerBuilder builder,
        Action<ILuminescenceReaderNodeManagerBuilder> configure)
    {
        DeferPublishedAuthoringUntilReady(builder, (published, _) =>
        {
            configure(new LuminescenceReaderNodeManagerTypedBuilder(published));
            return default;
        });
    }

    // the workshop steps, in order, with what each one needs from the earlier ones
    private IEnumerable<IWorkshopStep> CreateSteps()
    {
        // the simulated device the steps connect to OPC UA (the workshop's internal variables)
        var device = new LuminescenceReaderSimulation();

        var findDevices = new Step02FindDevices(this);
        yield return findDevices;
        yield return new Step03AccessDevice(this, findDevices);
        yield return new Step04UpdateValues(device);
        yield return new Step05HandleWrites(device);
        yield return new Step06History(this);
        var stateMachine = new Step07StateMachine(device);
        yield return stateMachine;
        yield return new Step08Events(this, device, stateMachine);
        var programs = new Step09Programs(this, stateMachine);
        yield return programs;
        yield return new Step10Cover(this);
        yield return new Step11WastePump(this, device);
        yield return new Step12DeviceHelper(this, programs);
        yield return new Step13Aliases(this);
    }
}

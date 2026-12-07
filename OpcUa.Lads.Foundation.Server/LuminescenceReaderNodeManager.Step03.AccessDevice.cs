using Opc.Ua;
using Serilog;
using Spectaris.LuminescenceReader;

namespace OpcUa.Lads.Foundation.Server;

public partial class LuminescenceReaderNodeManager
{
    //---------------------------------------------------------------
    // Step 3: access the device as LuminescenceReader
    //---------------------------------------------------------------
    // The workshop first defines TypeScript interfaces to conveniently access the OPC UA objects.
    // In C#, the source generator creates them from the nodeset:
    // - typed node classes, such as LuminescenceReaderDeviceState, and
    // - a typed builder, ILuminescenceReaderNodeManagerBuilder, which reaches every node of the
    //   device instance by name, e.g.
    //   builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit.FunctionSet.TemperatureController.
    //   The next steps use it to attach code to the device (see the ConfigureStepNN methods).
    private LuminescenceReaderDeviceState? _luminescenceReaderDevice;

    private void RunStep03(IReadOnlyList<BaseObjectState> devices)
    {
        // find the device with a matching type: the generator registers LuminescenceReaderDeviceState
        // for the LuminescenceReaderDeviceType, so the server created the device with this class
        _luminescenceReaderDevice = devices.OfType<LuminescenceReaderDeviceState>().FirstOrDefault();

        // alternative pragmatic way completely omitting step 2: if the node-id is known, directly
        // access the device object (the generator provides the node-ids of the nodeset as constants,
        // and the device belongs to this node manager)
        var luminescenceDeviceId = ExpandedNodeId.ToNodeId(Spectaris.LuminescenceReader.ObjectIds.LuminescenceReaderDevice, SystemContext.NamespaceUris);
        _luminescenceReaderDevice ??= FindPredefinedNode<LuminescenceReaderDeviceState>(luminescenceDeviceId);

        Log.Information("Step 3: Found Device with browseName: {BrowseName}", _luminescenceReaderDevice?.BrowseName.Name);
    }
}

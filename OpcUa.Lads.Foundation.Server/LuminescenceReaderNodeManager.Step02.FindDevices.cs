using Opc.Ua;
using Serilog;

namespace OpcUa.Lads.Foundation.Server;

public partial class LuminescenceReaderNodeManager
{
    //---------------------------------------------------------------
    // Step 2: search for devices available in the server's DeviceSet
    // DeviceSet is defined by OPC UA Device Integration and represents the collection of devices in a server
    //---------------------------------------------------------------
    private async Task<IReadOnlyList<BaseObjectState>> RunStep02Async(CancellationToken cancellationToken)
    {
        // The DeviceSet node instance is created by the DI nodeset and is stable. That's why we can
        // use its ID directly. The DI package provides it as a constant, with the DI namespace URI;
        // ToNodeId turns it into the server's namespace index.
        var deviceSetNodeId = ExpandedNodeId.ToNodeId(Opc.Ua.Di.ObjectIds.DeviceSet, SystemContext.NamespaceUris);

        // The DeviceSet belongs to another node manager (the Machinery one), so we ask the server's
        // master node manager, which looks in all of them.
        var deviceSet = await FindNodeAsync<BaseObjectState>(deviceSetNodeId, cancellationToken)
            ?? throw new InvalidOperationException("The DI DeviceSet is missing.");

        // To list all devices in the DeviceSet we check for nodes that are referenced by
        // references of type `Aggregates` (or one of its subtypes, such as HasComponent)
        var references = new List<IReference>();
        deviceSet.GetReferences(SystemContext, references);

        var devices = new List<BaseObjectState>();
        foreach (var reference in references)
        {
            if (reference.IsInverse || !SystemContext.TypeTable.IsTypeOf(reference.ReferenceTypeId, ReferenceTypeIds.Aggregates))
            {
                continue;
            }

            var targetId = ExpandedNodeId.ToNodeId(reference.TargetId, SystemContext.NamespaceUris);
            if (await FindNodeAsync<BaseObjectState>(targetId, cancellationToken) is { } device)
            {
                devices.Add(device);
            }
        }

        foreach (var device in devices)
        {
            var deviceType = await FindNodeAsync<BaseTypeState>(device.TypeDefinitionId, cancellationToken);
            Log.Information("Step 2: Found device {Device} of type {DeviceType}", device.BrowseName.Name, deviceType?.BrowseName.Name);
        }

        return devices;
    }

    /// <summary>
    /// Finds a node in the server's address space, whichever node manager owns it.
    /// </summary>
    private async Task<T?> FindNodeAsync<T>(NodeId nodeId, CancellationToken cancellationToken) where T : NodeState
    {
        return await Server.NodeManager.FindNodeInAddressSpaceAsync(nodeId, cancellationToken) as T;
    }
}

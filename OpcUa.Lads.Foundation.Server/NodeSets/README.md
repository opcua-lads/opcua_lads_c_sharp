# NodeSets

`LuminescenceReader.xml` is the LuminescenceReader device model from the
[LADS workshop](https://github.com/opcua-lads/workshop/blob/main/nodesets/LuminescenceReader.xml).
At build time, the OPC Foundation source generator
(`OPCFoundation.NetStandard.Opc.Ua.SourceGeneration`) turns it into C# classes
and a node manager (see `LuminescenceReaderNodeManager.cs`).

The other nodesets the workshop loads (OPC UA, DI, AMB, Machinery and LADS) are not
needed here: they ship with the OPC Foundation NuGet packages.

## Differences from the workshop file

The workshop server (node-opcua) accepts the file as it is, but the .NET source
generator rejects three nodes, so they are removed from this copy. None of them is used
by the workshop.

| NodeId | Node | Why it is removed |
| --- | --- | --- |
| `ns=5;i=6282` | `Type` variable below the TemperatureController's `ControlFunctionState` | Its `ParentNodeId` names `ns=5;i=5083`, but no reference connects the two nodes. The generator stops with *HierarchicalReference from ParentNode (ns=5;i=5083) to Node ns=5;i=6282 (4:Type) not found*. |
| `ns=5;i=5077` | Empty `Operational` folder inside Injector1's `Operational` folder | It has the same browse name as its parent, so the generated C# builder class would contain a member with its own name. The generator stops with *child 'Operational' on 'OperationalBuilder' gets the nested wrapper type 'OperationalBuilder'*. |
| `ns=5;i=5074` | Empty `Operational` folder inside WastePump's `Operational` folder | Same as above. The `Organizes` reference from `TotalizedValue` to this folder is removed with it. |

Once the workshop file is fixed, replace this copy with it and delete this section.

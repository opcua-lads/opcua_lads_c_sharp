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
/// The workshop steps that bind the device to application code (step 2 onward) go into
/// the <c>Configure</c> partial methods of this class.
/// </remarks>
[NodeManager(NamespaceUri = "http://spectaris.de/LuminescenceReader/")]
public partial class LuminescenceReaderNodeManager
{
}

using Opc.Ua;
using Opc.Ua.Server.AliasNames;
using Serilog;
using FunctionalUnitObjectState = Opc.Ua.LADS.FunctionalUnitObjectState;
using FunctionState = Opc.Ua.LADS.FunctionState;
using LuminescenceReaderObjectIds = Spectaris.LuminescenceReader.ObjectIds;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 13: Create Tag-Variable aliases
//---------------------------------------------------------------
// OPC UA alias names (Part 17) give important variables short, flat names that clients can
// look up with the FindAlias method of the TagVariables object (or browse there). The
// workshop's addAliases (src/lads-utils.ts) creates them for the LADS variables of the device.
internal sealed class Step13Aliases(LuminescenceReaderNodeManager nodeManager) : IWorkshopStep
{
    // parent names left out of the alias names (getAliasName in the workshop)
    private static readonly HashSet<string> SkippedNames =
    [
        "DeviceSet", "FunctionalUnitSet", "FunctionSet", "Components", "TaskSet", "DeviceState",
        "FunctionalUnitState", "ProgramManager", "ControlFunctionState", "CoverState",
    ];

    /// <summary>
    /// The aliases of the TagVariables category. The server serves them from step 13 on (see
    /// Program.cs), and shows them as nodes under Aliases/TagVariables.
    /// </summary>
    /// <remarks>
    /// The server creates the alias nodes when it starts, and then follows the changes of the
    /// store. Only adding aliases (<c>AddAliasesAsync</c>) reports a change, and it needs the
    /// AddAliasesToCategory capability. The capability also offers the AddAliasesToCategory
    /// method to clients, but only to security administrators on an encrypted connection.
    /// </remarks>
    public static InMemoryAliasNameStore TagVariables { get; } = new(
    [
        new AliasNameCategoryDescriptor(ObjectIds.TagVariables, QualifiedName.From(BrowseNames.TagVariables),
            AliasNameCapabilities.FindAliasVerbose | AliasNameCapabilities.AddAliasesToCategory),
    ]);

    public int Number => 13;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var device = FindNode(LuminescenceReaderObjectIds.LuminescenceReaderDevice);
        var variables = new List<BaseVariableState>();
        AddDeviceVariables(device, variables);

        // each alias refers to its variable with an AliasFor reference
        var aliases = variables
            .Select(variable => new AliasAddRequest(GetAliasName(variable, device), variable.NodeId,
                null!, ReferenceTypeIds.AliasFor))
            .ToList();
        var results = await TagVariables.AddAliasesAsync(ObjectIds.TagVariables, aliases, cancellationToken);

        Log.Information("Step 13: created {Count} tag-variable aliases", results.Count(StatusCode.IsGood));
    }

    private void AddDeviceVariables(NodeState device, List<BaseVariableState> variables)
    {
        AddVariable(variables, device, "DeviceState", "CurrentState");
        AddVariable(variables, device, "DeviceHealth");
        AddVariable(variables, device, "MachineryItemState", "CurrentState");
        AddVariable(variables, device, "MachineryOperationMode", "CurrentState");
        AddVariable(variables, device, "OperationCounters", "OperationCycleCounter");
        AddVariable(variables, device, "OperationCounters", "OperationDuration");
        AddVariable(variables, device, "OperationCounters", "PowerOnDuration");

        foreach (var functionalUnit in GetChildren(FindChild(device, "FunctionalUnitSet")).OfType<FunctionalUnitObjectState>())
        {
            AddFunctionalUnitVariables(functionalUnit, variables);
            AddFunctionVariables(functionalUnit, variables);
        }
    }

    private void AddFunctionalUnitVariables(NodeState functionalUnit, List<BaseVariableState> variables)
    {
        AddVariable(variables, functionalUnit, "FunctionalUnitState", "CurrentState");
        foreach (var name in (string[])["CurrentPauseTime", "CurrentProgramTemplate", "CurrentRuntime",
                     "CurrentStepName", "CurrentStepNumber", "CurrentStepRuntime", "EstimatedRuntime",
                     "EstimatedStepNumbers", "EstimatedStepRuntime"])
        {
            AddVariable(variables, functionalUnit, "ProgramManager", "ActiveProgram", name);
        }
    }

    // the variables of the functions of a functional unit or function, and of their sub-functions
    private void AddFunctionVariables(NodeState parent, List<BaseVariableState> variables)
    {
        foreach (var function in GetChildren(FindChild(parent, "FunctionSet")).OfType<FunctionState>())
        {
            AddVariable(variables, function, "SensorValue");
            AddVariable(variables, function, "ControlFunctionState", "CurrentState");
            AddVariable(variables, function, "TargetValue");
            AddVariable(variables, function, "CurrentValue");
            AddVariable(variables, function, "TotalizedValue");
            AddVariable(variables, function, "CoverState", "CurrentState");
            AddFunctionVariables(function, variables);
        }
    }

    // add the variable at the path below the node, if the node has it
    private void AddVariable(List<BaseVariableState> variables, NodeState node, params string[] path)
    {
        NodeState? child = node;
        foreach (var name in path)
        {
            child = FindChild(child, name);
        }
        if (child is BaseVariableState variable)
        {
            variables.Add(variable);
        }
    }

    // The alias name joins the browse names from the device down to the variable, leaving out
    // the names of the sets and state machines in between, such as
    // LuminescenceReaderDevice_LuminescenceReaderUnit_TemperatureController_CurrentValue.
    private static string GetAliasName(NodeState variable, NodeState device)
    {
        var names = new List<string>();
        for (var node = variable; node is not null; node = (node as BaseInstanceState)?.Parent)
        {
            names.Insert(0, node.BrowseName.Name ?? string.Empty);
            if (node == device)
            {
                break;
            }
        }
        return string.Join("_", names.Where(name => !SkippedNames.Contains(name)));
    }

    // a child by its browse name, in whatever namespace
    private NodeState? FindChild(NodeState? node, string name)
    {
        return GetChildren(node).FirstOrDefault(child => child.BrowseName.Name == name);
    }

    private List<BaseInstanceState> GetChildren(NodeState? node)
    {
        var children = new List<BaseInstanceState>();
        node?.GetChildren(nodeManager.SystemContext, children);
        return children;
    }

    private NodeState FindNode(ExpandedNodeId nodeId)
    {
        var id = ExpandedNodeId.ToNodeId(nodeId, nodeManager.SystemContext.NamespaceUris);
        return nodeManager.FindPredefinedNode<NodeState>(id)
            ?? throw new ServiceResultException(StatusCodes.BadNodeIdUnknown);
    }
}

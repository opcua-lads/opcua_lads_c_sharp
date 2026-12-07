using Opc.Ua;
using Opc.Ua.LADS;
using Opc.Ua.Server.Fluent;
using OpcUa.Lads.Foundation.Server.Helpers;
using Serilog;
using LuminescenceReaderObjectIds = Spectaris.LuminescenceReader.ObjectIds;
using NameNodeIdDataType = Opc.Ua.AMB.NameNodeIdDataType;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 9: Running programs and generating results (dynamic creation of LADS OPC UA objects)
//---------------------------------------------------------------
internal sealed class Step09Programs(LuminescenceReaderNodeManager nodeManager, Step07StateMachine temperatureController)
    : IWorkshopStep
{
    // how long a program measures, how long it takes to finish, and how often it reports its progress
    private static readonly TimeSpan RunTime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan FinishTime = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan Delta = TimeSpan.FromMilliseconds(500);

    // how long the functional unit stays in the Stopping or Aborting state
    private static readonly TimeSpan StoppingDuration = TimeSpan.FromSeconds(1);

    private int _runId;

    // handles to update the active program and the result set from code
    private IValueUpdater<double>? _currentRuntime;
    private IValueUpdater<LocalizedText>? _currentStepName;
    private IValueUpdater<uint>? _currentStepNumber;
    private IValueUpdater<double>? _currentStepRuntime;
    private IValueUpdater<double>? _estimatedRuntime;
    private IValueUpdater<double>? _estimatedStepRuntime;
    private IValueUpdater<uint>? _estimatedStepNumbers;
    private IValueUpdater<string>? _deviceProgramRunId;
    private IValueUpdater<string>? _resultSetNodeVersion;

    public int Number => 9;

    /// <summary>
    /// The functional unit's state machine.
    /// </summary>
    public LadsStateMachine StateMachine { get; } = new(FunctionalStates.Stopped);

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        var functionalUnit = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit;
        var functionalUnitState = functionalUnit.FunctionalUnitState;
        var activeProgram = functionalUnit.ProgramManager.ActiveProgram;

        // the functional unit's state machine and its methods
        StateMachine.Bind(functionalUnitState.CurrentState);
        functionalUnitState.StartProgram.OnCall(StartProgram);
        // In the LuminescenceReader nodeset, the Stop and Abort methods belong to the functional
        // unit's Operational group, and FunctionalUnitState only references them: bind them there.
        functionalUnit.Operational.Stop.OnCall(() => StopOrAbortProgram(FunctionalStates.Stopping, FunctionalStates.Stopped));
        functionalUnit.Operational.Abort.OnCall(() => StopOrAbortProgram(FunctionalStates.Aborting, FunctionalStates.Aborted));

        // handles on the active program variables, which show the progress of the running program
        activeProgram.CurrentRuntime.Bind(out _currentRuntime);
        activeProgram.CurrentStepName.Bind(out _currentStepName);
        activeProgram.CurrentStepNumber.Bind(out _currentStepNumber);
        activeProgram.CurrentStepRuntime.Bind(out _currentStepRuntime);
        activeProgram.EstimatedRuntime.Bind(out _estimatedRuntime);
        activeProgram.EstimatedStepRuntime.Bind(out _estimatedStepRuntime);
        activeProgram.EstimatedStepNumbers.Bind(out _estimatedStepNumbers);
        activeProgram.DeviceProgramRunId.Bind(out _deviceProgramRunId);
        functionalUnit.ProgramManager.ResultSet.NodeVersion.Bind(out _resultSetNodeVersion);
    }

    public void Run()
    {
        StateMachine.SetState(FunctionalStates.Stopped);
        Log.Information("Step 9: initialized functional unit state machine to \"Stopped\"");
    }

    // callback function associated to the StartProgram method: returns the device program run id
    private string StartProgram(string programTemplateId, ArrayOf<KeyValueType> properties,
        string supervisoryJobId, string supervisoryTaskId, ArrayOf<SampleInfoType> samples)
    {
        // a program can only start when the functional unit is stopped or aborted
        // (otherwise the client gets BadInvalidState)
        StateMachine.ChangeState(FunctionalStates.Running, FunctionalStates.Stopped, FunctionalStates.Aborted);

        // initiate program run in the background, so the method call returns now
        var deviceProgramRunId = $"Run-{Interlocked.Increment(ref _runId)}";
        var run = new ProgramRun(deviceProgramRunId, programTemplateId, properties, supervisoryJobId,
            supervisoryTaskId, samples);
        _ = RunProgramInBackgroundAsync(run);

        return deviceProgramRunId;
    }

    private void StopOrAbortProgram(LadsState transitiveState, LadsState finalState)
    {
        StateMachine.ChangeState(transitiveState, FunctionalStates.Running);
        _ = FinishStoppingAsync(finalState);
    }

    private async Task FinishStoppingAsync(LadsState finalState)
    {
        await Task.Delay(StoppingDuration);
        StateMachine.SetState(finalState);
    }

    private async Task RunProgramInBackgroundAsync(ProgramRun run)
    {
        try
        {
            await RunProgramAsync(run);
        }
        catch (Exception exception)
        {
            Log.Error(exception, "Step 9: program run {RunId} failed", run.DeviceProgramRunId);
            StateMachine.SetState(FunctionalStates.Aborted);
        }
    }

    private async Task RunProgramAsync(ProgramRun run)
    {
        Log.Information("Step 9: run a program which generates results");

        // dynamically create a new result object in the result set and update its node version
        var startedTimestamp = DateTime.UtcNow;
        var result = await CreateResultAsync(run, startedTimestamp);
        _resultSetNodeVersion?.SetValue(startedTimestamp.ToString("O"));

        // the program template the program runs
        SetCurrentProgramTemplate(run.ProgramTemplateId);

        // The workshop also sets the functional unit's supported properties from the
        // properties argument. The LuminescenceReader nodeset has no SupportedPropertiesSet,
        // so there is nothing to set here.

        // initialize active-program runtime properties
        _currentRuntime?.SetValue(0);
        _currentStepName?.SetValue(new LocalizedText("Measure"));
        _currentStepNumber?.SetValue(1);
        _currentStepRuntime?.SetValue(0);
        _estimatedRuntime?.SetValue((RunTime + FinishTime).TotalMilliseconds);
        _estimatedStepRuntime?.SetValue(RunTime.TotalMilliseconds);
        _estimatedStepNumbers?.SetValue(2);
        _deviceProgramRunId?.SetValue(run.DeviceProgramRunId);

        // start all required functions (the functional unit is already running, see StartProgram)
        temperatureController.StateMachine.SetState(FunctionalStates.Running);
        for (var time = TimeSpan.Zero; time <= RunTime; time += Delta)
        {
            // update active-program runtime properties
            _currentRuntime?.SetValue(time.TotalMilliseconds);
            _currentStepRuntime?.SetValue(time.TotalMilliseconds);

            // do whatever is necessary for the run
            await Task.Delay(Delta);

            // check if run was stopped or aborted from remote
            if (StateMachine.State != FunctionalStates.Running)
            {
                break;
            }
        }
        temperatureController.StateMachine.SetState(FunctionalStates.Stopped);

        // finalize: get luminescence readings and add them to the VariableSet of the result
        result.Stopped?.Value = DateTime.UtcNow;
        result.Stopped?.ClearChangeMasks(nodeManager.SystemContext, false);
        await AddLuminescenceAsync(result, LuminescenceReaderSimulation.MeasureLuminescence());

        // simulate finish step
        _currentStepName?.SetValue(new LocalizedText("Finalizing"));
        _currentStepNumber?.SetValue(2);
        _currentStepRuntime?.SetValue(0);
        _estimatedStepRuntime?.SetValue(FinishTime.TotalMilliseconds);
        for (var time = TimeSpan.Zero; time <= FinishTime; time += Delta)
        {
            // update active-program runtime properties
            _currentRuntime?.SetValue((time + RunTime).TotalMilliseconds);
            _currentStepRuntime?.SetValue(time.TotalMilliseconds);

            // do whatever is necessary for the run
            await Task.Delay(Delta);
        }

        // a program stopped or aborted from remote has already reached its final state
        if (StateMachine.State == FunctionalStates.Running)
        {
            StateMachine.SetState(FunctionalStates.Stopped);
        }
        Log.Information("Step 9: program run {RunId} finished", run.DeviceProgramRunId);
    }

    // create the result of a program run in the result set, with the context information
    // provided by the input arguments
    private async Task<ResultState> CreateResultAsync(ProgramRun run, DateTime startedTimestamp)
    {
        var context = nodeManager.SystemContext;
        var resultSet = FindNode(LuminescenceReaderObjectIds.LuminescenceReaderDevice_FunctionalUnitSet_LuminescenceReaderUnit_ProgramManager_ResultSet);

        var result = context.CreateInstanceOfResultType(resultSet,
            new QualifiedName(run.DeviceProgramRunId, nodeManager.NamespaceIndex));
        result.Properties?.Value = run.Properties;
        result.SupervisoryJobId?.Value = run.SupervisoryJobId;
        result.SupervisoryTaskId?.Value = run.SupervisoryTaskId;
        result.Samples?.Value = run.Samples;
        result.Started?.Value = startedTimestamp;

        // the result set references its results as components: clients browse them this way
        result.ReferenceTypeId = ReferenceTypeIds.HasComponent;

        // the result becomes a node of the server, which clients can browse and read
        await nodeManager.AddNodeAsync(context, resultSet.NodeId, result, CancellationToken.None);
        return result;
    }

    // add the luminescence readings of all wells to the result
    private async Task AddLuminescenceAsync(ResultState result, double[] readings)
    {
        if (result.VariableSet is not { } variableSet)
        {
            return;
        }

        var luminescence = new BaseDataVariableState(variableSet);
        luminescence.Create(nodeManager.SystemContext, NodeId.Null,
            new QualifiedName("Luminescence", nodeManager.NamespaceIndex), default, true);
        luminescence.ReferenceTypeId = ReferenceTypeIds.HasComponent;
        luminescence.DataType = Opc.Ua.DataTypeIds.Double;
        luminescence.ValueRank = ValueRanks.OneDimension;
        luminescence.ArrayDimensions = [(uint)readings.Length];
        luminescence.Value = new ArrayOf<double>(readings);

        await nodeManager.AddNodeAsync(nodeManager.SystemContext, variableSet.NodeId, luminescence,
            CancellationToken.None);
    }

    // show the program template the program runs in the active program
    private void SetCurrentProgramTemplate(string programTemplateId)
    {
        if (FindProgramTemplate(programTemplateId) is not { } programTemplate ||
            FindNode(LuminescenceReaderObjectIds.LuminescenceReaderDevice_FunctionalUnitSet_LuminescenceReaderUnit_ProgramManager_ActiveProgram)
                is not ActiveProgramState { CurrentProgramTemplate: { } currentProgramTemplate })
        {
            return;
        }

        // CurrentProgramTemplate holds a structure (NameNodeIdDataType), which value updaters can't
        // publish: set the value on the variable node, and report the change to subscribers.
        currentProgramTemplate.Value = new NameNodeIdDataType
        {
            Name = new LocalizedText(programTemplateId),
            NodeId = programTemplate.NodeId,
        };
        currentProgramTemplate.ClearChangeMasks(nodeManager.SystemContext, false);
    }

    // the program template whose browse name is the program template id
    private BaseInstanceState? FindProgramTemplate(string programTemplateId)
    {
        var programTemplateSet = FindNode(LuminescenceReaderObjectIds.LuminescenceReaderDevice_FunctionalUnitSet_LuminescenceReaderUnit_ProgramManager_ProgramTemplateSet);
        var programTemplates = new List<BaseInstanceState>();
        programTemplateSet.GetChildren(nodeManager.SystemContext, programTemplates);
        return programTemplates.FirstOrDefault(template => template.BrowseName.Name == programTemplateId);
    }

    private NodeState FindNode(ExpandedNodeId nodeId)
    {
        var id = ExpandedNodeId.ToNodeId(nodeId, nodeManager.SystemContext.NamespaceUris);
        return nodeManager.FindPredefinedNode<NodeState>(id)
            ?? throw new ServiceResultException(StatusCodes.BadNodeIdUnknown);
    }

    // the input arguments of a StartProgram call
    private sealed record ProgramRun(string DeviceProgramRunId, string ProgramTemplateId,
        ArrayOf<KeyValueType> Properties, string SupervisoryJobId, string SupervisoryTaskId,
        ArrayOf<SampleInfoType> Samples);
}

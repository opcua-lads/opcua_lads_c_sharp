using Opc.Ua;
using Opc.Ua.LADS;
using Opc.Ua.Server.Fluent;
using OpcUa.Lads.Foundation.Server.Helpers;
using Serilog;
using DeviceHealthEnumeration = Opc.Ua.Di.DeviceHealthEnumeration;
using LuminescenceReaderObjectIds = Spectaris.LuminescenceReader.ObjectIds;
using MachineryObjectIds = Opc.Ua.Machinery.ObjectIds;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 12: Attach LADSDeviceHelper to implement standard behavior
// for event propagation and device level state-machines
//---------------------------------------------------------------
// The workshop's LADSDeviceHelper (src/lads-utils.ts) is a reusable class. This step does
// the same for the LuminescenceReader device.
internal sealed class Step12DeviceHelper(LuminescenceReaderNodeManager nodeManager, Step09Programs programs)
    : IWorkshopStep
{
    // how long the device initializes and shuts down
    private static readonly TimeSpan InitializationTime = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ShutdownTime = TimeSpan.FromSeconds(2);

    // raises the device events
    private readonly EventPublisher _events = new();

    // the device-level state machines
    private readonly LadsStateMachine _deviceState = new(DeviceStates.Initialization);
    private readonly LadsStateMachine _machineryItemState = new(MachineryItemStates.NotExecuting);
    private readonly LadsStateMachine _machineryOperationMode = new(MachineryOperationModes.None);

    private IValueUpdater<string>? _operationalLocation;
    private IValueUpdater<DeviceHealthEnumeration>? _deviceHealth;
    private string _deviceName = "LuminescenceReaderDevice";
    private string _functionalUnitName = "LuminescenceReaderUnit";

    /// <summary>
    /// Whether the device propagates the events of its functional units and functions (from
    /// step 12 on). The device then forwards their events to the Server object, so the
    /// functional units and functions must not do it themselves, or clients would receive
    /// their events twice.
    /// </summary>
    public static bool PropagatesEvents => Workshop.Step >= 12;

    public int Number => 12;

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        var device = builder.LuminescenceReaderDevice;
        _deviceName = device.Node.DisplayName.Text ?? _deviceName;
        _functionalUnitName = device.FunctionalUnitSet.LuminescenceReaderUnit.Node.DisplayName.Text ?? _functionalUnitName;

        device.OperationalLocation.Bind(out _operationalLocation);
        device.DeviceHealth.Bind(out _deviceHealth);

        // provide link to device in machines folder
        device.Builder.OrganizedBy(ExpandedNodeId.ToNodeId(MachineryObjectIds.Machines, device.Builder.Builder.Context.NamespaceUris));

        // bind the state machines and their methods
        _deviceState.Bind(device.DeviceState.CurrentState);
        _machineryItemState.Bind(device.MachineryItemState.CurrentState);
        _machineryOperationMode.Bind(device.MachineryOperationMode.CurrentState);
        device.DeviceState.GotoOperate.OnCall(EnterDeviceOperating);
        device.DeviceState.GotoSleep.OnCall(EnterDeviceSleep);
        device.DeviceState.GotoShutdown.OnCall(EnterDeviceShutdown);
        device.MachineryOperationMode.GotoMaintenance.OnCall(() => _machineryOperationMode.SetState(MachineryOperationModes.Maintenance));
        device.MachineryOperationMode.GotoProcessing.OnCall(() => _machineryOperationMode.SetState(MachineryOperationModes.Processing));
        device.MachineryOperationMode.GotoSetup.OnCall(() => _machineryOperationMode.SetState(MachineryOperationModes.Setup));

        // the device raises its own events and those of its functional units and functions
        nodeManager.ConfigureWhenServerIsReady(builder,
            readyBuilder => _events.PublishOn(readyBuilder.LuminescenceReaderDevice.Builder));
    }

    public void Run()
    {
        // provide some geographical location
        _operationalLocation?.SetValue("N 51 E 6.2");

        // The workshop also reacts on a failing device health: the device goes out of service
        // and aborts running functional units. Nothing changes the device health in this
        // sample, so it is just initialized.
        _deviceHealth?.SetValue(DeviceHealthEnumeration.NORMAL);

        // prepare event bubble up propagation
        BuildEventNotifierTree();

        // bind state changes
        _deviceState.StateChanged += OnDeviceStateChanged;
        _machineryItemState.StateChanged += state => RaiseEvent($"item state changed to {state}");
        _machineryOperationMode.StateChanged += state => RaiseEvent($"operation mode changed to {state}");
        programs.StateMachine.StateChanged += OnFunctionalUnitStateChanged;

        // initialize device
        EnterDeviceInitialization();
        Log.Information("Step 12: device helper attached, initializing device");
    }

    private void RaiseEvent(string message)
    {
        _events.Raise($"{_deviceName} {message}");
    }

    private void EnterDeviceInitialization()
    {
        _deviceState.SetState(DeviceStates.Initialization);
        _machineryOperationMode.SetState(MachineryOperationModes.None);
        _ = EnterDeviceOperatingAfterAsync(InitializationTime);
    }

    private async Task EnterDeviceOperatingAfterAsync(TimeSpan delay)
    {
        await Task.Delay(delay);
        EnterDeviceOperating();
    }

    private void EnterDeviceOperating()
    {
        if (_deviceState.State == DeviceStates.Operate)
        {
            return;
        }
        _deviceState.SetState(DeviceStates.Operate);
        _machineryOperationMode.SetState(MachineryOperationModes.Processing);
    }

    private void EnterDeviceSleep()
    {
        _deviceState.SetState(DeviceStates.Sleep);
    }

    private void EnterDeviceShutdown()
    {
        _deviceState.SetState(DeviceStates.Shutdown);
        _machineryOperationMode.SetState(MachineryOperationModes.None);
        _ = EnterDeviceInitializationAfterAsync(ShutdownTime);
    }

    private async Task EnterDeviceInitializationAfterAsync(TimeSpan delay)
    {
        await Task.Delay(delay);
        EnterDeviceInitialization();
    }

    private void OnDeviceStateChanged(LadsState state)
    {
        RaiseEvent($"state changed to {state}");
        if (state != DeviceStates.Operate)
        {
            AdjustMachineryItemState();
        }
    }

    private void OnFunctionalUnitStateChanged(LadsState state)
    {
        RaiseEvent($"{_functionalUnitName} state changed to {state}");
        AdjustMachineryItemState();
    }

    // the device is executing while its functional unit is running
    private void AdjustMachineryItemState()
    {
        _machineryItemState.SetState(programs.StateMachine.State == FunctionalStates.Running
            ? MachineryItemStates.Executing
            : MachineryItemStates.NotExecuting);
    }

    //---------------------------------------------------------------
    // Builds a tree of HasNotifier references (buildLADSEventNotifierTree in the workshop):
    // the device notifies the events of its functional units (through the functional unit
    // set), each functional unit those of its functions (through the function set). This
    // allows a client to subscribe to events within a sub-tree scope: subscribing to the
    // device includes the events of its functional units and functions.
    //---------------------------------------------------------------
    private void BuildEventNotifierTree()
    {
        var device = FindObject(LuminescenceReaderObjectIds.LuminescenceReaderDevice);
        var functionalUnitSet = FindObject(LuminescenceReaderObjectIds.LuminescenceReaderDevice_FunctionalUnitSet);
        var functionalUnit = FindObject(LuminescenceReaderObjectIds.LuminescenceReaderDevice_FunctionalUnitSet_LuminescenceReaderUnit);
        var functionSet = FindObject(LuminescenceReaderObjectIds.LuminescenceReaderDevice_FunctionalUnitSet_LuminescenceReaderUnit_FunctionSet);

        AddNotifier(device, functionalUnitSet);
        AddNotifier(functionalUnitSet, functionalUnit);
        AddNotifier(functionalUnit, functionSet);

        var functions = new List<BaseInstanceState>();
        functionSet.GetChildren(nodeManager.SystemContext, functions);
        foreach (var function in functions.OfType<FunctionState>())
        {
            AddNotifier(functionSet, function);
        }
    }

    // the notifier receives the events of the source, and clients can subscribe to both
    private void AddNotifier(BaseObjectState notifier, BaseObjectState source)
    {
        var context = nodeManager.SystemContext;
        notifier.EventNotifier |= EventNotifiers.SubscribeToEvents;
        source.EventNotifier |= EventNotifiers.SubscribeToEvents;
        notifier.AddNotifier(context, ReferenceTypeIds.HasNotifier, false, source);
        source.AddNotifier(context, ReferenceTypeIds.HasNotifier, true, notifier);
    }

    private BaseObjectState FindObject(ExpandedNodeId nodeId)
    {
        var id = ExpandedNodeId.ToNodeId(nodeId, nodeManager.SystemContext.NamespaceUris);
        return nodeManager.FindPredefinedNode<BaseObjectState>(id)
            ?? throw new ServiceResultException(StatusCodes.BadNodeIdUnknown);
    }
}

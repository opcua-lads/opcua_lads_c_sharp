using Opc.Ua;
using LadsObjectIds = Opc.Ua.LADS.ObjectIds;
using MachineryObjectIds = Opc.Ua.Machinery.ObjectIds;

namespace OpcUa.Lads.Foundation.Server.Helpers;

/// <summary>
/// A state of a LADS or Machinery state machine: its name, as the state machine's
/// <c>CurrentState</c> shows it, and the id of its state node in the state machine type.
/// </summary>
public sealed record LadsState(string Name, ExpandedNodeId Id)
{
    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>
/// The states of the LADS FunctionalStateMachineType, used by functional units and functions.
/// </summary>
public static class FunctionalStates
{
    public static readonly LadsState Stopped = new("Stopped", LadsObjectIds.FunctionalStateMachineType_Stopped);
    public static readonly LadsState Running = new("Running", LadsObjectIds.FunctionalStateMachineType_Running);
    public static readonly LadsState Stopping = new("Stopping", LadsObjectIds.FunctionalStateMachineType_Stopping);
    public static readonly LadsState Aborting = new("Aborting", LadsObjectIds.FunctionalStateMachineType_Aborting);
    public static readonly LadsState Aborted = new("Aborted", LadsObjectIds.FunctionalStateMachineType_Aborted);
}

/// <summary>
/// The states of the LADS CoverStateMachineType.
/// </summary>
public static class CoverStates
{
    public static readonly LadsState Opened = new("Opened", LadsObjectIds.CoverStateMachineType_Opened);
    public static readonly LadsState Closed = new("Closed", LadsObjectIds.CoverStateMachineType_Closed);
    public static readonly LadsState Locked = new("Locked", LadsObjectIds.CoverStateMachineType_Locked);
}

/// <summary>
/// The states of the LADS LADSDeviceStateMachineType.
/// </summary>
public static class DeviceStates
{
    public static readonly LadsState Initialization = new("Initialization", LadsObjectIds.LADSDeviceStateMachineType_Initialization);
    public static readonly LadsState Operate = new("Operate", LadsObjectIds.LADSDeviceStateMachineType_Operate);
    public static readonly LadsState Sleep = new("Sleep", LadsObjectIds.LADSDeviceStateMachineType_Sleep);
    public static readonly LadsState Shutdown = new("Shutdown", LadsObjectIds.LADSDeviceStateMachineType_Shutdown);
}

/// <summary>
/// The states of the Machinery MachineryItemState_StateMachineType.
/// </summary>
public static class MachineryItemStates
{
    public static readonly LadsState NotAvailable = new("NotAvailable", MachineryObjectIds.MachineryItemState_StateMachineType_NotAvailable);
    public static readonly LadsState OutOfService = new("OutOfService", MachineryObjectIds.MachineryItemState_StateMachineType_OutOfService);
    public static readonly LadsState NotExecuting = new("NotExecuting", MachineryObjectIds.MachineryItemState_StateMachineType_NotExecuting);
    public static readonly LadsState Executing = new("Executing", MachineryObjectIds.MachineryItemState_StateMachineType_Executing);
}

/// <summary>
/// The states of the Machinery MachineryOperationModeStateMachineType.
/// </summary>
public static class MachineryOperationModes
{
    public static readonly LadsState None = new("None", MachineryObjectIds.MachineryOperationModeStateMachineType_None);
    public static readonly LadsState Processing = new("Processing", MachineryObjectIds.MachineryOperationModeStateMachineType_Processing);
    public static readonly LadsState Maintenance = new("Maintenance", MachineryObjectIds.MachineryOperationModeStateMachineType_Maintenance);
    public static readonly LadsState Setup = new("Setup", MachineryObjectIds.MachineryOperationModeStateMachineType_Setup);
}

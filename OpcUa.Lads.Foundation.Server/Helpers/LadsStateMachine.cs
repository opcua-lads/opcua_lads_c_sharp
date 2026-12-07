using Opc.Ua;
using Opc.Ua.Server.Fluent;

namespace OpcUa.Lads.Foundation.Server.Helpers;

/// <summary>
/// Keeps the current state of a LADS or Machinery state machine and publishes it to OPC UA.
/// </summary>
/// <remarks>
/// This is the C# counterpart of the workshop's <c>promoteToFiniteStateMachine</c>. The
/// OPC Foundation classes for the LADS and Machinery state machines describe their nodes,
/// not their states and transitions, so this class publishes the current state itself: its
/// name in the <c>CurrentState</c> variable and its state node in <c>CurrentState/Id</c>.
/// The state machine nodes run on several threads at the same time, so a lock guards the state.
/// </remarks>
/// <param name="initialState">The state the state machine starts in.</param>
public sealed class LadsStateMachine(LadsState initialState)
{
    private readonly Lock _lock = new();

    // null until the state machine publishes its first state
    private LadsState? _state;
    private IValueUpdater<LocalizedText>? _currentStateName;
    private IValueUpdater<NodeId>? _currentStateId;
    private NamespaceTable? _namespaceUris;

    /// <summary>
    /// Raised when the state machine has changed its state, with the new state. Like
    /// node-opcua's <c>value_changed</c>, it is raised for the first state and then only when
    /// the state changes.
    /// </summary>
    public event Action<LadsState>? StateChanged;

    /// <summary>
    /// The current state.
    /// </summary>
    public LadsState State
    {
        get
        {
            lock (_lock)
            {
                return _state ?? initialState;
            }
        }
    }

    /// <summary>
    /// Connects the state machine to its <c>CurrentState</c> variable, while the server builds
    /// its address space.
    /// </summary>
    /// <param name="currentState">The <c>CurrentState</c> variable of the state machine node.</param>
    public void Bind(IVariableBuilder<LocalizedText> currentState)
    {
        _namespaceUris = currentState.Builder.Context.NamespaceUris;
        currentState.Bind(out _currentStateName);
        currentState.Variable<NodeId>(new QualifiedName("Id")).Bind(out _currentStateId);
    }

    /// <summary>
    /// Changes to <paramref name="state"/>, whatever the current state is (like node-opcua's <c>setState</c>).
    /// </summary>
    public void SetState(LadsState state)
    {
        bool changed;
        lock (_lock)
        {
            changed = _state != state;
            _state = state;
        }
        Publish(state, changed);
    }

    /// <summary>
    /// Changes to <paramref name="state"/> when the state machine is in one of the
    /// <paramref name="allowedStates"/>. A state machine only allows the transitions of its
    /// type, such as Stopped to Running. Otherwise, it throws <c>BadInvalidState</c>, which an
    /// OPC UA method returns to its caller.
    /// </summary>
    public void ChangeState(LadsState state, params LadsState[] allowedStates)
    {
        bool changed;
        lock (_lock)
        {
            if (!allowedStates.Contains(_state ?? initialState))
            {
                throw new ServiceResultException(StatusCodes.BadInvalidState);
            }
            changed = _state != state;
            _state = state;
        }
        Publish(state, changed);
    }

    // publish the state to OPC UA readers and subscribers, then tell the application
    private void Publish(LadsState state, bool changed)
    {
        _currentStateName?.SetValue(new LocalizedText(state.Name));
        if (_namespaceUris is not null)
        {
            _currentStateId?.SetValue(ExpandedNodeId.ToNodeId(state.Id, _namespaceUris));
        }
        if (changed)
        {
            StateChanged?.Invoke(state);
        }
    }
}

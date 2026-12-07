using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Opc.Ua;
using Opc.Ua.LADS;
using Opc.Ua.Server.Fluent;
using Serilog;

namespace OpcUa.Lads.Foundation.Server.Steps;

//---------------------------------------------------------------
// Step 8: generate OPC UA events on selected state changes (use case: Audit trails)
//---------------------------------------------------------------
internal sealed class Step08Events(LuminescenceReaderNodeManager nodeManager, 
    LuminescenceReaderSimulation device, Step07StateMachine stateMachine) : IWorkshopStep
{
    // messages of the events to raise on the temperature controller
    private readonly Channel<string> _events = Channel.CreateUnbounded<string>();

    private string _temperatureControllerName = "TemperatureController";

    public int Number => 8;

    public void Configure(ILuminescenceReaderNodeManagerBuilder builder)
    {
        _temperatureControllerName = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
            .FunctionSet.TemperatureController.Node.DisplayName.Text ?? _temperatureControllerName;

        // The temperature controller becomes an event source: the server reports every event
        // the function below returns. Like history, events are a server-wide service, so the
        // registration waits until the server is ready.
        nodeManager.ConfigureWhenServerIsReady(builder, readyBuilder =>
        {
            readyBuilder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
                .FunctionSet.TemperatureController.Builder
                .Publish<AnalogControlFunctionState, BaseEventState>(
                    (notifier, _, cancellationToken) => CreateEventsAsync(notifier, cancellationToken),
                    new EventPublishOptions
                    {
                        // run even when no client listens, so no old events pile up for the next one
                        AlwaysOn = true,
                        // let clients receive the events through the Server object, as UaExpert does
                        RegisterAsRootNotifier = true,
                    });
        });
    }

    public void Run()
    {
        // raise event whenever the state of the temperature-controller state machine has changed
        stateMachine.StateChanged += state =>
        {
            RaiseEvent($"{_temperatureControllerName} state changed to \"{state}\".");
            Log.Information("Step 8: raised state-changed event");
        };

        // raise event whenever the target-value of the temperature-controller has changed
        device.TargetTemperatureChanged += value =>
        {
            RaiseEvent($"{_temperatureControllerName} value changed to \"{value}\".");
            Log.Information("Step 8: raised value-changed event");
        };

        Log.Information("Step 8: raising events on temperature controller state and value changes");
    }

    private void RaiseEvent(string message)
    {
        _events.Writer.TryWrite(message);
    }

    // Turn the messages into events. We use the most basic OPC UA event type, BaseEventType
    // (there are many more & you can define your own event types). The server fills in the
    // event id, source, time and severity.
    private async IAsyncEnumerable<BaseEventState> CreateEventsAsync(AnalogControlFunctionState notifier,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (await WaitForMessagesAsync(cancellationToken))
        {
            while (_events.Reader.TryRead(out var message))
            {
                var baseEvent = new BaseEventState(notifier);
                baseEvent.Message = PropertyState<LocalizedText>.With<VariantBuilder>(baseEvent, new LocalizedText(message));
                yield return baseEvent;
            }
        }
    }

    // Waits for the next messages. Returns false when the server stops the events (at shutdown):
    // the channel reports this by throwing, which ends the events normally here.
    private async Task<bool> WaitForMessagesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await _events.Reader.WaitToReadAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}

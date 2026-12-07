using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Opc.Ua;
using Opc.Ua.LADS;
using Opc.Ua.Server.Fluent;
using Serilog;

namespace OpcUa.Lads.Foundation.Server;

public partial class LuminescenceReaderNodeManager
{
    //---------------------------------------------------------------
    // Step 8: generate OPC UA events on selected state changes (use case: Audit trails)
    //---------------------------------------------------------------
    // messages of the events to raise on the temperature controller
    private readonly Channel<string> _temperatureControllerEvents = Channel.CreateUnbounded<string>();

    private string _temperatureControllerName = "TemperatureController";

    private void ConfigureStep08(ILuminescenceReaderNodeManagerBuilder builder)
    {
        _temperatureControllerName = builder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
            .FunctionSet.TemperatureController.Node.DisplayName.Text ?? _temperatureControllerName;

        // The temperature controller becomes an event source: the server reports every event
        // the function below returns. Like history, events are a server-wide service, so the
        // registration waits until the server is ready.
        DeferPublishedAuthoringUntilReady(builder, (published, _) =>
        {
            var typedBuilder = new LuminescenceReaderNodeManagerTypedBuilder(published);
            typedBuilder.LuminescenceReaderDevice.FunctionalUnitSet.LuminescenceReaderUnit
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
            return default;
        });
    }

    private void RunStep08()
    {
        // raise event whenever the state of the temperature-controller state machine has changed
        TemperatureControllerStateChanged += state =>
        {
            RaiseTemperatureControllerEvent($"{_temperatureControllerName} state changed to \"{state}\".");
            Log.Information("Step 8: raised state-changed event");
        };

        // raise event whenever the target-value of the temperature-controller has changed
        TargetTemperatureChanged += value =>
        {
            RaiseTemperatureControllerEvent($"{_temperatureControllerName} value changed to \"{value}\".");
            Log.Information("Step 8: raised value-changed event");
        };
    }

    private void RaiseTemperatureControllerEvent(string message)
    {
        _temperatureControllerEvents.Writer.TryWrite(message);
    }

    // Turn the messages into events. We use the most basic OPC UA event type, BaseEventType
    // (there are many more & you can define your own event types). The server fills in the
    // event id, source, time and severity.
    private async IAsyncEnumerable<BaseEventState> CreateEventsAsync(AnalogControlFunctionState notifier,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var message in _temperatureControllerEvents.Reader.ReadAllAsync(cancellationToken))
        {
            var baseEvent = new BaseEventState(notifier);
            baseEvent.Message = PropertyState<LocalizedText>.With<VariantBuilder>(baseEvent, new LocalizedText(message));
            yield return baseEvent;
        }
    }
}

using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Opc.Ua;
using Opc.Ua.Server.Fluent;

namespace OpcUa.Lads.Foundation.Server.Helpers;

/// <summary>
/// Raises OPC UA events with a message on one node, like node-opcua's <c>raiseEvent</c>.
/// </summary>
/// <remarks>
/// The events use the most basic OPC UA event type, BaseEventType (there are many more and you
/// can define your own event types). The server fills in the event id, source, time and severity.
/// </remarks>
public sealed class EventPublisher
{
    // messages of the events to raise
    private readonly Channel<string> _messages = Channel.CreateUnbounded<string>();

    /// <summary>
    /// Makes <paramref name="notifier"/> the source of the events. Events are a server-wide
    /// service, so call this once the server is ready (see <c>ConfigureWhenServerIsReady</c>).
    /// </summary>
    /// <param name="notifier">The node that raises the events.</param>
    /// <param name="registerAsRootNotifier">Whether clients receive the events through the
    /// Server object (as UaExpert does), and not only through the node itself.</param>
    public void PublishOn<TNotifier>(INodeBuilder<TNotifier> notifier, bool registerAsRootNotifier = true)
        where TNotifier : BaseObjectState
    {
        notifier.Publish<TNotifier, BaseEventState>(
            (node, _, cancellationToken) => CreateEventsAsync(node, cancellationToken),
            new EventPublishOptions
            {
                // run even when no client listens, so no old events pile up for the next one
                AlwaysOn = true,
                RegisterAsRootNotifier = registerAsRootNotifier,
            });
    }

    /// <summary>
    /// Raises an event with <paramref name="message"/>.
    /// </summary>
    public void Raise(string message)
    {
        _messages.Writer.TryWrite(message);
    }

    // turn the messages into events
    private async IAsyncEnumerable<BaseEventState> CreateEventsAsync(BaseObjectState notifier,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (await WaitForMessagesAsync(cancellationToken))
        {
            while (_messages.Reader.TryRead(out var message))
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
            return await _messages.Reader.WaitToReadAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}

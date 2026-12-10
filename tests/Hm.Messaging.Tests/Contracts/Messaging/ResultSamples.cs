namespace Hm.Messaging.Tests.Contracts.Messaging;

internal static class ResultSamples
{
    internal static (MessageRequest Request, ProviderInfo Provider) Context()
    {
        var channel = ChannelId.Create("com.example.channels.alpha");
        return (MessageRequest.Create(new Payload(channel)),
            new ProviderInfo(ProviderId.Create(), ChannelId.Create(channel.Value), TransportId.Create("primary")));
    }

    internal static MessageResult ForProvider(MessageStatus status, MessageRequest request, ProviderInfo provider, IEnumerable<MessageError> errors)
    {
        return status switch
        {
            MessageStatus.Accepted => MessageResult.Accepted(request, provider),
            MessageStatus.ValidationFailed => MessageResult.ValidationFailed(request, provider, errors),
            MessageStatus.SendFailed => MessageResult.SendFailed(request, provider, errors),
            MessageStatus.UnexpectedFailure => MessageResult.UnexpectedFailure(request, provider, errors),
            MessageStatus.NotAttempted => throw new ArgumentOutOfRangeException(nameof(status)),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
    }

    internal static MessageResult Outcome(MessageStatus status)
    {
        (MessageRequest request, ProviderInfo provider) = Context();
        return status == MessageStatus.NotAttempted
            ? MessageResult.NotAttempted(request, [new MessageError(CoreErrorCodeCatalog.ChannelNotRegistered, "The channel has no providers.")])
            : ForProvider(status, request, provider, [Error()]);
    }

    internal static MessageError Error()
    {
        var cause = new InvalidOperationException("Controlled cause.");
        var captured = new MessagingException(CoreErrorCodeCatalog.UnexpectedFailure, "Controlled failure.", cause);
        return new MessageError(captured.Code, captured.Message, exception: captured);
    }

    internal sealed class Payload : IMessagePayload
    {
        internal Payload(ChannelId channelId) { ChannelId = channelId; }

        public ChannelId ChannelId { get; }
    }
}

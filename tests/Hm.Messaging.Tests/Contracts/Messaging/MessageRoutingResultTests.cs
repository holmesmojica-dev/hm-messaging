using Hm.Messaging.Tests.Contracts.Errors;
using Xunit;

namespace Hm.Messaging.Tests.Contracts.Messaging;

public sealed class MessageRoutingResultTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    public void ApprovedRoutingMatrixPreservesOnlyTheSpecifiedRequestedIdentifiers(int code, int addressing)
    {
        MessageRequest request = Request(addressing);
        var error = new MessageError(Code(code), "Routing failed without attempting a send.");

        var result = MessageResult.NotAttempted(request, [error]);

        Assert.Equal(MessageStatus.NotAttempted, result.Status);
        Assert.Equal(request.RequestId, result.RequestId);
        Assert.Same(request.Payload.ChannelId, result.ChannelId);
        Assert.Same(request.ProviderId, result.ProviderId);
        Assert.Same(request.TransportId, result.TransportId);
        Assert.Same(error, Assert.Single(result.Errors));
        Assert.False(error.IsTransient);
    }

    [Fact]
    public void ChannelMismatchNeverCopiesAnIncompatibleProvidersTransportOrChannel()
    {
        MessageRequest request = Request(1);
        var error = new MessageError(CoreErrorCodeCatalog.ChannelMismatch, "The requested provider has an incompatible channel.");

        var result = MessageResult.NotAttempted(request, [error]);

        Assert.Same(request.ProviderId, result.ProviderId);
        Assert.Same(request.Payload.ChannelId, result.ChannelId);
        Assert.Null(result.TransportId);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 2)]
    [InlineData(2, 0)]
    [InlineData(2, 2)]
    [InlineData(3, 0)]
    [InlineData(3, 1)]
    public void RoutingErrorsCannotInventUnavailableRequestedIdentifiers(int code, int addressing)
    {
        MessageRequest request = Request(addressing);

        ArgumentException exception = Assert.Throws<ArgumentException>(() =>
            MessageResult.NotAttempted(request, [new MessageError(Code(code), "The requested identity is unavailable.")]));

        Assert.Equal("errors", exception.ParamName);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    public void EveryRoutingFailureMustBeNonTransient(int code, int addressing)
    {
        var transient = new MessageError(Code(code), "Routing failed.", true);

        ArgumentException exception = Assert.Throws<ArgumentException>(() => MessageResult.NotAttempted(Request(addressing), [transient]));

        Assert.Equal("errors", exception.ParamName);
    }

    [Fact]
    public void NonRoutingCoreCodesAndLookalikeExternalCodesAreRejected()
    {
        MessageRequest request = Request(1);
        ErrorCode[] unsupported = [CoreErrorCodeCatalog.NullRequest, CoreErrorCodeCatalog.UnexpectedFailure,
            TestErrorCodeCatalog.Define(CoreErrorCodeCatalog.ProviderNotFound.Value)];

        foreach (ErrorCode code in unsupported)
        {
            _ = Assert.Throws<ArgumentException>(() => MessageResult.NotAttempted(request, [new MessageError(code, "Unsupported routing code.")]));
        }
    }

    [Fact]
    public void RoutingResultsRequireARequestAndANonemptySequenceWithoutNullElements()
    {
        MessageRequest request = Request(0);
        var error = new MessageError(CoreErrorCodeCatalog.ChannelNotRegistered, "No providers are registered.");

        Assert.Equal("request", Assert.Throws<ArgumentNullException>(() => MessageResult.NotAttempted(null!, [error])).ParamName);
        Assert.Equal("errors", Assert.Throws<ArgumentNullException>(() => MessageResult.NotAttempted(request, null!)).ParamName);
        Assert.Equal("errors", Assert.Throws<ArgumentException>(() => MessageResult.NotAttempted(request, [])).ParamName);
        Assert.Equal("errors", Assert.Throws<ArgumentException>(() => MessageResult.NotAttempted(request, [error, null!])).ParamName);
    }

    [Fact]
    public void CompatibleRoutingErrorsHaveTheSameMetadataRegardlessOfErrorOrder()
    {
        MessageRequest request = Request(2);
        var first = new MessageError(CoreErrorCodeCatalog.ChannelNotRegistered, "The channel is not registered.");
        var second = new MessageError(CoreErrorCodeCatalog.TransportNotFound, "The requested transport has no providers.");
        var source = new List<MessageError> { first, second, first };

        var forward = MessageResult.NotAttempted(request, source);
        var reverse = MessageResult.NotAttempted(request, source.AsEnumerable().Reverse());
        source.Clear();
        IList<MessageError> errors = Assert.IsType<IList<MessageError>>(forward.Errors, exactMatch: false);

        Assert.Same(request.TransportId, forward.TransportId);
        Assert.Same(forward.TransportId, reverse.TransportId);
        Assert.Null(forward.ProviderId);
        Assert.Null(reverse.ProviderId);
        Assert.Collection(forward.Errors, error => Assert.Same(first, error), error => Assert.Same(second, error), error => Assert.Same(first, error));
        _ = Assert.Throws<NotSupportedException>(errors.Clear);
        _ = Assert.Throws<NotSupportedException>(() => errors[0] = second);
    }

    [Fact]
    public void IncompatibleRoutingErrorsCannotShareOneResultInEitherOrder()
    {
        MessageRequest request = Request(1);
        var first = new MessageError(CoreErrorCodeCatalog.ProviderNotFound, "The requested provider is not registered.");
        var second = new MessageError(CoreErrorCodeCatalog.ChannelNotRegistered, "The channel is not registered.");

        _ = Assert.Throws<ArgumentException>(() => MessageResult.NotAttempted(request, [first, second]));
        _ = Assert.Throws<ArgumentException>(() => MessageResult.NotAttempted(request, [second, first]));
    }

    private static ErrorCode Code(int code)
    {
        return code switch
        {
            0 => CoreErrorCodeCatalog.ProviderNotFound,
            1 => CoreErrorCodeCatalog.ChannelNotRegistered,
            2 => CoreErrorCodeCatalog.ChannelMismatch,
            3 => CoreErrorCodeCatalog.TransportNotFound,
            _ => throw new ArgumentOutOfRangeException(nameof(code))
        };
    }

    private static MessageRequest Request(int addressing)
    {
        (MessageRequest channelRequest, _) = ResultSamples.Context();
        return addressing switch
        {
            0 => channelRequest,
            1 => MessageRequest.Create(channelRequest.Payload, ProviderId.Create()),
            2 => MessageRequest.Create(channelRequest.Payload, TransportId.Create("requested")),
            _ => throw new ArgumentOutOfRangeException(nameof(addressing))
        };
    }
}

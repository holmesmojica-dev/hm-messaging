using Xunit;

namespace Hm.Messaging.Tests.Contracts.Messaging;

public sealed class MessageResultTests
{
    [Theory]
    [InlineData(MessageStatus.Accepted)]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void ChannelOnlyRequestsPreserveRequestIdentityPayloadChannelAndSelectedIdentifiers(MessageStatus status)
    {
        (MessageRequest request, ProviderInfo provider) = ResultSamples.Context();
        MessageError error = ResultSamples.Error();

        MessageResult result = ResultSamples.ForProvider(status, request, provider, [error]);

        Assert.Equal(status, result.Status);
        Assert.Equal(request.RequestId, result.RequestId);
        Assert.Same(request.Payload.ChannelId, result.ChannelId);
        Assert.Same(provider.ProviderId, result.ProviderId);
        Assert.Same(provider.TransportId, result.TransportId);
        if (status == MessageStatus.Accepted) { Assert.Empty(result.Errors); }
        else { Assert.Same(error, Assert.Single(result.Errors)); }
    }

    [Theory]
    [InlineData(MessageStatus.Accepted)]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void ExplicitProviderAddressingAcceptsTheRequestedProvider(MessageStatus status)
    {
        (MessageRequest channelRequest, ProviderInfo provider) = ResultSamples.Context();
        var request = MessageRequest.Create(channelRequest.Payload, provider.ProviderId);

        MessageResult result = ResultSamples.ForProvider(status, request, provider, [ResultSamples.Error()]);

        Assert.Equal(status, result.Status);
        Assert.Equal(request.RequestId, result.RequestId);
        Assert.Same(provider.ProviderId, result.ProviderId);
        Assert.Same(provider.TransportId, result.TransportId);
    }

    [Theory]
    [InlineData(MessageStatus.Accepted)]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void ExplicitProviderAddressingRejectsADifferentProviderDespiteMatchingChannelAndTransport(MessageStatus status)
    {
        (MessageRequest channelRequest, ProviderInfo provider) = ResultSamples.Context();
        var request = MessageRequest.Create(channelRequest.Payload, ProviderId.Create());

        ArgumentException exception = Assert.Throws<ArgumentException>(() =>
            ResultSamples.ForProvider(status, request, provider, [ResultSamples.Error()]));

        Assert.Equal("provider", exception.ParamName);
    }

    [Theory]
    [InlineData(MessageStatus.Accepted)]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void ExplicitTransportAddressingAcceptsEqualValuesFromIndependentIdentifierInstances(MessageStatus status)
    {
        (MessageRequest channelRequest, ProviderInfo provider) = ResultSamples.Context();
        var requestedTransport = TransportId.Create(provider.TransportId.Value);
        var request = MessageRequest.Create(channelRequest.Payload, requestedTransport);

        MessageResult result = ResultSamples.ForProvider(status, request, provider, [ResultSamples.Error()]);

        Assert.NotSame(requestedTransport, provider.TransportId);
        Assert.Equal(status, result.Status);
        Assert.Equal(request.RequestId, result.RequestId);
        Assert.Same(provider.ProviderId, result.ProviderId);
        Assert.Same(provider.TransportId, result.TransportId);
    }

    [Theory]
    [InlineData(MessageStatus.Accepted)]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void ExplicitTransportAddressingRejectsDifferentOrDifferentlyCasedValues(MessageStatus status)
    {
        (MessageRequest channelRequest, ProviderInfo provider) = ResultSamples.Context();
        string[] incompatibleValues = ["secondary", "PRIMARY"];
        foreach (string value in incompatibleValues)
        {
            var request = MessageRequest.Create(channelRequest.Payload, TransportId.Create(value));

            ArgumentException exception = Assert.Throws<ArgumentException>(() =>
                ResultSamples.ForProvider(status, request, provider, [ResultSamples.Error()]));

            Assert.Equal("provider", exception.ParamName);
        }
    }

    [Theory]
    [InlineData(MessageStatus.Accepted)]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void ProviderOutcomesRejectANullRequest(MessageStatus status)
    {
        (_, ProviderInfo provider) = ResultSamples.Context();

        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() =>
            ResultSamples.ForProvider(status, null!, provider, [ResultSamples.Error()]));

        Assert.Equal("request", exception.ParamName);
    }

    [Theory]
    [InlineData(MessageStatus.Accepted)]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void ProviderOutcomesRequireSelectedProviderMetadata(MessageStatus status)
    {
        (MessageRequest request, _) = ResultSamples.Context();

        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() =>
            ResultSamples.ForProvider(status, request, null!, [ResultSamples.Error()]));

        Assert.Equal("provider", exception.ParamName);
    }

    [Theory]
    [InlineData(MessageStatus.Accepted)]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void AnIncompatibleProviderCannotProduceAProviderOperationResult(MessageStatus status)
    {
        (MessageRequest request, _) = ResultSamples.Context();
        var incompatible = new ProviderInfo(ProviderId.Create(), ChannelId.Create("com.example.channels.beta"), TransportId.Create("other"));

        ArgumentException exception = Assert.Throws<ArgumentException>(() =>
            ResultSamples.ForProvider(status, request, incompatible, [ResultSamples.Error()]));

        Assert.Equal("provider", exception.ParamName);
    }

    [Theory]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void FailureFactoriesRejectNullEmptyAndNullElementSequences(MessageStatus status)
    {
        (MessageRequest request, ProviderInfo provider) = ResultSamples.Context();

        ArgumentNullException missing = Assert.Throws<ArgumentNullException>(() => ResultSamples.ForProvider(status, request, provider, null!));
        ArgumentException empty = Assert.Throws<ArgumentException>(() => ResultSamples.ForProvider(status, request, provider, []));
        ArgumentException element = Assert.Throws<ArgumentException>(() => ResultSamples.ForProvider(status, request, provider, [ResultSamples.Error(), null!]));

        Assert.Equal("errors", missing.ParamName);
        Assert.Equal("errors", empty.ParamName);
        Assert.Equal("errors", element.ParamName);
    }

    [Theory]
    [InlineData(MessageStatus.Accepted)]
    [InlineData(MessageStatus.ValidationFailed)]
    [InlineData(MessageStatus.SendFailed)]
    [InlineData(MessageStatus.UnexpectedFailure)]
    public void ErrorCollectionsAreUnmodifiableForEveryProviderStatus(MessageStatus status)
    {
        (MessageRequest request, ProviderInfo provider) = ResultSamples.Context();
        MessageResult result = ResultSamples.ForProvider(status, request, provider, [ResultSamples.Error()]);
        IList<MessageError> list = Assert.IsType<IList<MessageError>>(result.Errors, exactMatch: false);

        _ = Assert.Throws<NotSupportedException>(() => list.Add(ResultSamples.Error()));
        _ = Assert.Throws<NotSupportedException>(list.Clear);
        if (list.Count != 0) { _ = Assert.Throws<NotSupportedException>(() => list[0] = ResultSamples.Error()); }
    }

    [Fact]
    public void FailureSnapshotsPreserveOrderRepetitionsAndOriginalExceptions()
    {
        (MessageRequest request, ProviderInfo provider) = ResultSamples.Context();
        MessageError first = ResultSamples.Error();
        var second = new MessageError(CoreErrorCodeCatalog.UnexpectedFailure, "Another problem.", true, "Content");
        var source = new List<MessageError> { first, second, first };

        var result = MessageResult.UnexpectedFailure(request, provider, source);
        source.Clear();

        Assert.Collection(result.Errors, error => Assert.Same(first, error), error => Assert.Same(second, error), error => Assert.Same(first, error));
        Assert.Same(first.Exception, result.Errors[0].Exception);
        Assert.True(result.Errors[1].IsTransient);
        Assert.Equal("Content", result.Errors[1].AffectedElement);
    }

    [Fact]
    public void ASourceArrayCannotChangeARecordedFailure()
    {
        (MessageRequest request, ProviderInfo provider) = ResultSamples.Context();
        MessageError original = ResultSamples.Error();
        MessageError[] source = [original];
        var result = MessageResult.SendFailed(request, provider, source);

        source[0] = ResultSamples.Error();

        Assert.Same(original, Assert.Single(result.Errors));
    }

    [Fact]
    public void ReusingARequestPreservesItsIdentityAcrossIndependentOutcomes()
    {
        (MessageRequest request, ProviderInfo provider) = ResultSamples.Context();
        var first = MessageResult.Accepted(request, provider);
        var second = MessageResult.Accepted(request, provider);

        Assert.NotSame(first, second);
        Assert.Equal(request.RequestId, first.RequestId);
        Assert.Equal(first.RequestId, second.RequestId);
    }

    [Fact]
    public void FailureEnumeratesItsInputOnceAndPreservesEnumeratorExceptions()
    {
        (MessageRequest request, ProviderInfo provider) = ResultSamples.Context();
        int enumerations = 0;
        IEnumerable<MessageError> Once()
        {
            yield return ++enumerations != 1 ? throw new InvalidOperationException("Sequence was replayed.") : ResultSamples.Error();
        }
        var result = MessageResult.SendFailed(request, provider, Once());
        var original = new InvalidOperationException("Enumeration failed.");
        IEnumerable<MessageError> Broken()
        {
            yield return ResultSamples.Error();
            throw original;
        }

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => MessageResult.SendFailed(request, provider, Broken()));

        _ = Assert.Single(result.Errors);
        Assert.Equal(1, enumerations);
        Assert.Same(original, exception);
    }

    [Fact]
    public void ARequestWhosePayloadViolatesItsChannelContractIsRejected()
    {
        (MessageRequest valid, ProviderInfo provider) = ResultSamples.Context();
        var payload = new BrokenPayload { ChannelId = valid.Payload.ChannelId };
        var request = MessageRequest.Create(payload);
        payload.ChannelId = null!;

        ArgumentException exception = Assert.Throws<ArgumentException>(() => MessageResult.Accepted(request, provider));

        Assert.Equal("request", exception.ParamName);
    }

    private sealed class BrokenPayload : IMessagePayload
    {
        public required ChannelId ChannelId { get; set; }
    }
}

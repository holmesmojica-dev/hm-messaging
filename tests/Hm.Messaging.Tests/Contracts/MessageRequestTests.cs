using Xunit;

namespace Hm.Messaging.Tests.Contracts;

public sealed class MessageRequestTests
{
    [Fact]
    public void ChannelAddressingLeavesBothSelectionsAbsent()
    {
        IMessagePayload payload = CreatePayload();

        var request = MessageRequest.Create(payload);

        Assert.Same(payload, request.Payload);
        Assert.Null(request.ProviderId);
        Assert.Null(request.TransportId);
    }

    [Fact]
    public void ProviderAddressingPreservesProviderAndExcludesTransport()
    {
        IMessagePayload payload = CreatePayload();
        var provider = ProviderId.Create();

        var request = MessageRequest.Create(payload, provider);

        Assert.Same(payload, request.Payload);
        Assert.Same(provider, request.ProviderId);
        Assert.Null(request.TransportId);
    }

    [Fact]
    public void TransportAddressingPreservesTransportAndExcludesProvider()
    {
        IMessagePayload payload = CreatePayload();
        var transport = TransportId.Create("dev.hm.messaging.email.smtp");

        var request = MessageRequest.Create(payload, transport);

        Assert.Same(payload, request.Payload);
        Assert.Same(transport, request.TransportId);
        Assert.Null(request.ProviderId);
    }

    [Theory]
    [InlineData("channel")]
    [InlineData("provider")]
    [InlineData("transport")]
    public void EveryAddressingModeRejectsNullPayload(string mode)
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => CreateRequest(mode, null!));

        Assert.Equal("payload", exception.ParamName);
    }

    [Theory]
    [InlineData("channel")]
    [InlineData("provider")]
    [InlineData("transport")]
    public void EveryAddressingModeRejectsPayloadWithNullChannel(string mode)
    {
        IMessagePayload payload = new TestPayload(null!);

        ArgumentException exception = Assert.Throws<ArgumentException>(() => CreateRequest(mode, payload));

        Assert.Equal("payload", exception.ParamName);
    }

    [Fact]
    public void ProviderAddressingRejectsTypedNullProvider()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() =>
            MessageRequest.Create(CreatePayload(), (ProviderId)null!));

        Assert.Equal("providerId", exception.ParamName);
    }

    [Fact]
    public void TransportAddressingRejectsTypedNullTransport()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() =>
            MessageRequest.Create(CreatePayload(), (TransportId)null!));

        Assert.Equal("transportId", exception.ParamName);
    }

    [Theory]
    [InlineData("channel")]
    [InlineData("provider")]
    [InlineData("transport")]
    public void EveryAddressingModeGeneratesNonemptyRequestIdentity(string mode)
    {
        MessageRequest request = CreateRequest(mode, CreatePayload());

        Assert.NotEqual(Guid.Empty, request.RequestId);
    }

    [Fact]
    public void IndependentRequestsHaveDistinctIdentitiesEvenWhenSharingPayload()
    {
        IMessagePayload payload = CreatePayload();
        var first = MessageRequest.Create(payload);
        var second = MessageRequest.Create(payload);

        Assert.NotEqual(first.RequestId, second.RequestId);
    }

    [Fact]
    public void ReusingRequestPreservesItsIdentity()
    {
        var request = MessageRequest.Create(CreatePayload());
        Guid originalIdentity = request.RequestId;
        MessageRequest[] uses = [request, request];

        Assert.All(uses, use => Assert.Equal(originalIdentity, use.RequestId));
    }

    [Fact]
    public void PayloadCanBeReusedAcrossAllAddressingModes()
    {
        IMessagePayload payload = CreatePayload();
        MessageRequest[] requests = [
            MessageRequest.Create(payload),
            MessageRequest.Create(payload, ProviderId.Create()),
            MessageRequest.Create(payload, TransportId.Create("dev.hm.messaging.email.sendgrid"))];

        Assert.All(requests, request => Assert.Same(payload, request.Payload));
        Assert.All(requests, request => Assert.Equal(ChannelId.Create("dev.hm.messaging.email"), request.Payload.ChannelId));
    }

    [Fact]
    public void ConstructionDoesNotInferChannelFromTransportName()
    {
        IMessagePayload payload = CreatePayload();
        var transport = TransportId.Create("org.example.unrelated.transport");

        var request = MessageRequest.Create(payload, transport);

        Assert.Same(payload.ChannelId, request.Payload.ChannelId);
        Assert.Same(transport, request.TransportId);
    }

    private static MessageRequest CreateRequest(string mode, IMessagePayload payload)
    {
        return mode switch
        {
            "channel" => MessageRequest.Create(payload),
            "provider" => MessageRequest.Create(payload, ProviderId.Create()),
            "transport" => MessageRequest.Create(payload, TransportId.Create("dev.hm.messaging.email.smtp")),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
    }

    private static TestPayload CreatePayload()
    {
        return new(ChannelId.Create("dev.hm.messaging.email"));
    }

    private sealed record TestPayload(ChannelId ChannelId) : IMessagePayload;
}

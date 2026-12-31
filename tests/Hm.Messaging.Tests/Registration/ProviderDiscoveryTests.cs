using Xunit;

namespace Hm.Messaging.Tests.Registration;

public sealed class ProviderDiscoveryTests
{
    [Fact]
    public void QueriesUseExactIdentifiersAndPreserveOrderIncludingTransportsAcrossChannels()
    {
        var alpha = ChannelId.Create("com.example.alpha");
        var beta = ChannelId.Create("com.example.beta");
        var primary = TransportId.Create("primary");
        ProviderInfo[] descriptors = [
            new(ProviderId.Create(), alpha, primary),
            new(ProviderId.Create(), beta, primary),
            new(ProviderId.Create(), alpha, TransportId.Create("secondary"))];
        var messaging = new MetadataMessaging(descriptors);

        Assert.Same(descriptors[1], messaging.GetProvider(ProviderId.Create(descriptors[1].ProviderId.Value)));
        Assert.Null(messaging.GetProvider(ProviderId.Create()));
        Assert.Equal([descriptors[0], descriptors[2]], messaging.GetProviders(ChannelId.Create(alpha.Value)));
        Assert.Equal([descriptors[0], descriptors[1]], messaging.GetProviders(TransportId.Create(primary.Value)));
        Assert.Empty(messaging.GetProviders(ChannelId.Create("com.example.Alpha")));
        Assert.Empty(messaging.GetProviders(TransportId.Create("Primary")));
        Assert.Equal(6, messaging.Queries);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CollectionQueriesReturnImmutableSnapshotsWithoutCaching(bool match)
    {
        var channel = ChannelId.Create("com.example.alpha");
        var transport = TransportId.Create("primary");
        ProviderInfo[] data = match ? [new(ProviderId.Create(), channel, transport)] : [];
        var messaging = new MetadataMessaging(data);
        IReadOnlyList<ProviderInfo> byChannel = messaging.GetProviders(channel);
        IReadOnlyList<ProviderInfo> byTransport = messaging.GetProviders(transport);
        _ = Assert.Throws<NotSupportedException>(() => ((IList<ProviderInfo>)byChannel).Clear());
        _ = Assert.Throws<NotSupportedException>(() => ((IList<ProviderInfo>)byTransport).Clear());
        if (match)
        {
            ProviderInfo retained = data[0];
            data[0] = new ProviderInfo(ProviderId.Create(), channel, transport);
            Assert.Same(retained, Assert.Single(byChannel));
            Assert.Same(retained, Assert.Single(byTransport));
            Assert.Same(data[0], Assert.Single(messaging.GetProviders(channel)));
        }
        else { Assert.Empty(byChannel); Assert.Empty(byTransport); }
    }

    [Fact]
    public void AllQueriesValidateRequiredArgumentsBeforeAccessingDiscovery()
    {
        var messaging = new MetadataMessaging([]);
        Assert.Equal("messaging", Assert.Throws<ArgumentNullException>(() => MessagingDiscoveryExtensions.GetProvider(null!, ProviderId.Create())).ParamName);
        Assert.Equal("messaging", Assert.Throws<ArgumentNullException>(() => MessagingDiscoveryExtensions.GetProviders(null!, ChannelId.Create("channel"))).ParamName);
        Assert.Equal("messaging", Assert.Throws<ArgumentNullException>(() => MessagingDiscoveryExtensions.GetProviders(null!, TransportId.Create("transport"))).ParamName);
        Assert.Equal("providerId", Assert.Throws<ArgumentNullException>(() => messaging.GetProvider(null!)).ParamName);
        Assert.Equal("channelId", Assert.Throws<ArgumentNullException>(() => messaging.GetProviders((ChannelId)null!)).ParamName);
        Assert.Equal("transportId", Assert.Throws<ArgumentNullException>(() => messaging.GetProviders((TransportId)null!)).ParamName);
        Assert.Equal(0, messaging.Queries);
    }

    private sealed class MetadataMessaging(IReadOnlyList<ProviderInfo> descriptors) : IMessaging
    {
        internal int Queries { get; private set; }
        public IReadOnlyList<ProviderInfo> GetProviders() { Queries++; return descriptors; }
        public Task<MessagingResult> SendAsync(MessageRequest request, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<MessagingResult> SendAsync(IEnumerable<MessageRequest> requests, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}

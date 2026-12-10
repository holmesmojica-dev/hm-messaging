using Xunit;

namespace Hm.Messaging.Tests.Contracts.Providers;

public sealed class ProviderInfoTests
{
    [Fact]
    public void ConstructionRetainsAllThreeIdentifiers()
    {
        var providerId = ProviderId.Create();
        var channelId = ChannelId.Create("com.example.channels.alpha");
        var transportId = TransportId.Create("primary");

        var info = new ProviderInfo(providerId, channelId, transportId);

        Assert.Same(providerId, info.ProviderId);
        Assert.Same(channelId, info.ChannelId);
        Assert.Same(transportId, info.TransportId);
    }

    [Theory]
    [InlineData("providerId")]
    [InlineData("channelId")]
    [InlineData("transportId")]
    public void ConstructionRejectsEachMissingIdentifier(string missing)
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new ProviderInfo(
            missing == "providerId" ? null! : ProviderId.Create(),
            missing == "channelId" ? null! : ChannelId.Create("com.example.channels.alpha"),
            missing == "transportId" ? null! : TransportId.Create("primary")));

        Assert.Equal(missing, exception.ParamName);
    }

    [Fact]
    public void MetadataSupportsSharedTransportValuesWhileKeepingChannelsAndInstancesDistinct()
    {
        var channel = ChannelId.Create("com.example.channels.alpha");
        var otherChannel = ChannelId.Create("com.example.channels.beta");
        var transport = TransportId.Create("primary");
        var first = new ProviderInfo(ProviderId.Create(), channel, transport);
        var second = new ProviderInfo(ProviderId.Create(), channel, TransportId.Create(transport.Value));
        var third = new ProviderInfo(ProviderId.Create(), otherChannel, transport);
        ProviderInfo[] providers = [first, second, third];

        ProviderInfo[] sameLogicalTransport = [.. providers.Where(info => info.ChannelId == channel && info.TransportId == transport)];

        Assert.Collection(sameLogicalTransport, info => Assert.Same(first, info), info => Assert.Same(second, info));
        Assert.NotEqual(first.ProviderId, second.ProviderId);
        Assert.Equal(first.TransportId, third.TransportId);
        Assert.NotEqual(first.ChannelId, third.ChannelId);
    }
}

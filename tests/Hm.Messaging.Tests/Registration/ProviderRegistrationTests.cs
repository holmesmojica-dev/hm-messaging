using Hm.Messaging.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MessagingService = Hm.Messaging.Internal.Messaging;

namespace Hm.Messaging.Tests.Registration;

public sealed class ProviderRegistrationTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 0)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    public void DuplicateCoreRegistrationAcrossAllOverloadsPreservesTheFirstRegistration(int first, int second)
    {
        using var configuration = new ConfigurationFixture();
        var services = new ServiceCollection();
        Register(services, configuration.Root, first);
        ServiceDescriptor[] original = [.. services];

        _ = Assert.Throws<InvalidOperationException>(() => Register(services, configuration.Root, second));

        Assert.Equal(original, services);
    }

    [Fact]
    public void ExistingMessagingDescriptorPreventsRegistrationWithoutExecutingFactories()
    {
        var services = new ServiceCollection();
        _ = services.AddSingleton<IMessaging>(_ => throw new InvalidOperationException("Must not run."));

        _ = Assert.Throws<InvalidOperationException>(services.AddHmMessaging);

        _ = Assert.Single(services);
    }

    [Fact]
    public void AllRequiredNullArgumentsFailWithoutPartialRegistration()
    {
        var services = new ServiceCollection();
        Assert.Equal("services", Assert.Throws<ArgumentNullException>(() => MessagingServiceCollectionExtensions.AddHmMessaging(null!)).ParamName);
        Assert.Equal("services", Assert.Throws<ArgumentNullException>(() => MessagingServiceCollectionExtensions.AddHmMessaging(null!, _ => { })).ParamName);
        using var config = new ConfigurationFixture();
        Assert.Equal("services", Assert.Throws<ArgumentNullException>(() => MessagingServiceCollectionExtensions.AddHmMessaging(null!, config.Root)).ParamName);
        Assert.Equal("configureOptions", Assert.Throws<ArgumentNullException>(() => services.AddHmMessaging(null!)).ParamName);
        Assert.Equal("configuration", Assert.Throws<ArgumentNullException>(() => services.AddHmMessaging((IConfiguration)null!)).ParamName);
        Assert.Empty(services);
    }

    [Fact]
    public void FluentExternalRegistrationAndNativeDiSupportMultipleInstancesOfOneType()
    {
        var services = new ServiceCollection();
        var first = ProviderId.Create();
        var second = ProviderId.Create();
        IMessagingBuilder builder = services.AddHmMessaging();
        Assert.Same(services, builder.Services);
        Assert.Same(builder, builder.AddMessagingExample(first));
        _ = services.AddSingleton<IMessagingProvider>(_ => new TestProvider { ProviderId = second });
        using ServiceProvider container = services.BuildServiceProvider();
        IMessaging messaging = container.GetRequiredService<IMessaging>();

        Assert.Same(messaging, container.GetRequiredService<IMessaging>());
        IMessagingProvider[] providers = [.. container.GetServices<IMessagingProvider>()];
        Assert.Equal(2, providers.Length);
        Assert.All(providers, provider => Assert.Contains(provider, container.GetServices<IMessagingProvider>(), ReferenceEqualityComparer.Instance));
        Assert.Equal([first, second], messaging.GetProviders().Select(info => info.ProviderId));
        Assert.NotEqual(typeof(IMessagingProvider).Assembly, typeof(TestProvider).Assembly);
    }

    [Fact]
    public void IndependentContainersHaveIndependentCoreAndSchedulerSingletons()
    {
        var services = new ServiceCollection();
        _ = services.AddHmMessaging().AddMessagingExample();
        using ServiceProvider first = services.BuildServiceProvider();
        using ServiceProvider second = services.BuildServiceProvider();

        Assert.NotSame(first.GetRequiredService<IMessaging>(), second.GetRequiredService<IMessaging>());
        Assert.NotSame(first.GetRequiredService<SendScheduler>(), second.GetRequiredService<SendScheduler>());
        Assert.Same(first.GetRequiredService<SendScheduler>(), first.GetRequiredService<SendScheduler>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateProviderIdsAreRejectedByValueAtResolutionRegardlessOfProviderType(bool otherType)
    {
        var id = Guid.Parse("eb42d9d1-97d9-4c17-9bf5-a1748da60509");
        var services = new ServiceCollection();
        _ = services.AddHmMessaging().AddMessagingExample(ProviderId.Create(id));
        _ = services.AddSingleton<IMessagingProvider>(_ => otherType
            ? new AlternateProvider(ProviderId.Create(id)) : new TestProvider { ProviderId = ProviderId.Create(id) });
        using ServiceProvider container = services.BuildServiceProvider();

        _ = Assert.Throws<InvalidOperationException>(container.GetRequiredService<IMessaging>);
    }

    [Fact]
    public void ProvidersMustExistAndCollectionsAndIdentifiersMustBeValid()
    {
        _ = Assert.Throws<ArgumentNullException>(() => new MessagingService(null!));
        _ = Assert.Throws<InvalidOperationException>(() => new MessagingService([]));
        _ = Assert.Throws<InvalidOperationException>(() => new MessagingService([null!]));
        _ = Assert.Throws<InvalidOperationException>(() => new MessagingService([new TestProvider { ProviderId = null! }]));
        _ = Assert.Throws<InvalidOperationException>(() => new MessagingService([new TestProvider { ChannelId = null! }]));
        _ = Assert.Throws<InvalidOperationException>(() => new MessagingService([new TestProvider { TransportId = null! }]));
        var services = new ServiceCollection();
        _ = services.AddHmMessaging();
        using ServiceProvider container = services.BuildServiceProvider();
        _ = Assert.Throws<InvalidOperationException>(container.GetRequiredService<IMessaging>);
    }

    [Fact]
    public void DiscoveryReturnsOnlyImmutableMetadataAndSupportsLinqFiltering()
    {
        var services = new ServiceCollection();
        _ = services.AddHmMessaging().AddMessagingExample().AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        IReadOnlyList<ProviderInfo> metadata = container.GetRequiredService<IMessaging>().GetProviders();
        IList<ProviderInfo> list = Assert.IsType<IList<ProviderInfo>>(metadata, exactMatch: false);

        Assert.Equal(2, metadata.Count(info => info.TransportId == TransportId.Create("primary")));
        Assert.All(metadata, info => Assert.Equal(3, info.GetType().GetProperties().Length));
        _ = Assert.Throws<NotSupportedException>(list.Clear);
        _ = Assert.Throws<NotSupportedException>(() => list[0] = metadata[1]);
    }

    [Fact]
    public async Task BothSendOverloadsExplicitlyRejectSendingWithoutInvokingAnyProvider()
    {
        var services = new ServiceCollection();
        _ = services.AddHmMessaging().AddMessagingExample();
        using ServiceProvider container = services.BuildServiceProvider();
        IMessaging messaging = container.GetRequiredService<IMessaging>();

        _ = await Assert.ThrowsAsync<NotSupportedException>(() => messaging.SendAsync((MessageRequest)null!, TestContext.Current.CancellationToken));
        _ = await Assert.ThrowsAsync<NotSupportedException>(() => messaging.SendAsync([], TestContext.Current.CancellationToken));
        Assert.Equal(0, Assert.IsType<TestProvider>(container.GetRequiredService<IMessagingProvider>()).Calls);
    }

    [Fact]
    public void ContainerOwnsFactoryCreatedProvidersAndReleasesThem()
    {
        var services = new ServiceCollection();
        _ = services.AddHmMessaging().AddMessagingExample();
        ServiceProvider container = services.BuildServiceProvider();
        _ = container.GetRequiredService<IMessaging>();
        TestProvider provider = Assert.IsType<TestProvider>(container.GetRequiredService<IMessagingProvider>());

        container.Dispose();

        Assert.True(provider.Disposed);
    }

    private static void Register(IServiceCollection services, IConfiguration configuration, int mode)
    {
        _ = mode switch
        {
            0 => services.AddHmMessaging(),
            1 => services.AddHmMessaging(options => options.MaxConcurrentSends = 10),
            2 => services.AddHmMessaging(configuration),
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
    }

    private sealed class AlternateProvider(ProviderId id) : IMessagingProvider
    {
        public ProviderId ProviderId => id;
        public ChannelId ChannelId { get; } = ChannelId.Create("dev.example.channel");
        public TransportId TransportId { get; } = TransportId.Create("primary");
        public ValidationResult ValidatePayload(IMessagePayload payload)
        {
            return ValidationResult.Success();
        }

        public Task<ProviderSendResult> SendAsync(IMessagePayload payload, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(ProviderSendResult.Accepted());
        }
    }
}

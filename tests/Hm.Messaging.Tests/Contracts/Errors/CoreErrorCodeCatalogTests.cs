using Xunit;

namespace Hm.Messaging.Tests.Contracts.Errors;

public sealed class CoreErrorCodeCatalogTests
{
    [Fact]
    public void CoreCatalogIsStaticIndependentAndExposesExactlyEightReadOnlyCodes()
    {
        Type catalog = typeof(CoreErrorCodeCatalog);

        Assert.Equal("Hm.Messaging", catalog.Namespace);
        Assert.True(catalog.IsAbstract && catalog.IsSealed);
        Assert.Equal(typeof(object), catalog.BaseType);
        Assert.Equal(8, catalog.GetProperties().Length);
        Assert.All(catalog.GetProperties(), property =>
        {
            Assert.Equal(typeof(ErrorCode), property.PropertyType);
            Assert.True(property.GetMethod!.IsStatic);
            Assert.False(property.CanWrite);
        });
    }

    [Fact]
    public void ApprovedCatalogValuesAndInstancesRemainStable()
    {
        (Func<ErrorCode> Read, string Value)[] catalog =
        [
            (() => CoreErrorCodeCatalog.ProviderNotFound, "PROVIDER_NOT_FOUND"),
            (() => CoreErrorCodeCatalog.ChannelNotRegistered, "CHANNEL_NOT_REGISTERED"),
            (() => CoreErrorCodeCatalog.ChannelMismatch, "CHANNEL_MISMATCH"),
            (() => CoreErrorCodeCatalog.TransportNotFound, "TRANSPORT_NOT_FOUND"),
            (() => CoreErrorCodeCatalog.NullRequest, "NULL_REQUEST"),
            (() => CoreErrorCodeCatalog.EmptyRequests, "EMPTY_REQUESTS"),
            (() => CoreErrorCodeCatalog.DuplicateRequestId, "DUPLICATE_REQUEST_ID"),
            (() => CoreErrorCodeCatalog.UnexpectedFailure, "UNEXPECTED_FAILURE")
        ];

        foreach ((Func<ErrorCode> read, string value) in catalog)
        {
            ErrorCode code = read();

            _ = Assert.IsType<ErrorCode>(code);
            Assert.Equal(value, code.Value);
            Assert.Equal(value, code.ToString());
            Assert.Same(code, read());
            Assert.True(code.Equals(read()));
            Assert.True(code == read());
            Assert.False(code != read());
        }

        Assert.Equal(8, catalog.Select(entry => entry.Read()).Distinct().Count());
    }
}

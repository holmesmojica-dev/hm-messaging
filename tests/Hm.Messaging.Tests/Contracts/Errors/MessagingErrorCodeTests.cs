using Xunit;

namespace Hm.Messaging.Tests.Contracts.Errors;

public sealed class MessagingErrorCodeTests
{
    [Fact]
    public void ApprovedCatalogValuesAndInstancesRemainStable()
    {
        (Func<MessagingErrorCode> Read, string Value)[] catalog =
        [
            (() => MessagingErrorCode.ProviderNotFound, "PROVIDER_NOT_FOUND"),
            (() => MessagingErrorCode.ChannelNotRegistered, "CHANNEL_NOT_REGISTERED"),
            (() => MessagingErrorCode.ChannelMismatch, "CHANNEL_MISMATCH"),
            (() => MessagingErrorCode.TransportNotFound, "TRANSPORT_NOT_FOUND"),
            (() => MessagingErrorCode.NullRequest, "NULL_REQUEST"),
            (() => MessagingErrorCode.EmptyRequests, "EMPTY_REQUESTS"),
            (() => MessagingErrorCode.DuplicateRequestId, "DUPLICATE_REQUEST_ID"),
            (() => MessagingErrorCode.UnexpectedFailure, "UNEXPECTED_FAILURE")
        ];

        foreach ((Func<MessagingErrorCode> read, string value) in catalog)
        {
            MessagingErrorCode code = read();

            _ = Assert.IsType<MessagingErrorCode>(code);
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

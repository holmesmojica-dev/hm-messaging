using Hm.Messaging.Abstractions;

namespace Hm.Messaging.Tests.Contracts.Errors;

internal sealed class TestErrorCodeCatalog : ErrorCodeCatalog
{
    private TestErrorCodeCatalog() { }

    internal static ErrorCode Define(string value)
    {
        return new TestErrorCodeCatalog().Create(value);
    }

    internal static ErrorCode ProviderNotFound { get; } = CoreErrorCodeCatalog.ProviderNotFound;
}

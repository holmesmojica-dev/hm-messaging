using System.Reflection;
using Hm.Messaging.Abstractions;
using Xunit;

namespace Hm.Messaging.Tests.Contracts.Errors;

public sealed class ErrorCodeCatalogTests
{
    [Fact]
    public void ExternalCatalogCreationUsesTheProtectedNonvirtualMethodFromAnotherAssembly()
    {
        Type catalogType = typeof(ErrorCodeCatalog);

        Assert.Equal("Hm.Messaging.Abstractions", catalogType.Namespace);
        Assert.True(catalogType.IsPublic);
        Assert.True(catalogType.IsAbstract);
        Assert.Empty(catalogType.GetConstructors());
        ConstructorInfo constructor = Assert.Single(catalogType.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic));
        Assert.True(constructor.IsFamily);
        Assert.Empty(constructor.GetParameters());
        MethodInfo create = Assert.Single(catalogType.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
        Assert.Equal("Create", create.Name);
        Assert.True(create.IsFamily);
        Assert.False(create.IsVirtual);
        Assert.Equal(typeof(ErrorCode), create.ReturnType);
        Assert.Equal(typeof(string), Assert.Single(create.GetParameters()).ParameterType);
        Assert.Empty(catalogType.GetProperties());
        Assert.NotEqual(catalogType.Assembly, typeof(TestErrorCodeCatalog).Assembly);
        Assert.Equal("EXTERNAL_FAILURE", TestErrorCodeCatalog.Define("EXTERNAL_FAILURE").Value);
    }

    [Fact]
    public void ExternalCatalogsInheritNoCoreMembersAndCanExplicitlyReuseCoreCodes()
    {
        Assert.Empty(typeof(ErrorCodeCatalog).GetProperties(BindingFlags.Static | BindingFlags.Public | BindingFlags.FlattenHierarchy));
        Assert.Same(CoreErrorCodeCatalog.ProviderNotFound, TestErrorCodeCatalog.ProviderNotFound);
        Assert.NotEqual(CoreErrorCodeCatalog.ProviderNotFound, TestErrorCodeCatalog.Define("PROVIDER_NOT_FOUND"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidationAndMessageResultContractsPreserveTheOriginalCatalogCode(bool external)
    {
        ErrorCode code = external ? TestErrorCodeCatalog.Define("INVALID_CONTENT") : CoreErrorCodeCatalog.UnexpectedFailure;
        var validation = new ValidationError(code, "Content is invalid.", "Content");
        var validationResult = ValidationResult.Failure([validation]);
        var captured = new MessagingException(code, "Content could not be accepted.");
        var error = new MessageError(validation.Code, validation.Message, affectedElement: validation.AffectedElement, exception: captured);
        var providerResult = ProviderSendResult.Failed([error]);
        var request = MessageRequest.Create(new TestPayload());
        var provider = new ProviderInfo(ProviderId.Create(), request.Payload.ChannelId, TransportId.Create("example"));
        var result = MessageResult.ValidationFailed(request, provider, providerResult.Errors);
        var aggregate = MessagingResult.Create([result]);

        Assert.Same(code, Assert.Single(validationResult.Errors).Code);
        Assert.Same(code, captured.Code);
        Assert.Same(code, Assert.Single(providerResult.Errors).Code);
        Assert.Same(code, Assert.Single(Assert.Single(aggregate.Results).Errors).Code);
        Assert.Equal(validation.Message, error.Message);
        Assert.Equal(validation.AffectedElement, error.AffectedElement);
        Assert.False(error.IsTransient);
    }

    private sealed class TestPayload : IMessagePayload
    {
        public ChannelId ChannelId { get; } = ChannelId.Create("dev.example.messaging");
    }
}

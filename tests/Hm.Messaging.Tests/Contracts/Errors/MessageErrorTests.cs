using Xunit;

namespace Hm.Messaging.Tests.Contracts.Errors;

public sealed class MessageErrorTests
{
    [Fact]
    public void DefaultsPreserveRequiredValuesWithoutOptionalMetadata()
    {
        var error = new MessageError(CoreErrorCodeCatalog.ProviderNotFound, " Provider is unavailable. ");

        Assert.Same(CoreErrorCodeCatalog.ProviderNotFound, error.Code);
        Assert.Equal(" Provider is unavailable. ", error.Message);
        Assert.False(error.IsTransient);
        Assert.Null(error.AffectedElement);
        Assert.Null(error.Exception);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, "")]
    [InlineData(false, " ")]
    [InlineData(true, "Content")]
    public void TransientIndicationAndElementContextHaveNoCrossPropertyRestrictions(bool isTransient, string? affectedElement)
    {
        var error = new MessageError(CoreErrorCodeCatalog.UnexpectedFailure, "Operation failed.", isTransient, affectedElement);

        Assert.Equal(isTransient, error.IsTransient);
        Assert.Equal(affectedElement, error.AffectedElement);
        Assert.Null(error.Exception);
    }

    [Fact]
    public void ExternalCodeAndControlledExceptionArePreservedIndependently()
    {
        ErrorCode code = TestErrorCodeCatalog.Define("INVALID_CONTENT");
        var original = new InvalidOperationException("Underlying operation failed.");
        var captured = new MessagingException(CoreErrorCodeCatalog.UnexpectedFailure, "Controlled failure.", original);

        var error = new MessageError(code, "Content could not be processed.", true, "Content", captured);

        Assert.Same(code, error.Code);
        MessagingException preserved = Assert.IsType<MessagingException>(error.Exception);
        Assert.Same(captured, preserved);
        Assert.Same(original, preserved.InnerException);
        Assert.True(error.IsTransient);
        Assert.Equal("Content", error.AffectedElement);
    }

    [Fact]
    public void ConstructionRejectsMissingCode()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new MessageError(null!, "Operation failed."));

        Assert.Equal("code", exception.ParamName);
    }

    [Fact]
    public void ConstructionRejectsNullMessage()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new MessageError(CoreErrorCodeCatalog.UnexpectedFailure, null!));

        Assert.Equal("message", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    public void ConstructionRejectsBlankMessage(string message)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new MessageError(CoreErrorCodeCatalog.UnexpectedFailure, message));

        Assert.Equal("message", exception.ParamName);
    }
}

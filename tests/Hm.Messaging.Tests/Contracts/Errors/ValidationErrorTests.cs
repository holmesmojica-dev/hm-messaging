using Xunit;

namespace Hm.Messaging.Tests.Contracts.Errors;

public sealed class ValidationErrorTests
{
    [Fact]
    public void ConstructionPreservesCoreCodeAndMessageWithNoAffectedElement()
    {
        var error = new ValidationError(CoreErrorCodeCatalog.ChannelMismatch, " The payload channel is incompatible. ");

        Assert.Same(CoreErrorCodeCatalog.ChannelMismatch, error.Code);
        Assert.Equal(" The payload channel is incompatible. ", error.Message);
        Assert.Null(error.AffectedElement);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Items[0].Content")]
    public void ExternalCodesAndOptionalElementContextArePreserved(string? affectedElement)
    {
        ErrorCode code = TestErrorCodeCatalog.Define("INVALID_CONTENT");
        var error = new ValidationError(code, "Content is invalid.", affectedElement);

        Assert.Same(code, error.Code);
        Assert.Equal(affectedElement, error.AffectedElement);
    }

    [Fact]
    public void ConstructionRejectsMissingCode()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new ValidationError(null!, "Invalid content."));

        Assert.Equal("code", exception.ParamName);
    }

    [Fact]
    public void ConstructionRejectsNullMessage()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new ValidationError(CoreErrorCodeCatalog.ChannelMismatch, null!));

        Assert.Equal("message", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    public void ConstructionRejectsBlankMessage(string message)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ValidationError(CoreErrorCodeCatalog.ChannelMismatch, message));

        Assert.Equal("message", exception.ParamName);
    }
}

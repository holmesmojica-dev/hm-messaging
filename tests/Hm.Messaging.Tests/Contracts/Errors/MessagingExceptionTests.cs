using Xunit;

namespace Hm.Messaging.Tests.Contracts.Errors;

public sealed class MessagingExceptionTests
{
    [Fact]
    public void ConstructionPreservesCoreCodeAndMessageWithoutAnInnerException()
    {
        var exception = new MessagingException(MessagingErrorCode.NullRequest, " A request is required. ");

        Assert.Same(MessagingErrorCode.NullRequest, exception.Code);
        Assert.Equal(" A request is required. ", exception.Message);
        Assert.Null(exception.InnerException);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExternalCodeAndOptionalOriginalCauseArePreserved(bool hasInnerException)
    {
        var code = new TestErrorCode("EXTERNAL_FAILURE");
        Exception? original = hasInnerException ? new InvalidOperationException("Underlying failure.") : null;

        var exception = new MessagingException(code, "A controlled failure occurred.", original);

        Assert.Same(code, exception.Code);
        Assert.Same(original, exception.InnerException);
        Assert.Equal("A controlled failure occurred.", exception.Message);
    }

    [Fact]
    public void ConstructionRejectsMissingCode()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new MessagingException(null!, "Operation failed."));

        Assert.Equal("code", exception.ParamName);
    }

    [Fact]
    public void ConstructionRejectsNullMessage()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new MessagingException(MessagingErrorCode.UnexpectedFailure, null!));

        Assert.Equal("message", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    public void ConstructionRejectsBlankMessage(string message)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new MessagingException(MessagingErrorCode.UnexpectedFailure, message));

        Assert.Equal("message", exception.ParamName);
    }
}

using Xunit;

namespace Hm.Messaging.Tests.Contracts.Providers;

public sealed class ProviderSendResultTests
{
    [Fact]
    public void AcceptanceContainsNoErrorsAndCannotAcquireThemThroughACollectionCast()
    {
        var result = ProviderSendResult.Accepted();
        ICollection<MessageError> errors = Assert.IsType<ICollection<MessageError>>(result.Errors, exactMatch: false);

        Assert.True(result.IsAccepted);
        Assert.Empty(result.Errors);
        Assert.True(errors.IsReadOnly);
        _ = Assert.Throws<NotSupportedException>(() => errors.Add(CreateError()));
        Assert.True(result.IsAccepted);
    }

    [Fact]
    public void FailurePreservesEveryErrorInOrderIncludingRepeatedReferencesAndCapturedCauses()
    {
        MessageError first = CreateError();
        var cause = new InvalidOperationException("Controlled original cause.");
        var captured = new MessagingException(CoreErrorCodeCatalog.UnexpectedFailure, "Controlled failure.", cause);
        var second = new MessageError(captured.Code, captured.Message, exception: captured);

        var result = ProviderSendResult.Failed([first, second, first]);

        Assert.False(result.IsAccepted);
        Assert.Collection(result.Errors, error => Assert.Same(first, error),
            error => Assert.Same(second, error), error => Assert.Same(first, error));
        Assert.Same(captured, result.Errors[1].Exception);
        Assert.Same(cause, captured.InnerException);
    }

    [Fact]
    public void AFailureWithOneErrorIsNotAccepted()
    {
        MessageError error = CreateError();

        var result = ProviderSendResult.Failed([error]);

        Assert.False(result.IsAccepted);
        Assert.Same(error, Assert.Single(result.Errors));
    }

    [Fact]
    public void FailureRejectsANullSequence()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => ProviderSendResult.Failed(null!));

        Assert.Equal("errors", exception.ParamName);
    }

    [Fact]
    public void FailureRejectsAnEmptySequence()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => ProviderSendResult.Failed([]));

        Assert.Equal("errors", exception.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FailureRejectsNullElementsAtAnyPosition(int position)
    {
        MessageError[] errors = [CreateError(), CreateError()];
        errors[position] = null!;

        ArgumentException exception = Assert.Throws<ArgumentException>(() => ProviderSendResult.Failed(errors));

        Assert.Equal("errors", exception.ParamName);
    }

    [Fact]
    public void FailureCopiesTheSuppliedArray()
    {
        MessageError original = CreateError();
        MessageError[] source = [original];
        var result = ProviderSendResult.Failed(source);

        source[0] = new MessageError(CoreErrorCodeCatalog.UnexpectedFailure, "Replacement error.");

        Assert.Same(original, Assert.Single(result.Errors));
        Assert.False(result.IsAccepted);
    }

    [Fact]
    public void FailureCopiesTheSuppliedList()
    {
        MessageError original = CreateError();
        var source = new List<MessageError> { original };
        var result = ProviderSendResult.Failed(source);

        source.Clear();

        Assert.Same(original, Assert.Single(result.Errors));
        Assert.False(result.IsAccepted);
    }

    [Fact]
    public void FailureCannotBeChangedThroughAListCast()
    {
        MessageError original = CreateError();
        var result = ProviderSendResult.Failed([original]);
        IList<MessageError> errors = Assert.IsType<IList<MessageError>>(result.Errors, exactMatch: false);

        _ = Assert.Throws<NotSupportedException>(() => errors[0] = CreateError());
        _ = Assert.Throws<NotSupportedException>(errors.Clear);
        _ = Assert.Throws<NotSupportedException>(() => errors.Add(CreateError()));
        Assert.Same(original, Assert.Single(result.Errors));
        Assert.False(result.IsAccepted);
    }

    [Fact]
    public void FailureSupportsASequenceThatCanOnlyBeEnumeratedOnce()
    {
        int enumerations = 0;
        MessageError error = CreateError();
        IEnumerable<MessageError> Sequence()
        {
            enumerations++;
            yield return enumerations > 1 ? throw new InvalidOperationException("Sequence was replayed.") : error;
        }

        var result = ProviderSendResult.Failed(Sequence());

        Assert.Same(error, Assert.Single(result.Errors));
        Assert.Equal(1, enumerations);
    }

    [Fact]
    public void FailurePreservesAnExceptionRaisedByTheInputSequence()
    {
        var original = new InvalidOperationException("Sequence failed.");
        IEnumerable<MessageError> Sequence()
        {
            yield return CreateError();
            throw original;
        }

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => ProviderSendResult.Failed(Sequence()));

        Assert.Same(original, exception);
    }

    private static MessageError CreateError()
    {
        return new MessageError(CoreErrorCodeCatalog.UnexpectedFailure, "The operation was not accepted.");
    }
}

using Xunit;

namespace Hm.Messaging.Tests.Contracts.Errors;

public sealed class ValidationResultTests
{
    [Fact]
    public void SuccessHasNoErrorsAndCannotAcquireErrorsThroughACollectionCast()
    {
        var result = ValidationResult.Success();
        ICollection<ValidationError> collection = Assert.IsType<ICollection<ValidationError>>(result.Errors, exactMatch: false);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
        Assert.True(collection.IsReadOnly);
        _ = Assert.Throws<NotSupportedException>(() => collection.Add(CreateError()));
        Assert.True(result.IsValid);
    }

    [Fact]
    public void FailurePreservesAllErrorsInOrderIncludingRepeatedReferences()
    {
        ValidationError first = CreateError();
        var second = new ValidationError(TestErrorCodeCatalog.Define("OTHER_PROBLEM"), "Another problem.", "Content");

        var result = ValidationResult.Failure([first, second, first]);

        Assert.False(result.IsValid);
        Assert.Collection(result.Errors, error => Assert.Same(first, error),
            error => Assert.Same(second, error), error => Assert.Same(first, error));
    }

    [Fact]
    public void FailureWithOneErrorIsInvalid()
    {
        ValidationError error = CreateError();

        var result = ValidationResult.Failure([error]);

        Assert.False(result.IsValid);
        Assert.Same(error, Assert.Single(result.Errors));
    }

    [Fact]
    public void FailureRejectsNullSequence()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => ValidationResult.Failure(null!));

        Assert.Equal("errors", exception.ParamName);
    }

    [Fact]
    public void FailureRejectsEmptySequence()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => ValidationResult.Failure([]));

        Assert.Equal("errors", exception.ParamName);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void FailureRejectsNullElementsAtAnyPosition(int position)
    {
        ValidationError[] errors = [CreateError(), CreateError()];
        errors[position] = null!;

        ArgumentException exception = Assert.Throws<ArgumentException>(() => ValidationResult.Failure(errors));

        Assert.Equal("errors", exception.ParamName);
    }

    [Fact]
    public void FailureDefensivelyCopiesAnInputArray()
    {
        ValidationError original = CreateError();
        ValidationError[] source = [original];
        var result = ValidationResult.Failure(source);

        source[0] = new ValidationError(CoreErrorCodeCatalog.NullRequest, "Replacement error.");

        Assert.Same(original, Assert.Single(result.Errors));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void FailureDefensivelyCopiesAnInputList()
    {
        ValidationError original = CreateError();
        var source = new List<ValidationError> { original };
        var result = ValidationResult.Failure(source);

        source.Clear();
        source.Add(new ValidationError(CoreErrorCodeCatalog.NullRequest, "Replacement error."));

        Assert.Same(original, Assert.Single(result.Errors));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void FailureCannotBeMutatedThroughAListCast()
    {
        ValidationError original = CreateError();
        var result = ValidationResult.Failure([original]);
        IList<ValidationError> list = Assert.IsType<IList<ValidationError>>(result.Errors, exactMatch: false);

        _ = Assert.Throws<NotSupportedException>(() => list[0] = CreateError());
        _ = Assert.Throws<NotSupportedException>(() => list.Add(CreateError()));
        _ = Assert.Throws<NotSupportedException>(list.Clear);
        Assert.Same(original, Assert.Single(result.Errors));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void FailureEnumeratesAForwardOnlySequenceOnce()
    {
        int enumerations = 0;
        ValidationError original = CreateError();
        IEnumerable<ValidationError> Enumerate()
        {
            enumerations++;
            yield return enumerations > 1 ? throw new InvalidOperationException("Sequence cannot be replayed.") : original;
        }

        var result = ValidationResult.Failure(Enumerate());

        Assert.Same(original, Assert.Single(result.Errors));
        Assert.Equal(1, enumerations);
    }

    [Fact]
    public void EnumerationFailurePropagatesWithoutReplacement()
    {
        var original = new InvalidOperationException("Sequence failed.");
        IEnumerable<ValidationError> Enumerate()
        {
            yield return CreateError();
            throw original;
        }

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => ValidationResult.Failure(Enumerate()));

        Assert.Same(original, exception);
    }

    private static ValidationError CreateError()
    {
        return new ValidationError(CoreErrorCodeCatalog.ChannelMismatch, "The payload channel is incompatible.");
    }
}

using Xunit;

namespace Hm.Messaging.Tests.Contracts.Errors;

public sealed class ErrorCodeTests
{
    [Theory]
    [InlineData("INVALID_CONTENT")]
    [InlineData(" custom ")]
    [InlineData("é")]
    [InlineData("e\u0301")]
    public void ConstructionPreservesValueAndStringRepresentation(string value)
    {
        var code = new TestErrorCode(value);

        Assert.Equal(value, code.Value);
        Assert.Equal(value, code.ToString());
    }

    [Fact]
    public void ConstructionRejectsNull()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new TestErrorCode(null!));

        Assert.Equal("value", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    [InlineData("\u00a0")]
    public void ConstructionRejectsEmptyOrWhitespaceOnlyValues(string value)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new TestErrorCode(value));

        Assert.Equal("value", exception.ParamName);
    }

    [Fact]
    public void IndependentEqualCodesAgreeAcrossAllEqualityEntryPoints()
    {
        ErrorCode first = new TestErrorCode("INVALID_CONTENT");
        ErrorCode second = new TestErrorCode(first.Value);
        Assert.NotSame(first, second);
        Assert.True(Assert.IsType<IEquatable<ErrorCode>>(first, exactMatch: false).Equals(second));
        Assert.True(first.Equals((object)second));
        Assert.True(first == second);
        Assert.False(first != second);
        Assert.True(second.Equals(first));
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Theory]
    [InlineData("INVALID_CONTENT", "OTHER_CONTENT")]
    [InlineData("INVALID_CONTENT", "invalid_content")]
    [InlineData("INVALID_CONTENT", " INVALID_CONTENT ")]
    [InlineData("é", "e\u0301")]
    public void DifferentOrdinalValuesRemainUnequal(string firstValue, string secondValue)
    {
        ErrorCode first = new TestErrorCode(firstValue);
        ErrorCode second = new TestErrorCode(secondValue);

        Assert.False(first.Equals(second));
        Assert.False(first.Equals((object)second));
        Assert.False(first == second);
        Assert.True(first != second);
    }

    [Fact]
    public void IdenticalTextInDifferentCatalogsDoesNotImplyEquality()
    {
        ErrorCode external = new TestErrorCode(MessagingErrorCode.NullRequest.Value);
        ErrorCode core = MessagingErrorCode.NullRequest;

        Assert.False(external.Equals(core));
        Assert.False(core.Equals(external));
        Assert.False(external.Equals((object)core));
        Assert.False(core.Equals((object)external));
        Assert.False(external == core);
        Assert.True(core != external);
    }

    [Fact]
    public void NullAndUnrelatedObjectsRemainUnequalToACode()
    {
        ErrorCode code = new TestErrorCode("INVALID_CONTENT");
        ErrorCode? missing = null;
        ErrorCode? alsoMissing = default;

        Assert.False(code.Equals(missing));
        Assert.False(code.Equals((object?)missing));
        Assert.False(code.Equals(code.Value));
        Assert.False(code == missing);
        Assert.False(missing == code);
        Assert.True(code != missing);
        Assert.True(missing != code);
        Assert.True(missing == alsoMissing);
        Assert.False(missing != alsoMissing);
    }

    [Fact]
    public void DictionaryLookupAndHashSetDeduplicationUseCatalogAndValue()
    {
        ErrorCode first = new TestErrorCode("NULL_REQUEST");
        ErrorCode equivalent = new TestErrorCode(first.Value);
        var descriptions = new Dictionary<ErrorCode, string> { [first] = "External request issue" };
        var codes = new HashSet<ErrorCode> { first, equivalent, MessagingErrorCode.NullRequest };

        Assert.Equal("External request issue", descriptions[equivalent]);
        Assert.False(descriptions.ContainsKey(MessagingErrorCode.NullRequest));
        Assert.Equal(2, codes.Count);
        Assert.Contains(equivalent, codes);
        Assert.Contains(MessagingErrorCode.NullRequest, codes);
    }
}

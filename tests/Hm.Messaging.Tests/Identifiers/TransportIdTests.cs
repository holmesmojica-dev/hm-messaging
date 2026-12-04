using Xunit;

namespace Hm.Messaging.Tests.Identifiers;

public sealed class TransportIdTests
{
    [Theory]
    [InlineData("custom")]
    [InlineData(" custom ")]
    [InlineData("CUSTOM/extension")]
    [InlineData("é")]
    [InlineData("e\u0301")]
    public void FactoryPreservesAcceptedValueExactly(string value)
    {
        var identifier = TransportId.Create(value);

        Assert.Equal(value, identifier.Value);
    }

    [Fact]
    public void FactoryRejectsNull()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => TransportId.Create(null!));

        Assert.Equal("value", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    [InlineData("\u00a0")]
    public void FactoryRejectsEmptyAndWhitespaceOnlyValues(string value)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => TransportId.Create(value));

        Assert.Equal("value", exception.ParamName);
    }

    [Fact]
    public void EqualValuesCompareEquallyAcrossEqualityEntryPoints()
    {
        var first = TransportId.Create("custom");
        var second = TransportId.Create("custom");

        Assert.Equal(first, second);
        Assert.True(first.Equals(second));
        Assert.True(first.Equals((object)second));
        Assert.True(first == second);
        Assert.False(first != second);
    }

    [Theory]
    [InlineData("custom", "another")]
    [InlineData("custom", "CUSTOM")]
    [InlineData("dev.hm.messaging.email", "dev.hm.messaging.email.smtp")]
    [InlineData("custom", " custom ")]
    [InlineData("é", "e\u0301")]
    public void DifferentOrdinalValuesRemainUnequal(string firstValue, string secondValue)
    {
        var first = TransportId.Create(firstValue);
        var second = TransportId.Create(secondValue);

        Assert.NotEqual(first, second);
        Assert.False(first.Equals(second));
        Assert.False(first.Equals((object)second));
        Assert.False(first == second);
        Assert.True(first != second);
    }

    [Fact]
    public void EqualValuesHaveConsistentHashesAndWorkAsCollectionKeys()
    {
        var first = TransportId.Create("custom");
        var second = TransportId.Create("custom");
        var transports = new HashSet<TransportId> { first };

        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Contains(second, transports);
        Assert.DoesNotContain(TransportId.Create("CUSTOM"), transports);
    }

    [Fact]
    public void NullAndUnrelatedObjectsAreNotEqualToAnIdentifier()
    {
        var identifier = TransportId.Create("custom");
        TransportId? missing = default;
        TransportId? alsoMissing = null;

        Assert.Null(missing);
        Assert.False(identifier.Equals(missing));
        Assert.False(identifier.Equals((object?)missing));
        Assert.False(identifier.Equals("custom"));
        Assert.False(identifier.Equals(ChannelId.Create(identifier.Value)));
        Assert.False(identifier == missing);
        Assert.False(missing == identifier);
        Assert.True(identifier != missing);
        Assert.True(missing != identifier);
        Assert.True(missing == alsoMissing);
        Assert.False(missing != alsoMissing);
    }
}

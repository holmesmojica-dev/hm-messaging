using Xunit;

namespace Hm.Messaging.Tests.Identifiers;

public sealed class ChannelIdTests
{
    [Theory]
    [InlineData("custom")]
    [InlineData(" custom ")]
    [InlineData("CUSTOM/extension")]
    [InlineData("é")]
    [InlineData("e\u0301")]
    public void FactoryPreservesAcceptedValueExactly(string value)
    {
        var identifier = ChannelId.Create(value);

        Assert.Equal(value, identifier.Value);
    }

    [Fact]
    public void FactoryRejectsNull()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => ChannelId.Create(null!));

        Assert.Equal("value", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    [InlineData("\u00a0")]
    public void FactoryRejectsEmptyAndWhitespaceOnlyValues(string value)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => ChannelId.Create(value));

        Assert.Equal("value", exception.ParamName);
    }

    [Fact]
    public void EqualValuesCompareEquallyAcrossEqualityEntryPoints()
    {
        var first = ChannelId.Create("custom");
        var second = ChannelId.Create("custom");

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
        var first = ChannelId.Create(firstValue);
        var second = ChannelId.Create(secondValue);

        Assert.NotEqual(first, second);
        Assert.False(first.Equals(second));
        Assert.False(first.Equals((object)second));
        Assert.False(first == second);
        Assert.True(first != second);
    }

    [Fact]
    public void EqualValuesHaveConsistentHashesAndWorkAsCollectionKeys()
    {
        var first = ChannelId.Create("custom");
        var second = ChannelId.Create("custom");
        var channels = new HashSet<ChannelId> { first };

        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Contains(second, channels);
        Assert.DoesNotContain(ChannelId.Create("CUSTOM"), channels);
    }

    [Fact]
    public void NullAndUnrelatedObjectsAreNotEqualToAnIdentifier()
    {
        var identifier = ChannelId.Create("custom");
        ChannelId? missing = default;
        ChannelId? alsoMissing = null;

        Assert.Null(missing);
        Assert.False(identifier.Equals(missing));
        Assert.False(identifier.Equals((object?)missing));
        Assert.False(identifier.Equals("custom"));
        Assert.False(identifier.Equals(TransportId.Create(identifier.Value)));
        Assert.False(identifier == missing);
        Assert.False(missing == identifier);
        Assert.True(identifier != missing);
        Assert.True(missing != identifier);
        Assert.True(missing == alsoMissing);
        Assert.False(missing != alsoMissing);
    }
}

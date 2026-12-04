using Xunit;

namespace Hm.Messaging.Tests.Identifiers;

public sealed class ProviderIdTests
{
    [Fact]
    public void FactoryGeneratesNonemptyGuid()
    {
        var identifier = ProviderId.Create();

        Assert.NotEqual(Guid.Empty, identifier.Value);
    }

    [Fact]
    public void FactoryCallsGenerateIndependentIdentities()
    {
        var first = ProviderId.Create();
        var second = ProviderId.Create();

        Assert.NotEqual(first.Value, second.Value);
        Assert.NotEqual(first, second);
        Assert.False(first.Equals(second));
        Assert.False(first.Equals((object)second));
        Assert.False(first == second);
        Assert.True(first != second);
    }

    [Fact]
    public void RetainingIdentifierPreservesGeneratedValue()
    {
        var identifier = ProviderId.Create();
        Guid originalValue = identifier.Value;
        ProviderId[] uses = [identifier, identifier];

        Assert.All(uses, use => Assert.Equal(originalValue, use.Value));
    }

    [Fact]
    public void DefaultInitializationProducesAbsenceRatherThanAnInvalidInstance()
    {
        ProviderId? identifier = default;
        var identifiers = new ProviderId?[1];

        Assert.Null(identifier);
        Assert.Null(identifiers[0]);
    }

    [Fact]
    public void RetainedIdentityComparesEquallyAcrossEqualityEntryPoints()
    {
        var identifier = ProviderId.Create();
        ProviderId retained = identifier;

        Assert.Equal(identifier, retained);
        Assert.True(identifier.Equals(retained));
        Assert.True(identifier.Equals((object)retained));
        Assert.True(identifier == retained);
        Assert.False(identifier != retained);
    }

    [Fact]
    public void RetainedIdentityHasConsistentHashAndWorksAsCollectionKey()
    {
        var identifier = ProviderId.Create();
        ProviderId retained = identifier;
        var providers = new HashSet<ProviderId> { identifier };

        Assert.Equal(identifier.GetHashCode(), retained.GetHashCode());
        Assert.Contains(retained, providers);
    }

    [Fact]
    public void NullAndUnrelatedObjectsAreNotEqualToAnIdentifier()
    {
        var identifier = ProviderId.Create();
        ProviderId? missing = null;
        ProviderId? alsoMissing = default;

        Assert.False(identifier.Equals(missing));
        Assert.False(identifier.Equals((object?)missing));
        Assert.False(identifier.Equals(identifier.Value));
        Assert.False(identifier == missing);
        Assert.False(missing == identifier);
        Assert.True(identifier != missing);
        Assert.True(missing != identifier);
        Assert.True(missing == alsoMissing);
        Assert.False(missing != alsoMissing);
    }
}

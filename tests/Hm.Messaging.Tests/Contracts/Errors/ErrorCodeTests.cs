using Hm.Messaging.Abstractions;
using Xunit;

namespace Hm.Messaging.Tests.Contracts.Errors;

public sealed class ErrorCodeTests
{
    [Fact]
    public void CodesAreSealedAndExposeOnlyReadOnlyValueWithNoPublicConstruction()
    {
        Type codeType = typeof(ErrorCode);

        Assert.True(codeType.IsSealed);
        Assert.Equal("Hm.Messaging", codeType.Namespace);
        Assert.Empty(codeType.GetConstructors());
        System.Reflection.ConstructorInfo constructor = Assert.Single(codeType.GetConstructors(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic));
        Assert.True(constructor.IsPrivate);
        System.Reflection.PropertyInfo value = Assert.Single(codeType.GetProperties());
        Assert.Equal(nameof(ErrorCode.Value), value.Name);
        Assert.False(value.CanWrite);
        Assert.Null(codeType.GetMethod("Create"));
        System.Reflection.MethodInfo factory = Assert.Single(codeType.GetMethods(
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic));
        Assert.Equal("Create", factory.Name);
        Assert.True(factory.IsAssembly);
        Assert.Equal(typeof(ErrorCode), factory.ReturnType);
        Assert.Equal([typeof(string), typeof(Type)], factory.GetParameters().Select(parameter => parameter.ParameterType));
    }

    [Theory]
    [InlineData("INVALID_CONTENT")]
    [InlineData(" custom ")]
    [InlineData("é")]
    [InlineData("e\u0301")]
    public void ConstructionPreservesValueAndStringRepresentation(string value)
    {
        ErrorCode code = TestErrorCodeCatalog.Define(value);

        Assert.Equal(value, code.Value);
        Assert.Equal(value, code.ToString());
    }

    [Fact]
    public void ConstructionRejectsNull()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => TestErrorCodeCatalog.Define(null!));

        Assert.Equal("value", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    [InlineData("\u00a0")]
    public void ConstructionRejectsEmptyOrWhitespaceOnlyValues(string value)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => TestErrorCodeCatalog.Define(value));

        Assert.Equal("value", exception.ParamName);
    }

    [Fact]
    public void IndependentEqualCodesAgreeAcrossAllEqualityEntryPoints()
    {
        ErrorCode first = TestErrorCodeCatalog.Define("INVALID_CONTENT");
        ErrorCode second = TestErrorCodeCatalog.Define(first.Value);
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
        ErrorCode first = TestErrorCodeCatalog.Define(firstValue);
        ErrorCode second = TestErrorCodeCatalog.Define(secondValue);

        Assert.False(first.Equals(second));
        Assert.False(first.Equals((object)second));
        Assert.False(first == second);
        Assert.True(first != second);
    }

    [Fact]
    public void IdenticalTextInDifferentCatalogsDoesNotImplyEquality()
    {
        ErrorCode external = TestErrorCodeCatalog.Define(CoreErrorCodeCatalog.NullRequest.Value);
        ErrorCode core = CoreErrorCodeCatalog.NullRequest;

        Assert.False(external.Equals(core));
        Assert.False(core.Equals(external));
        Assert.False(external.Equals((object)core));
        Assert.False(core.Equals((object)external));
        Assert.False(external == core);
        Assert.True(core != external);
    }

    [Fact]
    public void ExternalCatalogTypesRemainDistinctDespiteSharingTheSealedCodeRuntimeType()
    {
        ErrorCode first = TestErrorCodeCatalog.Define("INVALID_CONTENT");
        ErrorCode second = OtherTestErrorCodeCatalog.Define(first.Value);

        Assert.Equal(first.GetType(), second.GetType());
        Assert.False(first.Equals(second));
        Assert.False(second.Equals(first));
        Assert.False(first.Equals((object)second));
        Assert.False(first == second);
        Assert.True(first != second);
        Assert.Equal(2, new HashSet<ErrorCode> { first, second }.Count);
    }

    [Fact]
    public void NullAndUnrelatedObjectsRemainUnequalToACode()
    {
        ErrorCode code = TestErrorCodeCatalog.Define("INVALID_CONTENT");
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
        ErrorCode first = TestErrorCodeCatalog.Define("NULL_REQUEST");
        ErrorCode equivalent = TestErrorCodeCatalog.Define(first.Value);
        var descriptions = new Dictionary<ErrorCode, string> { [first] = "External request issue" };
        var codes = new HashSet<ErrorCode> { first, equivalent, CoreErrorCodeCatalog.NullRequest };

        Assert.Equal("External request issue", descriptions[equivalent]);
        Assert.False(descriptions.ContainsKey(CoreErrorCodeCatalog.NullRequest));
        Assert.Equal(2, codes.Count);
        Assert.Contains(equivalent, codes);
        Assert.Contains(CoreErrorCodeCatalog.NullRequest, codes);
    }

    private sealed class OtherTestErrorCodeCatalog : ErrorCodeCatalog
    {
        private OtherTestErrorCodeCatalog() { }

        internal static ErrorCode Define(string value)
        {
            return new OtherTestErrorCodeCatalog().Create(value);
        }
    }
}

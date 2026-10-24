using SourceGenGuard.Model;

namespace SourceGenGuard.Tests.Model;

public class GuardRuleGuardTests
{
    // --- parameterName ---

    [Fact]
    public void ParameterName_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new GuardRule(null!, "int", GuardKind.Positive, Array.Empty<string>()));

        Assert.Equal("parameterName", ex.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    public void ParameterName_EmptyOrWhitespace_ThrowsArgumentException(string parameterName)
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new GuardRule(parameterName, "int", GuardKind.Positive, Array.Empty<string>()));

        Assert.Equal("parameterName", ex.ParamName);
        Assert.StartsWith("Parameter name cannot be empty.", ex.Message, StringComparison.Ordinal);
    }

    // --- parameterType ---

    [Fact]
    public void ParameterType_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new GuardRule("x", null!, GuardKind.Positive, Array.Empty<string>()));

        Assert.Equal("parameterType", ex.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    public void ParameterType_EmptyOrWhitespace_ThrowsArgumentException(string parameterType)
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new GuardRule("x", parameterType, GuardKind.Positive, Array.Empty<string>()));

        Assert.Equal("parameterType", ex.ParamName);
        Assert.StartsWith("Parameter type cannot be empty.", ex.Message, StringComparison.Ordinal);
    }

    // --- kind ---

    [Theory]
    [InlineData(999)]
    [InlineData(-1)]
    public void Kind_NotDefined_ThrowsArgumentOutOfRangeException(int value)
    {
        var kind = (GuardKind)value;

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GuardRule("x", "int", kind, Array.Empty<string>()));

        Assert.Equal("kind", ex.ParamName);
        Assert.Equal(kind, ex.ActualValue);
        Assert.StartsWith("Unknown guard kind.", ex.Message, StringComparison.Ordinal);
    }

    // --- arguments: null and element checks ---

    [Fact]
    public void Arguments_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new GuardRule("x", "int", GuardKind.Positive, null!));

        Assert.Equal("arguments", ex.ParamName);
    }

    [Fact]
    public void Arguments_ContainsNull_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new GuardRule("x", "int", GuardKind.Range, new string[] { "1", null! }));

        Assert.Equal("arguments", ex.ParamName);
        Assert.StartsWith("Arguments cannot contain null.", ex.Message, StringComparison.Ordinal);
    }

    // --- arguments: arity per kind ---

    public static TheoryData<GuardKind, string[]> InvalidArity()
    {
        return new TheoryData<GuardKind, string[]>
        {
            { GuardKind.Range, Array.Empty<string>() },
            { GuardKind.Range, new[] { "1" } },
            { GuardKind.Range, new[] { "1", "2", "3" } },
            { GuardKind.NotNull, new[] { "0" } },
            { GuardKind.Positive, new[] { "0" } },
            { GuardKind.NotEmpty, new[] { "true", "false" } },
        };
    }

    [Theory]
    [MemberData(nameof(InvalidArity))]
    public void Arguments_WrongCountForKind_ThrowsArgumentException(GuardKind kind, string[] arguments)
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new GuardRule("x", "int", kind, arguments));

        Assert.Equal("arguments", ex.ParamName);
    }

    public static TheoryData<GuardKind, string[]> ValidArity()
    {
        return new TheoryData<GuardKind, string[]>
        {
            { GuardKind.Range, new[] { "1", "100" } },
            { GuardKind.NotNull, Array.Empty<string>() },
            { GuardKind.Positive, Array.Empty<string>() },
            { GuardKind.NotEmpty, Array.Empty<string>() },
            { GuardKind.NotEmpty, new[] { "true" } },
        };
    }

    [Theory]
    [MemberData(nameof(ValidArity))]
    public void Arguments_CorrectCountForKind_DoesNotThrow(GuardKind kind, string[] arguments)
    {
        var rule = new GuardRule("x", "int", kind, arguments);

        Assert.Equal(arguments, rule.Arguments);
    }

    // --- defensive copy ---

    [Fact]
    public void Arguments_MutatingSourceAfterConstruction_DoesNotChangeRule()
    {
        var source = new List<string> { "1", "100" };
        var rule = new GuardRule("x", "int", GuardKind.Range, source);

        source[0] = "999";
        source.Add("extra");

        Assert.Equal(new[] { "1", "100" }, rule.Arguments);
    }

    [Fact]
    public void Arguments_ReturnsStableContents_NotTheCallerInstance()
    {
        var source = new List<string> { "1", "100" };
        var rule = new GuardRule("x", "int", GuardKind.Range, source);

        Assert.NotSame(source, rule.Arguments);
    }

    [Fact]
    public void Arguments_MutatingSourceAfterConstruction_KeepsRuleEqualToFreshOne()
    {
        var source = new List<string> { "1", "100" };
        var rule = new GuardRule("x", "int", GuardKind.Range, source);
        var fresh = new GuardRule("x", "int", GuardKind.Range, new[] { "1", "100" });

        source[1] = "5";

        Assert.Equal(fresh, rule);
        Assert.Equal(fresh.GetHashCode(), rule.GetHashCode());
    }
}

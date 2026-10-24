using SourceGenGuard.Model;

namespace SourceGenGuard.Tests.Model;

public class GuardRuleEqualityTests
{
    public static IEnumerable<object[]> AllKinds() =>
        Enum.GetValues<GuardKind>().Select(kind => new object[] { kind });

    private static GuardRule CreateRule(
        string parameterName = "value",
        string parameterType = "global::System.Int32",
        GuardKind kind = GuardKind.Range,
        params string[] arguments)
    {
        return new GuardRule(parameterName, parameterType, kind, arguments);
    }

    // --- Equality ---

    [Fact]
    public void Equals_IdenticalValues_AreEqualWithEqualHashCodes()
    {
        var left = CreateRule(arguments: new[] { "0", "100" });
        var right = CreateRule(arguments: new[] { "0", "100" });

        Assert.True(left.Equals(right));
        Assert.True(right.Equals(left));
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentParameterName_NotEqual()
    {
        var left = CreateRule(parameterName: "first");
        var right = CreateRule(parameterName: "second");

        Assert.NotEqual(left, right);
    }

    [Fact]
    public void Equals_DifferentParameterType_NotEqual()
    {
        // Type comparison is ordinal: no normalization of the global:: prefix or keyword aliases.
        var fullyQualified = CreateRule(parameterType: "global::System.String", kind: GuardKind.NotEmpty);
        var keyword = CreateRule(parameterType: "string", kind: GuardKind.NotEmpty);

        Assert.NotEqual(fullyQualified, keyword);
    }

    [Fact]
    public void Equals_DifferentKind_NotEqual()
    {
        var range = CreateRule(kind: GuardKind.Range, arguments: new[] { "0", "100" });
        var positive = CreateRule(kind: GuardKind.Positive, arguments: new[] { "0", "100" });

        Assert.NotEqual(range, positive);
    }

    [Fact]
    public void Equals_ArgumentsDifferByOneElement_NotEqual()
    {
        var left = CreateRule(arguments: new[] { "0", "100" });
        var right = CreateRule(arguments: new[] { "0", "101" });

        Assert.NotEqual(left, right);
    }

    [Fact]
    public void Equals_SameArgumentsDifferentOrder_NotEqual()
    {
        var left = CreateRule(arguments: new[] { "0", "100" });
        var right = CreateRule(arguments: new[] { "100", "0" });

        Assert.NotEqual(left, right);
    }

    [Fact]
    public void Equals_ArgumentCountZeroVersusOne_NotEqual()
    {
        var none = CreateRule(kind: GuardKind.NotNull, arguments: Array.Empty<string>());
        var one = CreateRule(kind: GuardKind.NotNull, arguments: new[] { "0" });

        Assert.NotEqual(none, one);
    }

    // --- Object-level contract ---

    [Fact]
    public void Equals_Null_ReturnsFalse()
    {
        var rule = CreateRule(arguments: new[] { "0", "100" });

        Assert.False(rule.Equals((GuardRule?)null));
    }

    [Fact]
    public void Equals_ObjectOverload_EqualRule_ReturnsTrue()
    {
        var left = CreateRule(arguments: new[] { "0", "100" });
        var right = CreateRule(arguments: new[] { "0", "100" });

        Assert.True(left.Equals((object)right));
    }

    [Fact]
    public void Equals_ObjectOverload_UnrelatedType_ReturnsFalse()
    {
        var rule = CreateRule(arguments: new[] { "0", "100" });

        Assert.False(rule.Equals((object)"x"));
    }

    // --- Hash code ---

    [Theory]
    [MemberData(nameof(AllKinds))]
    public void GetHashCode_SeparatelyConstructedEqualInstances_AreStable(GuardKind kind)
    {
        var left = CreateRule(parameterName: "p", parameterType: "int", kind: kind, arguments: new[] { "1", "2" });
        var right = CreateRule(parameterName: "p", parameterType: "int", kind: kind, arguments: new[] { "1", "2" });

        Assert.True(left.Equals(right));
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    // --- HashSet deduplication ---

    [Fact]
    public void HashSet_EqualInstances_Deduplicates()
    {
        var set = new HashSet<GuardRule>
        {
            CreateRule(arguments: new[] { "0", "100" }),
            CreateRule(arguments: new[] { "0", "100" }),
            CreateRule(arguments: new[] { "0", "100" }),
        };

        Assert.Single(set);
    }
}

using SourceGenGuard.Emit;
using SourceGenGuard.Model;

namespace SourceGenGuard.Tests.Emit;

public class ThrowingGuardEmitterRuleTests
{
    private static readonly ThrowingGuardEmitter _emitter = new();

    // --- NotNull ---

    [Fact]
    public void NotNull_ReferenceType_EmitsNullCheckWithArgumentNullException()
    {
        var rule = new GuardRule("customer", "Demo.Customer", GuardKind.NotNull, Array.Empty<string>());

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (@customer is null) throw new global::System.ArgumentNullException(nameof(@customer));",
            result);
    }

    [Fact]
    public void NotNull_KeywordParameter_PrefixesEveryReferenceWithAt()
    {
        var rule = new GuardRule("event", "string", GuardKind.NotNull, Array.Empty<string>());

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (@event is null) throw new global::System.ArgumentNullException(nameof(@event));",
            result);
        Assert.DoesNotMatch(@"(?<!@)\bevent\b", result);
    }

    // --- NotEmpty ---

    [Fact]
    public void NotEmpty_Default_RejectsWhitespace()
    {
        var rule = new GuardRule("sku", "string", GuardKind.NotEmpty, Array.Empty<string>());

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (string.IsNullOrWhiteSpace(@sku)) throw new global::System.ArgumentException(\"Value cannot be null, empty or whitespace.\", nameof(@sku));",
            result);
    }

    [Fact]
    public void NotEmpty_AllowWhitespaceTrue_UsesIsNullOrEmpty()
    {
        var rule = new GuardRule("sku", "string", GuardKind.NotEmpty, new[] { "true" });

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (string.IsNullOrEmpty(@sku)) throw new global::System.ArgumentException(\"Value cannot be null or empty.\", nameof(@sku));",
            result);
    }

    [Fact]
    public void NotEmpty_KeywordParameter_PrefixesEveryReferenceWithAt()
    {
        var rule = new GuardRule("event", "string", GuardKind.NotEmpty, Array.Empty<string>());

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (string.IsNullOrWhiteSpace(@event)) throw new global::System.ArgumentException(\"Value cannot be null, empty or whitespace.\", nameof(@event));",
            result);
        Assert.DoesNotMatch(@"(?<!@)\bevent\b", result);
    }

    // --- Range ---

    [Fact]
    public void Range_IntParameter_CastsBoundsToParameterType()
    {
        var rule = new GuardRule("x", "int", GuardKind.Range, new[] { "1", "100" });

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (@x < (int)1 || @x > (int)100) throw new global::System.ArgumentOutOfRangeException(nameof(@x), @x, \"Value must be between 1 and 100 (inclusive).\");",
            result);
        Assert.Contains("(int)1", result);
        Assert.Contains("(int)100", result);
        Assert.Contains("ArgumentOutOfRangeException(nameof(@x), @x,", result);
    }

    [Fact]
    public void Range_DoubleParameter_DoesNotCastBounds()
    {
        var rule = new GuardRule("ratio", "double", GuardKind.Range, new[] { "0.5", "100" });

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (@ratio < 0.5 || @ratio > 100) throw new global::System.ArgumentOutOfRangeException(nameof(@ratio), @ratio, \"Value must be between 0.5 and 100 (inclusive).\");",
            result);
        Assert.DoesNotContain("(double)", result);
    }

    [Fact]
    public void Range_PositiveInfinityUpperBound_OmitsUpperCheck()
    {
        var rule = new GuardRule("x", "double", GuardKind.Range, new[] { "0", "double.PositiveInfinity" });

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (@x < 0) throw new global::System.ArgumentOutOfRangeException(nameof(@x), @x, \"Value must be between 0 and Infinity (inclusive).\");",
            result);
    }

    [Fact]
    public void Range_NegativeInfinityLowerBound_OmitsLowerCheck()
    {
        var rule = new GuardRule("x", "double", GuardKind.Range, new[] { "double.NegativeInfinity", "0" });

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (@x > 0) throw new global::System.ArgumentOutOfRangeException(nameof(@x), @x, \"Value must be between -Infinity and 0 (inclusive).\");",
            result);
    }

    [Fact]
    public void Range_BothBoundsInfinite_IsRejected()
    {
        var rule = new GuardRule("x", "double", GuardKind.Range, new[] { "double.NegativeInfinity", "double.PositiveInfinity" });

        Assert.Throws<ArgumentException>(() => _emitter.EmitRule(rule));
    }

    // --- Positive ---

    [Fact]
    public void Positive_SignedInt_ChecksLessThanOrEqualToZero()
    {
        var rule = new GuardRule("quantity", "int", GuardKind.Positive, Array.Empty<string>());

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (@quantity <= 0) throw new global::System.ArgumentOutOfRangeException(nameof(@quantity), @quantity, \"Value must be positive.\");",
            result);
    }

    [Theory]
    [InlineData("uint")]
    [InlineData("global::System.UInt64")]
    public void Positive_UnsignedType_ChecksEqualityToZero(string parameterType)
    {
        var rule = new GuardRule("n", parameterType, GuardKind.Positive, Array.Empty<string>());

        string result = _emitter.EmitRule(rule);

        Assert.Contains("(@n == 0)", result);
        Assert.DoesNotContain("<= 0", result);
    }

    [Fact]
    public void Positive_KeywordParameter_PrefixesEveryReferenceWithAt()
    {
        var rule = new GuardRule("event", "int", GuardKind.Positive, Array.Empty<string>());

        string result = _emitter.EmitRule(rule);

        Assert.Equal(
            "if (@event <= 0) throw new global::System.ArgumentOutOfRangeException(nameof(@event), @event, \"Value must be positive.\");",
            result);
        Assert.DoesNotMatch(@"(?<!@)\bevent\b", result);
    }

    // --- Shape of emitted statements ---

    [Fact]
    public void EmittedRules_AreSingleLineStatementsEndingInSemicolon()
    {
        GuardRule[] rules =
        {
            new("customer", "Demo.Customer", GuardKind.NotNull, Array.Empty<string>()),
            new("sku", "string", GuardKind.NotEmpty, Array.Empty<string>()),
            new("sku", "string", GuardKind.NotEmpty, new[] { "true" }),
            new("quantity", "int", GuardKind.Positive, Array.Empty<string>()),
            new("count", "uint", GuardKind.Positive, Array.Empty<string>()),
            new("x", "int", GuardKind.Range, new[] { "1", "100" }),
            new("ratio", "double", GuardKind.Range, new[] { "0.5", "100" }),
        };

        foreach (GuardRule rule in rules)
        {
            string result = _emitter.EmitRule(rule);

            Assert.DoesNotContain("\n", result);
            Assert.DoesNotContain("\r", result);
            Assert.EndsWith(";", result, StringComparison.Ordinal);
        }
    }
}

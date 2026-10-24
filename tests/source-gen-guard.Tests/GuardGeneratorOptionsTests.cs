using Microsoft.CodeAnalysis.Diagnostics;

namespace SourceGenGuard.Tests;

/// <summary>
/// Covers reading <see cref="GuardGeneratorOptions"/> from <c>build_property.*</c> values and value equality.
/// </summary>
public sealed class GuardGeneratorOptionsTests
{
    [Fact]
    public void From_NoProperties_UsesDefaults()
    {
        var options = GuardGeneratorOptions.From(Config());

        Assert.True(options.EmitAttributes);
        Assert.Equal("Core", options.CoreMethodSuffix);
    }

    [Theory]
    [InlineData("false", false)]
    [InlineData("False", false)]
    [InlineData("true", true)]
    [InlineData("not-a-bool", true)]
    [InlineData("", true)]
    public void From_EmitAttributes_ParsesOrFallsBackToDefault(string raw, bool expected)
    {
        var options = GuardGeneratorOptions.From(Config(
            (GuardGeneratorOptions.EmitAttributesKey, raw)));

        Assert.Equal(expected, options.EmitAttributes);
    }

    [Theory]
    [InlineData("Impl", "Impl")]
    [InlineData("  Impl  ", "Impl")]
    [InlineData("_Raw2", "_Raw2")]
    [InlineData("", "Core")]
    [InlineData("   ", "Core")]
    [InlineData("Bad-Name", "Core")]
    [InlineData("Has Space", "Core")]
    [InlineData("2Start", "Core")]
    public void From_CoreMethodSuffix_TrimsAndValidates(string raw, string expected)
    {
        var options = GuardGeneratorOptions.From(Config(
            (GuardGeneratorOptions.CoreMethodSuffixKey, raw)));

        Assert.Equal(expected, options.CoreMethodSuffix);
    }

    [Fact]
    public void Equals_SameValues_AreEqualWithSameHashCode()
    {
        var left = new GuardGeneratorOptions(emitAttributes: false, coreMethodSuffix: "Impl");
        var right = new GuardGeneratorOptions(emitAttributes: false, coreMethodSuffix: "Impl");

        Assert.Equal(left, right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentValues_AreNotEqual()
    {
        var baseline = new GuardGeneratorOptions();

        Assert.NotEqual(baseline, new GuardGeneratorOptions(emitAttributes: false));
        Assert.NotEqual(baseline, new GuardGeneratorOptions(coreMethodSuffix: "Impl"));
        Assert.False(baseline.Equals(null));
    }

    private static AnalyzerConfigOptions Config(params (string Key, string Value)[] values)
    {
        return new DictionaryOptions(values);
    }

    private sealed class DictionaryOptions : AnalyzerConfigOptions
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.Ordinal);

        public DictionaryOptions((string Key, string Value)[] values)
        {
            foreach (var (key, value) in values)
            {
                _values[key] = value;
            }
        }

        public override bool TryGetValue(string key, out string value)
        {
            return _values.TryGetValue(key, out value!);
        }
    }
}

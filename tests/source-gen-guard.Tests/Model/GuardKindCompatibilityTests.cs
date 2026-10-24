using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SourceGenGuard.Model;

namespace SourceGenGuard.Tests.Model;

public class GuardKindCompatibilityTests
{
    private const string _source =
        "class C<T> { void M(object o, string s, int i, int? ni, uint u, decimal d, double db, T t, " +
        "System.DateTime dt, char c, bool b) {} }";

    /// <summary>Parameters of <c>C&lt;T&gt;.M</c>, indexed by name. Built once for the whole test class.</summary>
    private static readonly IReadOnlyDictionary<string, IParameterSymbol> _parameters = LoadParameters();

    public static IEnumerable<object[]> NotNullCases() => new[]
    {
        new object[] { "o", true },
        new object[] { "s", true },
        new object[] { "i", false },
        new object[] { "ni", true },
        new object[] { "t", true },
        new object[] { "dt", false },
    };

    public static IEnumerable<object[]> NotEmptyCases() => new[]
    {
        new object[] { "s", true },
        new object[] { "o", false },
        new object[] { "i", false },
    };

    public static IEnumerable<object[]> NumericCases() => new[]
    {
        new object[] { "i", true },
        new object[] { "ni", true },
        new object[] { "u", true },
        new object[] { "d", true },
        new object[] { "db", true },
        new object[] { "s", false },
        new object[] { "b", false },
        new object[] { "c", false },
        new object[] { "dt", false },
        new object[] { "o", false },
    };

    public static IEnumerable<object[]> AttributeNames() => new[]
    {
        new object[] { GuardKind.NotNull, "NotNull" },
        new object[] { GuardKind.NotEmpty, "NotEmpty" },
        new object[] { GuardKind.Range, "Range" },
        new object[] { GuardKind.Positive, "Positive" },
    };

    [Theory]
    [MemberData(nameof(NotNullCases))]
    public void IsCompatible_NotNull_MatchesParameterType(string parameterName, bool expected)
    {
        Assert.Equal(expected, GuardKindCompatibility.IsCompatible(GuardKind.NotNull, Parameter(parameterName).Type));
    }

    [Theory]
    [MemberData(nameof(NotEmptyCases))]
    public void IsCompatible_NotEmpty_MatchesParameterType(string parameterName, bool expected)
    {
        Assert.Equal(expected, GuardKindCompatibility.IsCompatible(GuardKind.NotEmpty, Parameter(parameterName).Type));
    }

    [Theory]
    [MemberData(nameof(NumericCases))]
    public void IsCompatible_Range_MatchesParameterType(string parameterName, bool expected)
    {
        Assert.Equal(expected, GuardKindCompatibility.IsCompatible(GuardKind.Range, Parameter(parameterName).Type));
    }

    [Theory]
    [MemberData(nameof(NumericCases))]
    public void IsCompatible_Positive_MatchesParameterType(string parameterName, bool expected)
    {
        Assert.Equal(expected, GuardKindCompatibility.IsCompatible(GuardKind.Positive, Parameter(parameterName).Type));
    }

    [Theory]
    [MemberData(nameof(AttributeNames))]
    public void AttributeDisplayName_ReturnsShortAttributeName(GuardKind kind, string expected)
    {
        Assert.Equal(expected, GuardKindCompatibility.AttributeDisplayName(kind));
    }

    private static IParameterSymbol Parameter(string name) => _parameters[name];

    private static IReadOnlyDictionary<string, IParameterSymbol> LoadParameters()
    {
        CSharpCompilation compilation = GeneratorTestHelper.CreateCompilation(_source);
        SyntaxTree tree = compilation.SyntaxTrees.Single();
        SemanticModel model = compilation.GetSemanticModel(tree);

        MethodDeclarationSyntax declaration = tree.GetRoot()
            .DescendantNodes()
            .OfType<MethodDeclarationSyntax>()
            .Single();

        IMethodSymbol method = model.GetDeclaredSymbol(declaration)
            ?? throw new InvalidOperationException("Could not resolve symbol for method M.");

        return method.Parameters.ToDictionary(p => p.Name, StringComparer.Ordinal);
    }
}

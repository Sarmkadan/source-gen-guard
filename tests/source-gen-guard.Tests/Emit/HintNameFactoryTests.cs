using System.Globalization;
using System.Text.RegularExpressions;
using SourceGenGuard.Emit;
using SourceGenGuard.Model;

namespace SourceGenGuard.Tests.Emit;

public class HintNameFactoryTests
{
    private static readonly Regex _allowedCharacters = new("^[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant);

    private static GuardedMethodModel CreateModel(
        string @namespace = "Sample.Ns",
        string containingTypeName = "Calculator",
        string methodName = "Add",
        string methodSignature = "public partial int Add(int a, int b)")
    {
        return new GuardedMethodModel(
            @namespace,
            containingTypeName,
            methodName,
            methodSignature,
            new[] { "a", "b" },
            Array.Empty<GuardRule>());
    }

    [Fact]
    public void Create_EndsWithGeneratedSourceExtension()
    {
        string name = HintNameFactory.Create(CreateModel());

        Assert.EndsWith(".g.cs", name, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_ContainsOnlyAllowedCharacters()
    {
        var model = CreateModel(
            @namespace: "My Namespace+Nested",
            containingTypeName: "Outer<int>+Inner`1",
            methodName: "Do",
            methodSignature: "public partial void Do<T>(T value, string? text = \"x y\")");

        string name = HintNameFactory.Create(model);

        Assert.Matches(_allowedCharacters, name);
    }

    [Fact]
    public void Create_DifferentMethodSignatures_YieldDifferentNames()
    {
        var first = CreateModel(methodSignature: "public partial int Add(int a, int b)");
        var overload = CreateModel(methodSignature: "public partial int Add(long a, long b)");

        Assert.NotEqual(HintNameFactory.Create(first), HintNameFactory.Create(overload));
    }

    [Fact]
    public void Create_SameModelTwice_YieldsSameName()
    {
        // Two distinct instances with identical content must map to the same hint name.
        string first = HintNameFactory.Create(CreateModel());
        string second = HintNameFactory.Create(CreateModel());

        Assert.Equal(first, second);
    }

    [Fact]
    public void Create_VeryLongNamespace_TruncatesNameToMaxLength()
    {
        var model = CreateModel(@namespace: new string('a', 300));

        string name = HintNameFactory.Create(model);

        Assert.True(name.Length <= 200, $"Hint name has {name.Length} characters: {name}");
        Assert.EndsWith(".g.cs", name, StringComparison.Ordinal);
        Assert.Matches(_allowedCharacters, name);
    }

    [Fact]
    public void Create_NonAsciiIdentifiers_ProducesAsciiOnlyName()
    {
        var model = CreateModel(@namespace: "Café", containingTypeName: "Ünïcode");

        string name = HintNameFactory.Create(model);

        Assert.Matches(_allowedCharacters, name);
        Assert.StartsWith("Caf_._n_code.Add_", name, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_TruncationAtSurrogatePair_NoLoneSurrogate()
    {
        // U+1D400 is a surrogate pair in UTF-16; the 200-character limit cuts the qualified name inside it.
        var model = CreateModel(@namespace: new string('a', 185) + "\U0001D400");

        string name = HintNameFactory.Create(model);

        Assert.True(name.Length <= 200, $"Hint name has {name.Length} characters: {name}");
        Assert.All(name, c => Assert.True(c < 128, $"Non-ASCII character U+{(int)c:X4} in hint name: {name}"));
        Assert.Matches(_allowedCharacters, name);
    }

    [Fact]
    public void Create_IsCultureInvariant()
    {
        var model = CreateModel(@namespace: "Istanbul.Title", containingTypeName: "Ilk", methodName: "Ii");
        string expected = HintNameFactory.Create(model);

        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo turkish = CultureInfo.GetCultureInfo("tr-TR");
            CultureInfo.CurrentCulture = turkish;
            CultureInfo.CurrentUICulture = turkish;

            Assert.Equal(expected, HintNameFactory.Create(model));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = original;
        }
    }
}

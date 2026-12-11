using SourceGenGuard.Emit;

namespace SourceGenGuard.Tests.Emit;

public class SignatureParserTests
{
    private static readonly string[] _modifiers =
    {
        "public", "private", "protected", "internal", "static", "virtual", "override", "abstract", "sealed", "new", "readonly", "unsafe",
    };

    private static readonly string[] _returnTypes =
    {
        "void",
        "int",
        "string?",
        "int[]",
        "int[,]",
        "(int a, string b)",
        "(int, (string, long))",
        "Task<List<int>>",
        "Task<(int Id, string Name)>",
        "Dictionary<string, (int, int)>",
        "IEnumerable<IList<int>>?",
        "delegate*<int, void>",
        "delegate*<(int, int), Task<int>>",
        "Func<int, Task<bool>>",
    };

    private static readonly string[] _typeParameterLists =
    {
        "",
        "<T>",
        "<T, U>",
        "<T, U, V>",
    };

    private static readonly string[] _constraints =
    {
        "",
        " where T : class",
        " where T : new()",
        " where T : IEnumerable<(int, int)>",
        " where T : IComparable<T>",
    };

    [Theory]
    [InlineData("public partial (int a, string b) Get(int x)", "(int a, string b)", "Get")]
    [InlineData("public partial Task<List<int>> Load<T>(T x) where T : class", "Task<List<int>>", "Load")]
    [InlineData("internal static partial void M()", "void", "M")]
    [InlineData("public partial delegate*<int, void> Pick(int x)", "delegate*<int, void>", "Pick")]
    [InlineData("public partial Dictionary<string, (int, int)> Map<TKey, TValue>(TKey k, (int, int) p) where TKey : notnull", "Dictionary<string, (int, int)>", "Map")]
    [InlineData("public partial void Run<T>(T x) where T : new()", "void", "Run")]
    [InlineData("public partial void Run<T>(T x) where T : IEnumerable<(int, int)>", "void", "Run")]
    [InlineData("public partial void Nest<T>(T x) where T : IDictionary<string, List<int>>", "void", "Nest")]
    [InlineData("public partial void Where(int where)", "void", "Where")]
    [InlineData("public partial void Keep<T>(T where) where T : class", "void", "Keep")]
    public void Split_ReturnsReturnTypeAndName(string signature, string expectedReturnType, string expectedName)
    {
        SignatureParser.Split(signature, out string returnType, out string methodName);

        Assert.Equal(expectedReturnType, returnType);
        Assert.Equal(expectedName, methodName);
    }

    [Fact]
    public void Split_RandomSignatures_RoundTripNameAndReturnType()
    {
        var random = new Random(42);

        for (int i = 0; i < 500; i++)
        {
            string signature = CreateSignature(random, out string expectedReturnType, out string expectedName);

            SignatureParser.Split(signature, out string returnType, out string methodName);

            Assert.True(
                expectedReturnType == returnType && expectedName == methodName,
                $"Signature: {signature}\nExpected: ({expectedReturnType}, {expectedName})\nActual: ({returnType}, {methodName})");
        }
    }

    /// <summary>
    /// Builds a rendered-style signature (single spaces, no attributes or defaults) from random building blocks.
    /// </summary>
    private static string CreateSignature(Random random, out string returnType, out string methodName)
    {
        var modifiers = new List<string>();
        foreach (string modifier in _modifiers)
        {
            if (random.Next(4) == 0)
            {
                modifiers.Add(modifier);
            }
        }

        // 'partial' is always present in the generated signature; its position among the modifiers varies.
        modifiers.Insert(random.Next(modifiers.Count + 1), "partial");

        returnType = _returnTypes[random.Next(_returnTypes.Length)];
        methodName = "M" + random.Next(1000, 100000).ToString(System.Globalization.CultureInfo.InvariantCulture);

        string typeParameters = _typeParameterLists[random.Next(_typeParameterLists.Length)];
        string constraint = typeParameters.Length > 0 ? _constraints[random.Next(_constraints.Length)] : string.Empty;

        int parameterCount = random.Next(5);
        var parameters = new List<string>();
        for (int p = 0; p < parameterCount; p++)
        {
            string type = _returnTypes[random.Next(_returnTypes.Length)];
            if (type == "void")
            {
                type = "int";
            }

            parameters.Add(type + " p" + p.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        return string.Join(" ", modifiers) + " " + returnType + " " + methodName + typeParameters
            + "(" + string.Join(", ", parameters) + ")" + constraint;
    }
}

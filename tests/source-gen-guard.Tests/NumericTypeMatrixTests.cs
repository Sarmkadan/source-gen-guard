using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SourceGenGuard.Tests;

public class NumericTypeMatrixTests
{
    private static readonly string[] _numericKeywords =
    {
        "sbyte", "byte", "short", "ushort", "int", "uint", "long", "ulong", "float", "double", "decimal",
    };

    private static readonly Dictionary<string, Type> _clrTypes = new()
    {
        ["int"] = typeof(int),
        ["uint"] = typeof(uint),
        ["decimal"] = typeof(decimal),
        ["double"] = typeof(double),
    };

    public static IEnumerable<object[]> NumericTypes()
    {
        foreach (string keyword in _numericKeywords)
        {
            yield return new object[] { keyword };
            yield return new object[] { keyword + "?" };
        }
    }

    [Theory]
    [MemberData(nameof(NumericTypes))]
    public void Positive_AndRange_CompileWithoutWarnings_ForEveryNumericType(string type)
    {
        var (output, _, _) = GeneratorTestHelper.Run(BuildSource(type));

        var generatedTrees = output.SyntaxTrees
            .Where(tree => tree.FilePath.EndsWith(".g.cs", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(generatedTrees);

        var problems = output.GetDiagnostics()
            .Where(d => d.Location.SourceTree is { } tree && generatedTrees.Contains(tree))
            .Where(d => d.Severity == DiagnosticSeverity.Warning || d.Severity == DiagnosticSeverity.Error)
            .Select(d => d.ToString())
            .ToList();

        Assert.True(problems.Count == 0,
            "Expected no warnings or errors in generated code for " + type + " but got:\n" + string.Join("\n", problems));
    }

    [Theory]
    [InlineData("byte?")]
    [InlineData("ushort?")]
    [InlineData("uint?")]
    [InlineData("ulong?")]
    public void Positive_NullableUnsigned_EmitsEqualityCheck(string type)
    {
        var (_, runResult, _) = GeneratorTestHelper.Run(BuildSource(type));
        string guard = Assert.Single(runResult.Results[0].GeneratedSources
            .Where(s => s.HintName.StartsWith("Demo.Svc.M_", StringComparison.Ordinal)))
            .SourceText.ToString();

        Assert.Contains("if (@a == 0)", guard);
        Assert.DoesNotContain("@a <= 0", guard);
    }

    [Theory]
    [InlineData("int")]
    [InlineData("uint")]
    [InlineData("decimal")]
    [InlineData("double?")]
    public void RuntimeMatrix_ThrowsOnBadValues_AndAcceptsValidOnes(string type)
    {
        Assembly assembly = CompileAndLoad(BuildSource(type));
        Type underlying = _clrTypes[type.TrimEnd('?')];
        bool nullable = type.EndsWith("?", StringComparison.Ordinal);

        Type service = assembly.GetType("Demo.Svc", throwOnError: true)!;
        object instance = Activator.CreateInstance(service)!;
        MethodInfo method = service.GetMethod("M", BindingFlags.Public | BindingFlags.Instance)!;

        object zero = Convert.ChangeType(0, underlying);
        object one = Convert.ChangeType(1, underlying);
        object fifty = Convert.ChangeType(50, underlying);
        object hundred = Convert.ChangeType(100, underlying);
        object hundredAndOne = Convert.ChangeType(101, underlying);

        var nonPositiveA = Assert.IsType<ArgumentOutOfRangeException>(Invoke(method, instance, zero, fifty));
        Assert.Equal("a", nonPositiveA.ParamName);

        var outOfRangeB = Assert.IsType<ArgumentOutOfRangeException>(Invoke(method, instance, one, hundredAndOne));
        Assert.Equal("b", outOfRangeB.ParamName);

        Assert.Null(Invoke(method, instance, one, hundred));

        if (nullable)
        {
            Assert.Null(Invoke(method, instance, null, null));
        }
    }

    private static string BuildSource(string type)
    {
        return @"
using SourceGenGuard;

namespace Demo
{
    public partial class Svc
    {
        [Guarded]
        public partial void M([Positive] " + type + @" a, [Range(1, 100)] " + type + @" b);

        private void MCore(" + type + @" a, " + type + @" b) { }
    }
}";
    }

    private static Assembly CompileAndLoad(string source)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName: "Matrix_" + Guid.NewGuid().ToString("N"),
            syntaxTrees: new[] { GeneratorTestHelper.ParseTree(source) },
            references: GeneratorTestHelper.References,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        var driver = GeneratorTestHelper.CreateDriver(trackSteps: false);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);

        using var stream = new MemoryStream();
        var emitResult = outputCompilation.Emit(stream);
        Assert.True(emitResult.Success,
            "Emit failed:\n" + string.Join("\n", emitResult.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));

        return Assembly.Load(stream.ToArray());
    }

    private static Exception? Invoke(MethodInfo method, object instance, object? a, object? b)
    {
        try
        {
            method.Invoke(instance, new[] { a, b });
            return null;
        }
        catch (TargetInvocationException ex)
        {
            return ex.InnerException;
        }
    }
}

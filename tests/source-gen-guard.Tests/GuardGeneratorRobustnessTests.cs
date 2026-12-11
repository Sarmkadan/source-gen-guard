using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;

namespace SourceGenGuard.Tests;

/// <summary>
/// Verifies that <see cref="GuardGenerator"/> stays alive on malformed input, cancellation and large declarations.
/// A generator exception surfaces as CS8785 and disables all generated code, so these paths must not throw.
/// </summary>
public class GuardGeneratorRobustnessTests
{
    private const string _generatorFailedDuringInitialization = "CS8784";
    private const string _generatorFailedDuringGeneration = "CS8785";

    [Fact]
    public void RunGenerators_WithCanceledToken_ThrowsOperationCanceled()
    {
        const string source = @"
using SourceGenGuard;

public partial class C
{
    [Guarded]
    public partial void M([NotNull] string s);
}";
        var compilation = GeneratorTestHelper.CreateCompilation(source);
        GeneratorDriver driver = GeneratorTestHelper.CreateDriver(trackSteps: false);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            driver.RunGeneratorsAndUpdateCompilation(compilation, out _, out _, cts.Token));
    }

    [Theory]
    [InlineData("[Guarded] public partial void M([NotNull] string")]
    [InlineData("[Guarded] public partial void M([Range(] int x);")]
    [InlineData("[Guarded] public partial void ([NotNull] string s);")]
    [InlineData("[Guarded] partial void M([NotNull] string s, [NotNull] string s);")]
    [InlineData("[Guarded] public partial void M([Range(1, \"x\")] int x);")]
    [InlineData("[Guarded] public C([NotNull] string s)")]
    public void IncompleteSource_DoesNotProduceCS8785(string member)
    {
        string source = "using SourceGenGuard;\n\npublic partial class C\n{\n    " + member + "\n}\n";

        var (_, runResult, generatorDiagnostics) = GeneratorTestHelper.Run(source);

        Assert.DoesNotContain(generatorDiagnostics, d => d.Id is _generatorFailedDuringGeneration or _generatorFailedDuringInitialization);
        Assert.Null(runResult.Results[0].Exception);
    }

    [Fact]
    public void HugeMethod_200Parameters_GeneratesSingleFile()
    {
        var guardedParameters = new StringBuilder();
        var coreParameters = new StringBuilder();
        for (int i = 0; i < 200; i++)
        {
            string name = "p" + i.ToString(CultureInfo.InvariantCulture);
            if (i > 0)
            {
                guardedParameters.Append(", ");
                coreParameters.Append(", ");
            }

            guardedParameters.Append("[NotNull] string ").Append(name);
            coreParameters.Append("string ").Append(name);
        }

        string source = "using SourceGenGuard;\n\npublic partial class C\n{\n" +
            "    [Guarded]\n    public partial void M(" + guardedParameters + ");\n" +
            "    private void MCore(" + coreParameters + ") { }\n}\n";

        var (outputCompilation, runResult, _) = GeneratorTestHelper.Run(source);

        var guardedFiles = runResult.Results[0].GeneratedSources
            .Where(s => !s.HintName.EndsWith(GuardGenerator.AttributesHintName, StringComparison.Ordinal))
            .ToList();
        Assert.Single(guardedFiles);

        var errors = outputCompilation.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" + string.Join("\n", errors.Select(d => d.ToString())));
    }
}

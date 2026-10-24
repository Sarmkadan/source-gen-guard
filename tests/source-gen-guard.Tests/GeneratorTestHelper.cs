using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SourceGenGuard.Tests;

/// <summary>
/// Drives <see cref="GuardGenerator"/> through <see cref="CSharpGeneratorDriver"/>
/// and returns the resulting compilation, run result and generator diagnostics.
/// </summary>
internal static class GeneratorTestHelper
{
    private static readonly ImmutableArray<MetadataReference> _references = LoadReferences();

    /// <summary>
    /// Gets the metadata references (the test host's trusted platform assemblies) used when
    /// compiling test sources, so other tests can build compilations against the same BCL.
    /// </summary>
    public static ImmutableArray<MetadataReference> References => _references;

    /// <summary>
    /// Runs the <see cref="GuardGenerator"/> on the given C# source.
    /// </summary>
    /// <param name="source">C# source of the test compilation.</param>
    /// <param name="trackSteps">Whether the driver tracks incremental generator steps.</param>
    /// <returns>
    /// The output compilation (with generated sources added), the driver run result,
    /// and the diagnostics reported while running the generator.
    /// </returns>
    public static (Compilation OutputCompilation, GeneratorDriverRunResult RunResult, ImmutableArray<Diagnostic> GeneratorDiagnostics) Run(
        string source,
        bool trackSteps = false)
    {
        var (outputCompilation, _, runResult, generatorDiagnostics) =
            RunWithDriver(CreateCompilation(source), trackSteps);

        return (outputCompilation, runResult, generatorDiagnostics);
    }

    /// <summary>
    /// Runs the <see cref="GuardGenerator"/> on an existing compilation and also returns the driver,
    /// so the caller can run it again against a modified compilation (incremental re-runs).
    /// </summary>
    /// <param name="compilation">The input compilation, without generated sources.</param>
    /// <param name="trackSteps">Whether the driver tracks incremental generator steps.</param>
    /// <returns>
    /// The output compilation, the driver after this run, the driver run result,
    /// and the diagnostics reported while running the generator.
    /// </returns>
    public static (Compilation OutputCompilation, GeneratorDriver Driver, GeneratorDriverRunResult RunResult, ImmutableArray<Diagnostic> GeneratorDiagnostics) RunWithDriver(
        Compilation compilation,
        bool trackSteps)
    {
        GeneratorDriver driver = CreateDriver(trackSteps);

        driver = driver.RunGeneratorsAndUpdateCompilation(
            compilation,
            out var outputCompilation,
            out var generatorDiagnostics);

        return (outputCompilation, driver, driver.GetRunResult(), generatorDiagnostics);
    }

    /// <summary>
    /// Creates a compilation of <paramref name="source"/> with the shared BCL references and nullable enabled.
    /// Each call parses the text again, so two calls yield distinct syntax trees with identical content.
    /// </summary>
    /// <param name="source">C# source of the test compilation.</param>
    public static CSharpCompilation CreateCompilation(string source)
    {
        return CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: new[] { ParseTree(source) },
            references: _references,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));
    }

    /// <summary>
    /// Parses C# source with the language version the test compilations use.
    /// </summary>
    /// <param name="source">C# source text.</param>
    public static SyntaxTree ParseTree(string source)
    {
        return CSharpSyntaxTree.ParseText(
            source,
            CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest));
    }

    /// <summary>
    /// Creates a driver that runs only <see cref="GuardGenerator"/>.
    /// </summary>
    /// <param name="trackSteps">Whether the driver tracks incremental generator steps.</param>
    public static GeneratorDriver CreateDriver(bool trackSteps)
    {
        return CSharpGeneratorDriver.Create(
            new[] { new GuardGenerator().AsSourceGenerator() },
            driverOptions: new GeneratorDriverOptions(
                IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: trackSteps));
    }

    /// <summary>
    /// Returns the text of the first generated source whose hint name ends with <paramref name="hintNameSuffix"/>.
    /// </summary>
    /// <param name="result">The run result to search.</param>
    /// <param name="hintNameSuffix">The hint name suffix, for example <c>Attributes.g.cs</c>.</param>
    /// <exception cref="InvalidOperationException">No generated source matches the suffix.</exception>
    public static string GetGeneratedSource(GeneratorDriverRunResult result, string hintNameSuffix)
    {
        var generated = result.Results
            .SelectMany(runResult => runResult.GeneratedSources)
            .FirstOrDefault(source => source.HintName.EndsWith(hintNameSuffix, StringComparison.Ordinal));

        if (generated.HintName is null)
        {
            var available = string.Join(", ", result.Results.SelectMany(r => r.GeneratedSources).Select(s => s.HintName));
            throw new InvalidOperationException(
                $"No generated source ends with '{hintNameSuffix}'. Generated: [{available}]");
        }

        return generated.SourceText.ToString();
    }

    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        var trustedAssemblies = (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty;

        return trustedAssemblies
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray();
    }
}

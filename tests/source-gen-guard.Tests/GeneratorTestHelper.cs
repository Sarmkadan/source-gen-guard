using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SourceGenGuard.Tests;

/// <summary>
/// Drives <see cref="GuardGenerator"/> through <see cref="CSharpGeneratorDriver"/>
/// and returns the resulting compilation and generated source trees.
/// </summary>
internal static class GeneratorTestHelper
{
    /// <summary>
    /// Runs the <see cref="GuardGenerator"/> on the given C# source and returns
    /// the output compilation together with the generated syntax trees.
    /// </summary>
    public static (Compilation OutputCompilation, ImmutableArray<GeneratedSourceResult> GeneratedSources) Run(string source)
    {
        var (outputCompilation, runResult) = RunDriver(source);

        return (outputCompilation, runResult.Results[0].GeneratedSources);
    }

    /// <summary>
    /// Runs the <see cref="GuardGenerator"/> on the given C# source and returns the diagnostics
    /// the generator itself reported (for example SGG0001..SGG0004). These are not part of the output compilation.
    /// </summary>
    public static ImmutableArray<Diagnostic> RunForDiagnostics(string source)
    {
        var (_, runResult) = RunDriver(source);

        return runResult.Diagnostics;
    }

    private static (Compilation OutputCompilation, GeneratorDriverRunResult runResult) RunDriver(string source)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(source);

        var references = new List<MetadataReference>
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Attribute).Assembly.Location),
        };

        // Add System.Runtime for net core
        var runtimeDir = System.IO.Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var systemRuntime = System.IO.Path.Combine(runtimeDir, "System.Runtime.dll");
        if (System.IO.File.Exists(systemRuntime))
            references.Add(MetadataReference.CreateFromFile(systemRuntime));

        var netstandard = System.IO.Path.Combine(runtimeDir, "netstandard.dll");
        if (System.IO.File.Exists(netstandard))
            references.Add(MetadataReference.CreateFromFile(netstandard));

        var systemCollections = System.IO.Path.Combine(runtimeDir, "System.Collections.dll");
        if (System.IO.File.Exists(systemCollections))
            references.Add(MetadataReference.CreateFromFile(systemCollections));

        var compilation = CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: new[] { syntaxTree },
            references: references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var generator = new GuardGenerator();

        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);

        return (outputCompilation, driver.GetRunResult());
    }
}

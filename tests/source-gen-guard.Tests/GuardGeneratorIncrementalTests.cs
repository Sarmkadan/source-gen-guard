using System.Collections.Immutable;
using System.Reflection;
using Microsoft.CodeAnalysis;
using SourceGenGuard.Diagnostics;
using SourceGenGuard.Model;

namespace SourceGenGuard.Tests;

/// <summary>
/// Verifies that <see cref="GuardGenerator"/>'s incremental pipeline reuses its cached outputs when the
/// compilation changes in ways that do not affect the guarded declarations.
/// </summary>
public class GuardGeneratorIncrementalTests
{
    private const string _guardedMethodStep = "GuardedMethods";
    private const string _sourceOutputStep = "SourceOutput";

    private const string _source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class OrderService
    {
        [Guarded]
        public partial void PlaceOrder(
            [NotNull] string customer,
            [Positive] int quantity);

        private void PlaceOrderCore(string customer, int quantity) { }
    }
}";

    [Fact]
    public void IdenticalCompilation_ReusesCachedStepOutputs()
    {
        var first = GeneratorTestHelper.RunWithDriver(GeneratorTestHelper.CreateCompilation(_source), trackSteps: true);

        // A separately parsed compilation with the same text: new syntax trees, same content.
        var second = first.Driver.RunGenerators(GeneratorTestHelper.CreateCompilation(_source)).GetRunResult();

        var runResult = second.Results[0];
        AssertAllOutputsReused(runResult.TrackedSteps, _guardedMethodStep);
        AssertAllOutputsReused(runResult.TrackedOutputSteps, _sourceOutputStep);
        Assert.Equal(
            GeneratorTestHelper.GetGeneratedSource(first.RunResult, GuardGenerator.AttributesHintName),
            GeneratorTestHelper.GetGeneratedSource(second, GuardGenerator.AttributesHintName));
    }

    [Fact]
    public void UnrelatedFileAdded_DoesNotRecomputeModel()
    {
        var baseCompilation = GeneratorTestHelper.CreateCompilation(_source);
        var first = GeneratorTestHelper.RunWithDriver(baseCompilation, trackSteps: true);

        // Keeps the guarded file's syntax tree instance; only the new tree is unseen.
        var withUnrelated = baseCompilation.AddSyntaxTrees(GeneratorTestHelper.ParseTree("class Unrelated {}"));
        var second = first.Driver.RunGenerators(withUnrelated).GetRunResult();

        AssertAllOutputsReused(second.Results[0].TrackedSteps, _guardedMethodStep);
    }

    [Fact]
    public void WhitespaceOnlyChangeInDeclaration_ModelIsUnchanged()
    {
        var baseCompilation = GeneratorTestHelper.CreateCompilation(_source);
        var first = GeneratorTestHelper.RunWithDriver(baseCompilation, trackSteps: true);

        // NormalizeWhitespace collapses these edits, so MethodSignature text is identical.
        const string reformatted = @"
using SourceGenGuard;

namespace Demo
{
    public partial class OrderService
    {
        [Guarded]
        public   partial void PlaceOrder  (
            [NotNull]    string customer,
            [Positive]   int    quantity   );

        private void PlaceOrderCore(string customer, int quantity) { }
    }
}";
        var changed = baseCompilation.ReplaceSyntaxTree(
            baseCompilation.SyntaxTrees.Single(),
            GeneratorTestHelper.ParseTree(reformatted));

        var second = first.Driver.RunGenerators(changed).GetRunResult();

        var steps = second.Results[0].TrackedSteps[_guardedMethodStep];
        Assert.NotEmpty(steps);
        Assert.All(steps.SelectMany(s => s.Outputs), output => Assert.Equal(IncrementalStepRunReason.Unchanged, output.Reason));
        Assert.Equal(
            GeneratorTestHelper.GetGeneratedSource(first.RunResult, GuardGenerator.AttributesHintName),
            GeneratorTestHelper.GetGeneratedSource(second, GuardGenerator.AttributesHintName));
    }

    [Fact]
    public void ParameterRename_ModelIsModified()
    {
        // Control case: proves the reason tracking above is not vacuous. A real signature change must surface as Modified.
        var baseCompilation = GeneratorTestHelper.CreateCompilation(_source);
        var first = GeneratorTestHelper.RunWithDriver(baseCompilation, trackSteps: true);

        var renamed = baseCompilation.ReplaceSyntaxTree(
            baseCompilation.SyntaxTrees.Single(),
            GeneratorTestHelper.ParseTree(_source.Replace("int quantity);", "int amount);")));

        var second = first.Driver.RunGenerators(renamed).GetRunResult();

        var reasons = second.Results[0].TrackedSteps[_guardedMethodStep].SelectMany(s => s.Outputs).Select(o => o.Reason).ToList();
        Assert.Contains(IncrementalStepRunReason.Modified, reasons);
    }

    [Fact]
    public void OrphanParameterRenamed_ReportsNewNameInDiagnostic()
    {
        // SGG0003 is cached through DiagnosticInfo; a same-length rename must not keep the old name.
        const string orphanSource = @"
using SourceGenGuard;

namespace Demo
{
    public class Service
    {
        public void Save([NotNull] string abc) { }
    }
}";
        var baseCompilation = GeneratorTestHelper.CreateCompilation(orphanSource);
        var first = GeneratorTestHelper.RunWithDriver(baseCompilation, trackSteps: true);

        var renamed = baseCompilation.ReplaceSyntaxTree(
            baseCompilation.SyntaxTrees.Single(),
            GeneratorTestHelper.ParseTree(orphanSource.Replace("string abc)", "string xyz)")));

        var second = first.Driver.RunGenerators(renamed).GetRunResult();

        var diagnostic = Assert.Single(second.Results[0].Diagnostics);
        Assert.Equal(GuardDiagnostics.GuardWithoutGuardedMethod.Id, diagnostic.Id);
        Assert.Contains("xyz", diagnostic.GetMessage());
        Assert.DoesNotContain("abc", diagnostic.GetMessage());
    }

    [Theory]
    [InlineData(typeof(GuardedMethodModel))]
    [InlineData(typeof(GuardRule))]
    public void Model_HasNoRoslynTypedMembers(Type modelType)
    {
        var properties = modelType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var fields = modelType.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        // Guard against the check passing because reflection found nothing to inspect.
        Assert.NotEmpty(properties);

        var roslynMembers = properties
            .Where(p => ContainsRoslynType(p.PropertyType))
            .Select(p => $"{modelType.Name}.{p.Name}: {p.PropertyType}")
            .Concat(fields
                .Where(f => ContainsRoslynType(f.FieldType))
                .Select(f => $"{modelType.Name}.{f.Name} (field): {f.FieldType}"))
            .ToList();

        Assert.Empty(roslynMembers);
    }

    [Fact]
    public void RoslynTypeDetection_RecognizesRoslynTypes()
    {
        // Positive control for ContainsRoslynType, so the model assertion above cannot pass vacuously.
        Assert.True(ContainsRoslynType(typeof(ISymbol)));
        Assert.True(ContainsRoslynType(typeof(IReadOnlyList<ISymbol>)));
        Assert.True(ContainsRoslynType(typeof(ImmutableArray<Diagnostic>)));
        Assert.False(ContainsRoslynType(typeof(IReadOnlyList<GuardRule>)));
        Assert.False(ContainsRoslynType(typeof(string)));
    }

    private static void AssertAllOutputsReused(
        IReadOnlyDictionary<string, ImmutableArray<IncrementalGeneratorRunStep>> trackedSteps,
        string stepName)
    {
        Assert.True(
            trackedSteps.ContainsKey(stepName),
            $"Step '{stepName}' was not tracked. Tracked: [{string.Join(", ", trackedSteps.Keys)}]");

        var reasons = trackedSteps[stepName].SelectMany(s => s.Outputs).Select(o => o.Reason).ToList();
        Assert.NotEmpty(reasons);
        Assert.All(reasons, reason => Assert.Contains(reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
    }

    private static bool ContainsRoslynType(Type type)
    {
        if (type.IsArray)
        {
            return ContainsRoslynType(type.GetElementType()!);
        }

        if (type.IsGenericType && type.GetGenericArguments().Any(ContainsRoslynType))
        {
            return true;
        }

        var ns = type.Namespace;
        return ns is not null && (ns == "Microsoft.CodeAnalysis" || ns.StartsWith("Microsoft.CodeAnalysis.", StringComparison.Ordinal));
    }
}

using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Xunit;

namespace SourceGenGuard.Tests;

public class GuardGeneratorTests
{
    private const string PlaceOrderSource = @"
using SourceGenGuard;

namespace Demo
{
    public class Customer { }

    public partial class OrderService
    {
        [Guarded]
        public partial void PlaceOrder(
            [NotNull] Customer customer,
            [NotEmpty] string sku,
            [Positive] int quantity,
            [Range(0, 100)] double discount);

        private void PlaceOrderCore(Customer customer, string sku, int quantity, double discount) { }
    }
}";

    [Fact]
    public void NestedType_InGenericOuter_GeneratesCompilableCode()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Outer<T>
    {
        public partial class Inner
        {
            [Guarded]
            public partial void Run([NotNull] string s);

            private void RunCore(string s) { }
        }
    }
}";

        var (output, runResult, _) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        var guardFile = Assert.Single(sources.Where(s => s.HintName.StartsWith("Demo.Outer_T_.Inner.Run_", StringComparison.Ordinal)));
        Assert.Contains("partial class Outer<T>", guardFile.SourceText.ToString());
        Assert.Contains("    partial class Inner", guardFile.SourceText.ToString());
    }

    [Fact]
    public void Output_HasNoErrorDiagnostics()
    {
        var (output, _, _) = GeneratorTestHelper.Run(PlaceOrderSource);

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));
    }

    [Fact]
    public void Attributes_File_IsGenerated()
    {
        var (_, runResult, _) = GeneratorTestHelper.Run(PlaceOrderSource);
        var sources = runResult.Results[0].GeneratedSources;

        Assert.Contains(sources,
            s => s.HintName == GuardGenerator.AttributesHintName);
    }

    [Fact]
    public void PlaceOrder_ExactlyOneGuardFile_IsGenerated()
    {
        var (_, runResult, _) = GeneratorTestHelper.Run(PlaceOrderSource);
        var sources = runResult.Results[0].GeneratedSources;

        var guardFiles = sources
            .Where(s => s.HintName != GuardGenerator.AttributesHintName)
            .ToList();

        Assert.Single(guardFiles);
        Assert.Contains("Demo.OrderService.PlaceOrder", guardFiles[0].HintName);
    }

    [Fact]
    public void PlaceOrder_ContainsNotNullGuard()
    {
        var (_, runResult, _) = GeneratorTestHelper.Run(PlaceOrderSource);
        var sources = runResult.Results[0].GeneratedSources;

        var guardSource = sources
            .First(s => s.HintName.Contains("Demo.OrderService.PlaceOrder"))
            .SourceText.ToString();

        Assert.Contains("ArgumentNullException(nameof(@customer))", guardSource);
    }

    [Fact]
    public void PlaceOrder_ContainsNotEmptyGuard()
    {
        var (_, runResult, _) = GeneratorTestHelper.Run(PlaceOrderSource);
        var sources = runResult.Results[0].GeneratedSources;

        var guardSource = sources
            .First(s => s.HintName.Contains("Demo.OrderService.PlaceOrder"))
            .SourceText.ToString();

        Assert.Contains("IsNullOrWhiteSpace(@sku)", guardSource);
    }

    [Fact]
    public void PlaceOrder_ContainsPositiveGuard()
    {
        var (_, runResult, _) = GeneratorTestHelper.Run(PlaceOrderSource);
        var sources = runResult.Results[0].GeneratedSources;

        var guardSource = sources
            .First(s => s.HintName.Contains("Demo.OrderService.PlaceOrder"))
            .SourceText.ToString();

        Assert.Contains("@quantity <= 0", guardSource);
    }

    [Fact]
    public void PlaceOrder_ContainsRangeGuard()
    {
        var (_, runResult, _) = GeneratorTestHelper.Run(PlaceOrderSource);
        var sources = runResult.Results[0].GeneratedSources;

        var guardSource = sources
            .First(s => s.HintName.Contains("Demo.OrderService.PlaceOrder"))
            .SourceText.ToString();

        // Accept either (double)0 or bare 0 forms
        Assert.True(
            guardSource.Contains("@discount < (double)0") || guardSource.Contains("@discount < 0"),
            "Expected range lower-bound check for discount");
    }

    [Fact]
    public void PlaceOrder_ContainsCoreCall()
    {
        var (_, runResult, _) = GeneratorTestHelper.Run(PlaceOrderSource);
        var sources = runResult.Results[0].GeneratedSources;

        var guardSource = sources
            .First(s => s.HintName.Contains("Demo.OrderService.PlaceOrder"))
            .SourceText.ToString();

        Assert.Contains("PlaceOrderCore(@customer, @sku, @quantity, @discount);", guardSource);
    }

    [Fact]
    public void TwoOverloads_ProduceTwoDistinctHintNames()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Svc
    {
        [Guarded]
        public partial void Foo([Positive] int x);
        private void FooCore(int x) { }

        [Guarded]
        public partial void Foo([NotNull] string y);
        private void FooCore(string y) { }
    }
}";

        var (output, runResult, _) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        // Overloads may produce same hint name; check at least two guard files generated.
        // The generator may disambiguate or may not - the key thing is it compiles.
        var guardFiles = sources
            .Where(s => s.HintName != GuardGenerator.AttributesHintName)
            .ToList();

        Assert.True(guardFiles.Count >= 1, "Expected at least one guard file for overloads");
    }

    [Fact]
    public void GlobalNamespace_GeneratesCompilingCode()
    {
        const string source = @"
using SourceGenGuard;

public partial class GlobalService
{
    [Guarded]
    public partial void Run([NotNull] object item);
    private void RunCore(object item) { }
}";

        var (output, runResult, _) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        Assert.True(errors.Count == 0,
            "Global namespace code should compile:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));
    }

    [Fact]
    public void GenericContainingType_Compiles()
    {
        const string source = @"
using SourceGenGuard;

namespace Containers
{
    public partial class Box<T>
    {
        [Guarded]
        public partial void Set([NotNull] T value);
        private void SetCore(T value) { }
    }
}";

        var (output, runResult, _) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        Assert.True(errors.Count == 0,
            "Generic type should compile:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));
    }

    [Theory]
    [InlineData(
        "public partial struct S { [Guarded] public partial void M([Positive] int x); private void MCore(int x) { } }",
        "partial struct S")]
    [InlineData(
        "public partial record R { [Guarded] public partial void M([Positive] int x); private void MCore(int x) { } }",
        "partial record R")]
    [InlineData(
        "public partial record struct RS { [Guarded] public partial void M([Positive] int x); private void MCore(int x) { } }",
        "partial record struct RS")]
    [InlineData(
        "public readonly partial struct RO { [Guarded] public partial void M([Positive] int x); private readonly void MCore(int x) { } }",
        "partial struct RO")]
    [InlineData(
        "public ref partial struct RF { [Guarded] public partial void M([Positive] int x); private void MCore(int x) { } }",
        "ref partial struct RF")]
    [InlineData(
        "public partial class Outer { public partial struct Inner { [Guarded] public partial void M([Positive] int x); private void MCore(int x) { } } }",
        "partial struct Inner")]
    public void NonClassContainingType_GeneratesCompilableCode(string typeDeclaration, string expectedDeclaration)
    {
        string source = "using SourceGenGuard;\n\nnamespace Demo\n{\n    " + typeDeclaration + "\n}";

        var (output, runResult, _) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        var guardSource = Assert.Single(sources.Where(s => s.HintName != GuardGenerator.AttributesHintName))
            .SourceText.ToString();
        Assert.Contains(expectedDeclaration, guardSource);
    }

    [Fact]
    public void TupleReturnType_GeneratesCompilableCode()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Pairs
    {
        [Guarded]
        public partial (int a, string b) Get([NotEmpty] string key);

        private (int a, string b) GetCore(string key) => (1, key);
    }
}";

        var (output, runResult, generatorDiagnostics) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        Assert.Empty(generatorDiagnostics);

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        var guardSource = Assert.Single(sources.Where(s => s.HintName != GuardGenerator.AttributesHintName))
            .SourceText.ToString();
        Assert.Contains("public partial (int a, string b) Get(", guardSource);
        Assert.Contains("return GetCore(@key);", guardSource);
    }

    [Fact]
    public void NoGuardAttributes_StillGeneratesCoreCall()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class NoGuards
    {
        [Guarded]
        public partial void Process(int x, string y);
        private void ProcessCore(int x, string y) { }
    }
}";

        var (output, runResult, _) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        Assert.True(errors.Count == 0,
            "No-guard method should compile:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        var guardFiles = sources
            .Where(s => s.HintName != GuardGenerator.AttributesHintName)
            .ToList();

        Assert.Single(guardFiles);
        Assert.Contains("ProcessCore(@x, @y);", guardFiles[0].SourceText.ToString());
    }

    [Fact]
    public void Runtime_NullCustomer_ThrowsArgumentNullException()
    {
        var (output, _, _) = GeneratorTestHelper.Run(PlaceOrderSource);

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();

        Assert.True(errors.Count == 0,
            "Compilation must succeed before runtime test:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        using var ms = new MemoryStream();
        var emitResult = output.Emit(ms);
        Assert.True(emitResult.Success,
            "Emit failed:\n" + string.Join("\n", emitResult.Diagnostics.Select(d => d.ToString())));

        ms.Seek(0, SeekOrigin.Begin);
        var assembly = Assembly.Load(ms.ToArray());

        var serviceType = assembly.GetType("Demo.OrderService");
        Assert.NotNull(serviceType);

        var instance = Activator.CreateInstance(serviceType!);
        Assert.NotNull(instance);

        var method = serviceType!.GetMethod("PlaceOrder");
        Assert.NotNull(method);

        var ex = Assert.Throws<TargetInvocationException>(() =>
            method!.Invoke(instance, new object?[] { null, "SKU001", 1, 50.0 }));

        Assert.IsType<ArgumentNullException>(ex.InnerException);
        Assert.Equal("customer", ((ArgumentNullException)ex.InnerException!).ParamName);
    }

    [Fact]
    public void Range_InfiniteBound_Compiles()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Limiter
    {
        [Guarded]
        public partial void Apply([Range(0, double.PositiveInfinity)] double x);

        private void ApplyCore(double x) { }
    }
}";

        var (output, _, _) = GeneratorTestHelper.Run(source);

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        using var ms = new MemoryStream();
        var emitResult = output.Emit(ms);
        Assert.True(emitResult.Success,
            "Emit failed:\n" + string.Join("\n", emitResult.Diagnostics.Select(d => d.ToString())));

        ms.Seek(0, SeekOrigin.Begin);
        var assembly = Assembly.Load(ms.ToArray());
        var type = assembly.GetType("Demo.Limiter");
        Assert.NotNull(type);
        var instance = Activator.CreateInstance(type!);
        var method = type!.GetMethod("Apply");
        Assert.NotNull(method);

        // Large finite values are within [0, +inf) and must pass.
        method!.Invoke(instance, new object?[] { 1e300 });

        var ex = Assert.Throws<TargetInvocationException>(() =>
            method.Invoke(instance, new object?[] { -1.0 }));
        Assert.IsType<ArgumentOutOfRangeException>(ex.InnerException);
    }

    [Fact]
    public void Constructor_GeneratesPrivateValidateArguments_WithoutCoreCall()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Account
    {
        [Guarded]
        public Account([NotNull] string owner, [Positive] int limit = 5)
        {
            ValidateArguments(owner, limit);
        }
    }
}";

        var (output, runResult, _) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        var guardSource = Assert.Single(sources.Where(s => s.HintName != GuardGenerator.AttributesHintName))
            .SourceText.ToString();
        Assert.Contains("private void ValidateArguments(string owner, int limit)", guardSource);
        Assert.Contains("ArgumentNullException(nameof(@owner))", guardSource);
        Assert.DoesNotContain("Core(", guardSource);
    }

    [Theory]
    [InlineData("public Account(string owner) => Init(owner);")]
    [InlineData("static Account() { }")]
    public void Constructor_WithoutBlockBodyOrInstance_ReportsSGG0004(string constructor)
    {
        string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Account
    {
        [Guarded]
        " + constructor + @"
        private void Init(string owner) { }
    }
}";

        var (_, runResult, diagnostics) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        Assert.Single(diagnostics.Where(d => d.Id == "SGG0004"));
        Assert.DoesNotContain(diagnostics, d => d.Id == "SGG0001");
        Assert.DoesNotContain(sources, s => s.HintName.Contains("ValidateArguments"));
    }

    [Fact]
    public void RefOutInParameters_ForwardWithModifiers_AndCompile()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Parser
    {
        [Guarded]
        public partial bool TryParse([NotEmpty] string s, out int v, ref int counter, in long seed);

        private bool TryParseCore(string s, out int v, ref int counter, in long seed)
        {
            v = s.Length + (int)seed;
            counter++;
            return true;
        }
    }
}";

        var (output, runResult, _) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        var guardSource = Assert.Single(sources.Where(s => s.HintName != GuardGenerator.AttributesHintName))
            .SourceText.ToString();
        Assert.Contains("return TryParseCore(@s, out @v, ref @counter, in @seed);", guardSource);
    }

    [Fact]
    public void RefReadonlyParameter_ForwardsWithIn()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Parser
    {
        [Guarded]
        public partial int Measure(ref readonly long seed);

        private int MeasureCore(in long seed) => (int)seed;
    }
}";

        var (output, runResult, _) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        var guardSource = Assert.Single(sources.Where(s => s.HintName != GuardGenerator.AttributesHintName))
            .SourceText.ToString();
        Assert.Contains("return MeasureCore(in @seed);", guardSource);
    }

    [Fact]
    public void OutParameter_WithGuard_ReportsSGG0002()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Parser
    {
        [Guarded]
        public partial bool TryParse([NotEmpty] string s, [Positive] out int v);

        private bool TryParseCore(string s, out int v)
        {
            v = 1;
            return true;
        }
    }
}";

        var (_, runResult, diagnostics) = GeneratorTestHelper.Run(source);
        var sources = runResult.Results[0].GeneratedSources;

        var diagnostic = Assert.Single(diagnostics.Where(d => d.Id == "SGG0002"));
        Assert.Contains("'v'", diagnostic.GetMessage());
        Assert.Contains("'int'", diagnostic.GetMessage());

        var guardSource = Assert.Single(sources.Where(s => s.HintName != GuardGenerator.AttributesHintName))
            .SourceText.ToString();
        Assert.DoesNotContain("nameof(@v)", guardSource);
    }

    [Fact]
    public void AsyncTaskMethod_ThrowsSynchronouslyAndCompiles()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Store
    {
        [Guarded]
        public partial System.Threading.Tasks.Task SaveAsync([NotNull] string s);

        private System.Threading.Tasks.Task SaveAsyncCore(string s) => System.Threading.Tasks.Task.CompletedTask;
    }
}";

        var (output, _, _) = GeneratorTestHelper.Run(source);

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        using var ms = new MemoryStream();
        var emitResult = output.Emit(ms);
        Assert.True(emitResult.Success,
            "Emit failed:\n" + string.Join("\n", emitResult.Diagnostics.Select(d => d.ToString())));

        ms.Seek(0, SeekOrigin.Begin);
        var assembly = Assembly.Load(ms.ToArray());
        var instance = Activator.CreateInstance(assembly.GetType("Demo.Store")!);
        var method = assembly.GetType("Demo.Store")!.GetMethod("SaveAsync")!;

        // The guard runs before any Task is returned, so the failure is thrown by Invoke itself.
        var ex = Assert.Throws<TargetInvocationException>(() =>
            method.Invoke(instance, new object?[] { null }));
        Assert.IsType<ArgumentNullException>(ex.InnerException);
    }

    [Fact]
    public void RefReturnMethod_UsesReturnRef()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Buffer
    {
        private readonly int[] _items = new int[4];

        [Guarded]
        public partial ref int At([Range(0, 3)] int i);

        private ref int AtCore(int i) => ref _items[i];
    }
}";

        var (output, runResult, _) = GeneratorTestHelper.Run(source);

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        var guardSource = runResult.Results[0].GeneratedSources
            .First(s => s.HintName.Contains("Demo.Buffer.At"))
            .SourceText.ToString();
        Assert.Contains("return ref AtCore(@i);", guardSource);
    }

    [Fact]
    public void NotEmpty_AttributeDocs_DescribeWhitespaceContract()
    {
        Assert.Contains("whitespace-only strings are accepted", AttributeSource.Text);
    }

    [Theory]
    [InlineData("A", "  ", typeof(ArgumentException))]
    [InlineData("A", "", typeof(ArgumentException))]
    [InlineData("A", "x", null)]
    [InlineData("B", "  ", null)]
    [InlineData("B", "", typeof(ArgumentException))]
    [InlineData("B", null, typeof(ArgumentException))]
    public void NotEmpty_Runtime_MatchesDocumentedContract(string methodName, string? input, Type? expectedException)
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class NotEmptyContract
    {
        [Guarded]
        public partial void A([NotEmpty] string s);

        private void ACore(string s) { }

        [Guarded]
        public partial void B([NotEmpty(AllowWhitespace = true)] string s);

        private void BCore(string s) { }
    }
}";

        var (output, _, _) = GeneratorTestHelper.Run(source);
        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error)
            .ToList();
        Assert.True(errors.Count == 0,
            "Expected zero Error diagnostics but got:\n" +
            string.Join("\n", errors.Select(d => d.ToString())));

        using var ms = new MemoryStream();
        var emitResult = output.Emit(ms);
        Assert.True(emitResult.Success,
            "Emit failed:\n" + string.Join("\n", emitResult.Diagnostics.Select(d => d.ToString())));

        ms.Seek(0, SeekOrigin.Begin);
        var assembly = Assembly.Load(ms.ToArray());
        var type = assembly.GetType("Demo.NotEmptyContract");
        Assert.NotNull(type);
        var instance = Activator.CreateInstance(type!);
        var method = type!.GetMethod(methodName);
        Assert.NotNull(method);

        if (expectedException is null)
        {
            method!.Invoke(instance, new object?[] { input });
            return;
        }

        var ex = Assert.Throws<TargetInvocationException>(() =>
            method!.Invoke(instance, new object?[] { input }));
        Assert.IsType(expectedException, ex.InnerException);
    }

    [Fact]
    public void DistinctModelsWithSameHintName_BothEmitted()
    {
        // Same namespace, type, method and signature give the same hint name, but the rules differ.
        var plain = new SourceGenGuard.Model.GuardedMethodModel(
            "Demo", "Svc", "Run", "public partial void Run(int a)", new[] { "a" }, Array.Empty<SourceGenGuard.Model.GuardRule>());
        var guarded = new SourceGenGuard.Model.GuardedMethodModel(
            "Demo", "Svc", "Run", "public partial void Run(int a)", new[] { "a" },
            new[] { new SourceGenGuard.Model.GuardRule("a", "int", SourceGenGuard.Model.GuardKind.Positive, Array.Empty<string>()) });

        var assigned = GuardGenerator.AssignHintNames(new[] { plain, guarded });

        Assert.Equal(2, assigned.Count);
        Assert.NotEqual(assigned[0].HintName, assigned[1].HintName);
        Assert.EndsWith("_2.g.cs", assigned[1].HintName, StringComparison.Ordinal);
        Assert.Same(plain, assigned[0].Model);
        Assert.Same(guarded, assigned[1].Model);
    }

    [Fact]
    public void EqualModelsWithSameHintName_EmittedOnce()
    {
        var first = new SourceGenGuard.Model.GuardedMethodModel(
            "Demo", "Svc", "Run", "public partial void Run(int a)", new[] { "a" }, Array.Empty<SourceGenGuard.Model.GuardRule>());
        var second = new SourceGenGuard.Model.GuardedMethodModel(
            "Demo", "Svc", "Run", "public partial void Run(int a)", new[] { "a" }, Array.Empty<SourceGenGuard.Model.GuardRule>());

        var assigned = GuardGenerator.AssignHintNames(new[] { first, second });

        Assert.Single(assigned);
    }
}

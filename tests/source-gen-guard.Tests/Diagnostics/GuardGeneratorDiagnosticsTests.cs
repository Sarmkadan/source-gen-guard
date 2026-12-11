using Microsoft.CodeAnalysis;
using SourceGenGuard.Diagnostics;

namespace SourceGenGuard.Tests.Diagnostics;

/// <summary>
/// Verifies that every descriptor in <see cref="GuardDiagnostics"/> is reported by <see cref="GuardGenerator"/>
/// with the expected severity, message and location.
/// </summary>
public class GuardGeneratorDiagnosticsTests
{
    [Fact]
    public void SGG0001_NonPartialGuardedMethod_ReportsError()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public class Service
    {
        [Guarded]
        public void Foo([NotNull] object o) { }
    }
}";

        var (_, runResult, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.MethodMustBePartial.Id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("'Foo'", diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "public void Foo(", "Foo");

        // Only the attributes file is generated: no partial body is emitted for a non-partial method.
        var hintNames = runResult.Results[0].GeneratedSources.Select(s => s.HintName).ToList();
        Assert.Equal(new[] { GuardGenerator.AttributesHintName }, hintNames);
    }

    [Theory]
    [InlineData("public partial void Foo([NotEmpty] int n);", "NotEmpty", "n", "int")]
    [InlineData("public partial void Foo([Positive] string s);", "Positive", "s", "string")]
    [InlineData("public partial void Foo([NotNull] int n);", "NotNull", "n", "int")]
    public void SGG0002_IncompatibleGuard_ReportsError(string declaration, string attribute, string parameter, string type)
    {
        string source = GuardedMethodSource(declaration);

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.IncompatibleParameterType.Id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(
            $"[{attribute}] cannot be applied to parameter '{parameter}' of type '{type}'",
            diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, declaration, attribute);
    }

    [Theory]
    [InlineData("public partial void Foo([NotNull] int? n);")]
    [InlineData("public partial void Foo<T>([NotNull] T t);")]
    [InlineData("public partial void Foo([Range(1, 5)] decimal d);")]
    public void SGG0002_CompatibleGuard_IsNotReported(string declaration)
    {
        var (_, _, diagnostics) = GeneratorTestHelper.Run(GuardedMethodSource(declaration));

        Assert.DoesNotContain(diagnostics, d => d.Id == GuardDiagnostics.IncompatibleParameterType.Id);
    }

    [Fact]
    public void SGG0003_GuardOnNonGuardedMethod_ReportsWarning()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public class Service
    {
        public void Bar([NotNull] object o) { }
    }
}";

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.GuardWithoutGuardedMethod.Id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("'o'", diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "public void Bar(", "o");
    }

    [Fact]
    public void SGG0003_ParameterWithTwoGuards_ReportsOnce()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public class Service
    {
        public void Baz([NotNull, NotEmpty] string s) { }
    }
}";

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.GuardWithoutGuardedMethod.Id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Contains("'s'", diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "public void Baz(", "s");
    }

    [Fact]
    public void GuardOnImplementingPartialParameter_NoSGG0003()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Service
    {
        [Guarded]
        public partial void Foo(object o);

        public partial void Foo([NotNull] object o) { }
    }
}";

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        Assert.DoesNotContain(diagnostics, d => d.Id == GuardDiagnostics.GuardWithoutGuardedMethod.Id);
    }

    [Fact]
    public void LambdaParameterWithGuard_ReportsSGG0003()
    {
        const string source = @"
using System;
using SourceGenGuard;

namespace Demo
{
    public class Service
    {
        public Func<string, int> F = ([NotNull] string s) => 1;
    }
}";

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.GuardWithoutGuardedMethod.Id, diagnostic.Id);
        Assert.Contains("'s'", diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "public Func<string, int> F", "s");
    }

    [Fact]
    public void LocalFunctionWithGuard_ReportsSGG0003()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public class Service
    {
        public int Run()
        {
            int Local([NotNull] string s) => 1;
            return Local(""x"");
        }
    }
}";

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.GuardWithoutGuardedMethod.Id, diagnostic.Id);
        Assert.Contains("'s'", diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "int Local(", "s");
    }

    [Fact]
    public void UserTypeNamedGuardedInOtherNamespace_DoesNotCountAsGuarded()
    {
        const string source = @"
using SourceGenGuard;

namespace MyNs
{
    public class GuardedAttribute : System.Attribute { }
}

namespace Demo
{
    public class Service
    {
        [MyNs.Guarded]
        public void Bar([NotNull] object o) { }
    }
}";

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.GuardWithoutGuardedMethod.Id, diagnostic.Id);
        AssertReportedAt(diagnostic, source, "public void Bar(", "o");
    }

    [Fact]
    public void CorrectGuardedPartialMethod_ReportsNoDiagnostics()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Service
    {
        [Guarded]
        public partial void Foo([NotNull] object o);

        private void FooCore(object o) { }
    }
}";

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void SGG0004_ExpressionBodiedGuardedConstructor_ReportsError()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Account
    {
        private readonly string _owner;

        [Guarded]
        public Account(string owner) => _owner = owner;
    }
}";

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.ConstructorMustHaveBody.Id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("'Account'", diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "public Account(", "Account");
    }

    [Fact]
    public void SGG0009_UserValidateArgumentsWithSameTypes_ReportsErrorAndNoCollision()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Account
    {
        private void ValidateArguments(string s) { }

        [Guarded]
        public Account(string s) { ValidateArguments(s); }
    }
}";

        var (outputCompilation, _, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.ValidatorNameCollision.Id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(
            "Type 'Account' already declares ValidateArguments(string); rename it or remove [Guarded] from the constructor",
            diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "public Account(", "Account");
        Assert.DoesNotContain(outputCompilation.GetDiagnostics(), d => d.Id == "CS0111");
    }

    [Fact]
    public void SGG0009_UserValidateArgumentsWithDifferentTypes_ReportsNothingAndCompiles()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Account
    {
        private void ValidateArguments(int n) { }

        [Guarded]
        public Account(string s) { ValidateArguments(s); }
    }
}";

        var (outputCompilation, _, diagnostics) = GeneratorTestHelper.Run(source);

        Assert.DoesNotContain(diagnostics, d => d.Id == GuardDiagnostics.ValidatorNameCollision.Id);
        Assert.DoesNotContain(outputCompilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void SGG0010_GuardedConstructorWithThisInitializer_ReportsWarning()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Account
    {
        [Guarded]
        public Account(string owner) : this(owner, 0) { ValidateArguments(owner); }

        public Account(string owner, int n) { }
    }
}";

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.GuardAfterThisChain.Id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(
            "Guards on constructor of 'Account' run after the chained constructor; consider guarding the target constructor",
            diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "public Account(", "Account");
    }

    [Fact]
    public void SGG0010_GuardedConstructorWithBaseInitializer_ReportsNothing()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public class Base
    {
        public Base(string s) { }
    }

    public partial class Account : Base
    {
        [Guarded]
        public Account(string owner) : base(owner) { ValidateArguments(owner); }
    }
}";

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void SGG0005_RangeWithNaNBound_ReportsError()
    {
        string source = GuardedMethodSource("public partial void Foo([Range(double.NaN, 5)] double x);");

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.RangeBoundNotANumber.Id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("[Range] on parameter 'x' has a NaN bound; the range cannot be checked", diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "public partial void Foo(", "Range(double.NaN, 5)");
    }

    [Theory]
    [InlineData("[Range(-1, 10)] byte b", "Range(-1, 10)", "-1", "byte", "b")]
    [InlineData("[Range(0.5, 10)] int n", "Range(0.5, 10)", "0.5", "int", "n")]
    [InlineData("[Range(0, 1e40)] float f", "Range(0, 1e40)", "1E+40", "float", "f")]
    public void SGG0006_RangeBoundNotRepresentable_ReportsErrorAndSkipsRule(
        string parameter,
        string attributeText,
        string bound,
        string type,
        string name)
    {
        string source = GuardedMethodSource($"public partial void Foo({parameter});");

        var (_, runResult, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.RangeBoundNotRepresentable.Id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(
            $"Range bound {bound} cannot be represented as '{type}' for parameter '{name}'",
            diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "public partial void Foo(", attributeText);
    }

    [Fact]
    public void SGG0006_UnrepresentableByteBound_DoesNotEmitConstantConversion()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class Service
    {
        [Guarded]
        public partial void Foo([Range(-1, 10)] byte b);

        private void FooCore(byte b) { }
    }
}";

        var (outputCompilation, _, diagnostics) = GeneratorTestHelper.Run(source);

        Assert.Single(diagnostics, d => d.Id == GuardDiagnostics.RangeBoundNotRepresentable.Id);
        Assert.DoesNotContain(outputCompilation.GetDiagnostics(), d => d.Id == "CS0221");
    }

    [Fact]
    public void SGG0006_RepresentableByteRange_ReportsNoDiagnostics()
    {
        string source = GuardedMethodSource("public partial void Foo([Range(0, 255)] byte b);");

        var (_, _, diagnostics) = GeneratorTestHelper.Run(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void SGG0007_RangeWithMinAboveMax_ReportsWarningAndKeepsRule()
    {
        string source = GuardedMethodSource("public partial void Foo([Range(10, 1)] int n);");

        var (_, runResult, diagnostics) = GeneratorTestHelper.Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(GuardDiagnostics.RangeMinGreaterThanMax.Id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(
            "[Range] on parameter 'n' has min 10 greater than max 1; every value would be rejected",
            diagnostic.GetMessage());
        AssertReportedAt(diagnostic, source, "public partial void Foo(", "Range(10, 1)");

        // The rule is still emitted: the guard rejects every value, which is what the warning reports.
        Assert.Contains(
            runResult.Results.SelectMany(r => r.GeneratedSources),
            s => s.SourceText.ToString().Contains("if (@n < (int)10 || @n > (int)1)", StringComparison.Ordinal));
    }

    /// <summary>
    /// Wraps a single <c>[Guarded]</c> method declaration in a partial class inside namespace <c>Demo</c>.
    /// </summary>
    private static string GuardedMethodSource(string declaration) => @"
using SourceGenGuard;

namespace Demo
{
    public partial class Service
    {
        [Guarded]
        " + declaration + @"
    }
}";

    /// <summary>
    /// Asserts that <paramref name="diagnostic"/> is located inside <paramref name="source"/>, on the line
    /// containing <paramref name="marker"/>, and that its span covers exactly <paramref name="expectedText"/>.
    /// </summary>
    private static void AssertReportedAt(Diagnostic diagnostic, string source, string marker, string expectedText)
    {
        Assert.True(diagnostic.Location.IsInSource, "Diagnostic location must be inside the test source.");

        FileLinePositionSpan span = diagnostic.Location.GetLineSpan();
        Assert.Equal(LineOf(source, marker), span.StartLinePosition.Line);

        string spanText = diagnostic.Location.SourceTree!.GetText().ToString(diagnostic.Location.SourceSpan);
        Assert.Equal(expectedText, spanText);
    }

    /// <summary>
    /// Returns the zero-based line index of the single line in <paramref name="source"/> that contains <paramref name="marker"/>.
    /// </summary>
    private static int LineOf(string source, string marker)
    {
        string[] lines = source.Split('\n');
        int index = Array.FindIndex(lines, line => line.Contains(marker, StringComparison.Ordinal));
        Assert.True(index >= 0, $"Marker '{marker}' was not found in the test source.");
        return index;
    }
}

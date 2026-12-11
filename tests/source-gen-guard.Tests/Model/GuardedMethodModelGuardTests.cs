using SourceGenGuard.Model;

namespace SourceGenGuard.Tests.Model;

public class GuardedMethodModelGuardTests
{
    private static GuardRule Rule(string parameterName = "quantity")
    {
        return new GuardRule(parameterName, "global::System.Int32", GuardKind.Positive, Array.Empty<string>());
    }

    private static GuardedMethodModel Create(
        string? ns = "Demo",
        string? containingTypeName = "OrderService",
        string? methodSignature = "public partial void PlaceOrder(int quantity)",
        IReadOnlyList<string>? parameterNames = null,
        IReadOnlyList<GuardRule>? rules = null)
    {
        return new GuardedMethodModel(
            ns!,
            containingTypeName!,
            "PlaceOrder",
            methodSignature!,
            parameterNames ?? new[] { "quantity" },
            rules ?? new[] { Rule() });
    }

    // --- containingTypeKinds ---

    [Fact]
    public void ContainingTypeKinds_CountMismatch_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new GuardedMethodModel(
            "Demo",
            "Outer+Inner",
            "PlaceOrder",
            "public partial void PlaceOrder(int quantity)",
            new[] { "quantity" },
            new[] { ParameterPassingMode.ByValue },
            new[] { Rule() },
            new[] { "class" }));
    }

    [Theory]
    [InlineData("enum")]
    [InlineData("")]
    public void ContainingTypeKinds_UnknownKind_ThrowsArgumentException(string kind)
    {
        Assert.Throws<ArgumentException>(() => new GuardedMethodModel(
            "Demo",
            "OrderService",
            "PlaceOrder",
            "public partial void PlaceOrder(int quantity)",
            new[] { "quantity" },
            new[] { ParameterPassingMode.ByValue },
            new[] { Rule() },
            new[] { kind }));
    }

    // --- parameterModifiers ---

    [Fact]
    public void ParameterModifiers_CountMismatch_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => new GuardedMethodModel(
            "Demo",
            "OrderService",
            "PlaceOrder",
            "public partial void PlaceOrder(int quantity)",
            new[] { "quantity" },
            Array.Empty<ParameterPassingMode>(),
            new[] { Rule() }));

        Assert.Equal("parameterModifiers", ex.ParamName);
    }

    // --- namespace ---

    [Fact]
    public void Namespace_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => Create(ns: null));

        Assert.Equal("namespace", ex.ParamName);
    }

    [Fact]
    public void Namespace_Empty_IsValidGlobalNamespace()
    {
        var model = Create(ns: string.Empty);

        Assert.Equal(string.Empty, model.Namespace);
    }

    // --- containingTypeName ---

    [Fact]
    public void ContainingTypeName_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => Create(containingTypeName: null));

        Assert.Equal("containingTypeName", ex.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    public void ContainingTypeName_EmptyOrWhitespace_ThrowsArgumentException(string containingTypeName)
    {
        var ex = Assert.Throws<ArgumentException>(() => Create(containingTypeName: containingTypeName));

        Assert.Equal("containingTypeName", ex.ParamName);
        Assert.StartsWith("Containing type name cannot be empty.", ex.Message, StringComparison.Ordinal);
    }

    // --- methodSignature ---

    [Fact]
    public void MethodSignature_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => Create(methodSignature: null));

        Assert.Equal("methodSignature", ex.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    [InlineData("public partial void PlaceOrder")]
    public void MethodSignature_EmptyWhitespaceOrWithoutParameterList_ThrowsArgumentException(string methodSignature)
    {
        var ex = Assert.Throws<ArgumentException>(() => Create(methodSignature: methodSignature));

        Assert.Equal("methodSignature", ex.ParamName);
        Assert.StartsWith("Method signature must contain a parameter list.", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MethodSignature_WithEmptyParameterList_IsValid()
    {
        var model = Create(methodSignature: "private void Validate()", parameterNames: Array.Empty<string>(), rules: Array.Empty<GuardRule>());

        Assert.Equal("private void Validate()", model.MethodSignature);
    }

    // --- rules ---

    [Fact]
    public void Rules_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new GuardedMethodModel("Demo", "OrderService", "PlaceOrder", "void PlaceOrder()", new[] { "quantity" }, null!));

        Assert.Equal("rules", ex.ParamName);
    }

    [Fact]
    public void Rules_ContainsNull_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => Create(rules: new GuardRule[] { Rule(), null! }));

        Assert.Equal("rules", ex.ParamName);
        Assert.StartsWith("Rules cannot contain null.", ex.Message, StringComparison.Ordinal);
    }

    // --- parameterNames ---

    [Fact]
    public void ParameterNames_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new GuardedMethodModel("Demo", "OrderService", "PlaceOrder", "void PlaceOrder()", null!, Array.Empty<GuardRule>()));

        Assert.Equal("parameterNames", ex.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\n")]
    public void ParameterNames_NullOrEmptyElement_ThrowsArgumentException(string name)
    {
        var ex = Assert.Throws<ArgumentException>(() => Create(parameterNames: new[] { "quantity", name }));

        Assert.Equal("parameterNames", ex.ParamName);
        Assert.StartsWith("Parameter names cannot be empty.", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParameterNames_NullElement_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() => Create(parameterNames: new string[] { null! }));

        Assert.Equal("parameterNames", ex.ParamName);
    }

    [Fact]
    public void ParameterNames_Duplicate_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            Create(parameterNames: new[] { "quantity", "quantity" }, rules: Array.Empty<GuardRule>()));

        Assert.Equal("parameterNames", ex.ParamName);
        Assert.StartsWith("Duplicate parameter name 'quantity'.", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ParameterNames_DuplicateDifferingOnlyInCase_IsValid()
    {
        // Duplicate detection is ordinal, so "Quantity" and "quantity" are distinct parameters.
        var model = Create(parameterNames: new[] { "quantity", "Quantity" }, rules: Array.Empty<GuardRule>());

        Assert.Equal(new[] { "quantity", "Quantity" }, model.ParameterNames);
    }

    // --- rule parameter names must be declared ---

    [Fact]
    public void Rules_ParameterNameNotInParameterNames_ThrowsArgumentExceptionNamingRules()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            Create(parameterNames: new[] { "customer" }, rules: new[] { Rule("quantity") }));

        Assert.Equal("rules", ex.ParamName);
        Assert.StartsWith("Rule parameter 'quantity' is not in parameterNames.", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Rules_ParameterNameDiffersOnlyInCase_ThrowsArgumentException()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            Create(parameterNames: new[] { "Quantity" }, rules: new[] { Rule("quantity") }));

        Assert.Equal("rules", ex.ParamName);
    }

    [Fact]
    public void Rules_AllParameterNamesDeclared_IsValid()
    {
        var model = Create(
            parameterNames: new[] { "customer", "quantity" },
            rules: new[] { Rule("quantity"), Rule("quantity"), Rule("customer") });

        Assert.Equal(3, model.Rules.Count);
    }

    // --- defensive copies ---

    [Fact]
    public void ParameterNames_MutatingSourceAfterConstruction_DoesNotChangeModel()
    {
        var source = new List<string> { "customer", "quantity" };
        var model = Create(parameterNames: source, rules: Array.Empty<GuardRule>());

        source[0] = "changed";
        source.Add("extra");

        Assert.Equal(new[] { "customer", "quantity" }, model.ParameterNames);
    }

    [Fact]
    public void Rules_MutatingSourceAfterConstruction_DoesNotChangeModel()
    {
        var source = new List<GuardRule> { Rule() };
        var model = Create(rules: source);

        source.Clear();

        Assert.Single(model.Rules);
    }

    [Fact]
    public void Collections_ReturnStableContents_NotTheCallerInstances()
    {
        var names = new List<string> { "quantity" };
        var rules = new List<GuardRule> { Rule() };
        var model = Create(parameterNames: names, rules: rules);

        Assert.NotSame(names, model.ParameterNames);
        Assert.NotSame(rules, model.Rules);
    }

    [Fact]
    public void Equality_ModelBuiltFromMutatedSource_EqualsFreshOne()
    {
        var names = new List<string> { "quantity" };
        var model = Create(parameterNames: names, rules: Array.Empty<GuardRule>());
        var fresh = Create(parameterNames: new[] { "quantity" }, rules: Array.Empty<GuardRule>());

        names[0] = "other";

        Assert.Equal(fresh, model);
        Assert.Equal(fresh.GetHashCode(), model.GetHashCode());
    }
}

/// <summary>
/// Checks that <see cref="GuardedMethodModelFactory"/> never hands the model constructor input it rejects:
/// a declaration the compiler rejects is skipped (no output, no exception).
/// </summary>
public class GuardedMethodModelFactoryValidityTests
{
    [Fact]
    public void DuplicateParameterName_IsSkippedWithoutException()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public partial class OrderService
    {
        [Guarded]
        public partial void PlaceOrder([Positive] int quantity, [Positive] int quantity);
    }
}";

        var (_, runResult, _) = GeneratorTestHelper.Run(source);

        // The driver captures generator exceptions instead of rethrowing them, so check for them explicitly.
        Assert.Null(runResult.Results[0].Exception);
        Assert.DoesNotContain(
            runResult.Results[0].GeneratedSources,
            generated => generated.SourceText.ToString().Contains("PlaceOrder", StringComparison.Ordinal));
    }

    [Fact]
    public void DuplicateParameterName_ConstructorIsSkippedWithoutException()
    {
        const string source = @"
using SourceGenGuard;

namespace Demo
{
    public class Order
    {
        [Guarded]
        public Order([Positive] int quantity, [Positive] int quantity)
        {
            ValidateArguments(quantity, quantity);
        }
    }
}";

        var (_, runResult, _) = GeneratorTestHelper.Run(source);

        // The driver captures generator exceptions instead of rethrowing them, so check for them explicitly.
        Assert.Null(runResult.Results[0].Exception);
        Assert.DoesNotContain(
            runResult.Results[0].GeneratedSources,
            generated => generated.SourceText.ToString().Contains("ValidateArguments", StringComparison.Ordinal));
    }
}

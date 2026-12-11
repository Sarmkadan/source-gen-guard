using SourceGenGuard.Model;

namespace SourceGenGuard.Tests.Model;

public class GuardedMethodModelEqualityTests
{
    private static GuardRule CreateRule(
        string parameterName = "quantity",
        string parameterType = "global::System.Int32",
        GuardKind kind = GuardKind.Positive,
        params string[] arguments)
    {
        return new GuardRule(parameterName, parameterType, kind, arguments);
    }

    private static GuardedMethodModel CreateModel(
        string ns = "Demo",
        string type = "OrderService",
        string sig = "public partial void PlaceOrder(Customer customer, int quantity)",
        string methodName = "PlaceOrder",
        string[]? parameterNames = null,
        bool isConstructor = false,
        params GuardRule[] rules)
    {
        return new GuardedMethodModel(
            ns,
            type,
            methodName,
            sig,
            parameterNames ?? new[] { "customer", "quantity" },
            rules,
            isConstructor);
    }

    // --- Equality ---

    [Fact]
    public void Equals_IdenticalModels_AreEqualWithEqualHashCodes()
    {
        var left = CreateModel(rules: new[] { CreateRule() });
        var right = CreateModel(rules: new[] { CreateRule() });

        Assert.True(left.Equals(right));
        Assert.True(right.Equals(left));
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    [Fact]
    public void Equals_ParameterModifiersDiffer_NotEqual()
    {
        const string signature = "public partial void Parse(string text, out int value)";
        var names = new[] { "text", "value" };
        var byValue = new GuardedMethodModel(
            "Demo", "OrderService", "Parse", signature, names,
            new[] { ParameterPassingMode.ByValue, ParameterPassingMode.ByValue }, Array.Empty<GuardRule>());
        var withOut = new GuardedMethodModel(
            "Demo", "OrderService", "Parse", signature, names,
            new[] { ParameterPassingMode.ByValue, ParameterPassingMode.Out }, Array.Empty<GuardRule>());

        Assert.NotEqual(byValue, withOut);
    }

    [Fact]
    public void Equals_DifferentNamespace_NotEqual()
    {
        var left = CreateModel(ns: "Demo");
        var right = CreateModel(ns: "Demo.Other");

        Assert.NotEqual(left, right);
    }

    [Fact]
    public void Equals_EmptyVersusGlobalNamespace_NotEqual()
    {
        // Namespace is compared ordinally; the empty string (global) is not normalized to "global".
        var empty = CreateModel(ns: string.Empty);
        var global = CreateModel(ns: "global");

        Assert.NotEqual(empty, global);
    }

    [Fact]
    public void Equals_NestedTypeSeparatorDiffers_NotEqual()
    {
        // Metadata-style nested name ("Outer+Inner") and source-style ("Outer.Inner") are different strings.
        var metadataStyle = CreateModel(type: "Outer+Inner");
        var sourceStyle = CreateModel(type: "Outer.Inner");

        Assert.NotEqual(metadataStyle, sourceStyle);
    }

    [Fact]
    public void Equals_MethodSignatureWhitespaceDiffers_NotEqual()
    {
        var single = CreateModel(sig: "public partial void PlaceOrder(Customer customer, int quantity)");
        var doubled = CreateModel(sig: "public partial void PlaceOrder(Customer  customer, int quantity)");

        Assert.NotEqual(single, doubled);
    }

    [Fact]
    public void Equals_RulesEqualByValueFromDistinctInstances_AreEqual()
    {
        var leftRules = new[] { CreateRule(kind: GuardKind.NotEmpty, arguments: new[] { "true" }) };
        var rightRules = new[] { CreateRule(kind: GuardKind.NotEmpty, arguments: new[] { "true" }) };

        Assert.NotSame(leftRules[0], rightRules[0]);

        var left = CreateModel(rules: leftRules);
        var right = CreateModel(rules: rightRules);

        Assert.True(left.Equals(right));
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
    }

    [Fact]
    public void Equals_RulesInDifferentOrder_NotEqual()
    {
        var first = CreateRule(parameterName: "customer", parameterType: "global::Demo.Customer", kind: GuardKind.NotNull);
        var second = CreateRule(parameterName: "quantity", arguments: new[] { "1", "10" }, kind: GuardKind.Range);

        var left = CreateModel(rules: new[] { first, second });
        var right = CreateModel(rules: new[] { second, first });

        Assert.NotEqual(left, right);
    }

    [Fact]
    public void Equals_RuleCountDiffers_NotEqual()
    {
        var rule = CreateRule();

        var one = CreateModel(rules: new[] { rule });
        var two = CreateModel(rules: new[] { rule, rule });

        Assert.NotEqual(one, two);
    }

    // --- Object-level contract ---

    [Fact]
    public void Equals_Null_ReturnsFalse()
    {
        var model = CreateModel(rules: new[] { CreateRule() });

        Assert.False(model.Equals((GuardedMethodModel?)null));
    }

    [Fact]
    public void Equals_ObjectOverload_EqualModel_ReturnsTrue()
    {
        var left = CreateModel(rules: new[] { CreateRule() });
        var right = CreateModel(rules: new[] { CreateRule() });

        Assert.True(left.Equals((object)right));
    }

    [Fact]
    public void Equals_ObjectOverload_DifferentModel_ReturnsFalse()
    {
        var left = CreateModel(ns: "Demo");
        var right = CreateModel(ns: "Other");

        Assert.False(left.Equals((object)right));
    }

    [Fact]
    public void Equals_ObjectOverload_NullOrUnrelatedType_ReturnsFalse()
    {
        var model = CreateModel();

        Assert.False(model.Equals((object?)null));
        Assert.False(model.Equals((object)"Demo"));
    }

    // --- Dictionary deduplication ---

    [Fact]
    public void Dictionary_EqualModels_CollapseToSingleEntry()
    {
        var map = new Dictionary<GuardedMethodModel, int>
        {
            [CreateModel(rules: new[] { CreateRule() })] = 1,
        };

        map[CreateModel(rules: new[] { CreateRule() })] = 2;

        Assert.Single(map);
        Assert.Equal(2, map[CreateModel(rules: new[] { CreateRule() })]);
    }

    // --- ParameterNames ---

    [Fact]
    public void Equals_DifferentParameterNames_NotEqual()
    {
        var left = CreateModel(parameterNames: new[] { "customer", "quantity" });
        var right = CreateModel(parameterNames: new[] { "customer", "count" });

        Assert.NotEqual(left, right);
    }

    // --- IsConstructor ---

    [Fact]
    public void Equals_IsConstructorToggled_NotEqual()
    {
        var method = CreateModel(isConstructor: false);
        var constructor = CreateModel(isConstructor: true);

        Assert.NotEqual(method, constructor);
    }

    // --- ContainingTypeKinds ---

    [Fact]
    public void Equals_ContainingTypeKindsDiffer_NotEqual()
    {
        var asStruct = new GuardedMethodModel(
            "Demo", "Money", "Add", "public partial void Add(int x)", new[] { "x" },
            new[] { ParameterPassingMode.ByValue }, Array.Empty<GuardRule>(), new[] { "struct" });
        var asClass = new GuardedMethodModel(
            "Demo", "Money", "Add", "public partial void Add(int x)", new[] { "x" },
            new[] { ParameterPassingMode.ByValue }, Array.Empty<GuardRule>(), new[] { "class" });

        Assert.NotEqual(asStruct, asClass);
        Assert.NotEqual(asStruct.GetHashCode(), asClass.GetHashCode());
    }
}

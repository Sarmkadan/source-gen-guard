using System;
using System.Collections.Generic;
using SourceGenGuard.Emit;
using SourceGenGuard.Model;
using Xunit;

namespace SourceGenGuard.Tests.Emit;

public class EmitGuardTests
{
    private static GuardedMethodModel CreatePlaceOrderModel()
    {
        return new GuardedMethodModel(
            @namespace: "Demo",
            containingTypeName: "OrderService",
            methodName: "PlaceOrder",
            methodSignature: "public partial void PlaceOrder(Customer customer, string sku, int quantity, double discount)",
            parameterNames: new[] { "customer", "sku", "quantity", "discount" },
            rules: new[]
            {
                new GuardRule("customer", "Demo.Customer", GuardKind.NotNull, Array.Empty<string>()),
                new GuardRule("sku", "string", GuardKind.NotEmpty, Array.Empty<string>()),
                new GuardRule("quantity", "int", GuardKind.Positive, Array.Empty<string>()),
                new GuardRule("discount", "double", GuardKind.Range, new[] { "0", "100" }),
            });
    }

    // --- ThrowingGuardEmitter.Emit null guard ---

    [Fact]
    public void Emit_Null_ThrowsArgumentNullException()
    {
        var emitter = new ThrowingGuardEmitter();

        var ex = Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!));
        Assert.Equal("model", ex.ParamName);
    }

    // --- ThrowingGuardEmitter.EmitRule null guard ---

    [Fact]
    public void EmitRule_Null_ThrowsArgumentNullException()
    {
        var emitter = new ThrowingGuardEmitter();

        var ex = Assert.Throws<ArgumentNullException>(() => emitter.EmitRule(null!));
        Assert.Equal("rule", ex.ParamName);
    }

    // --- Constructor null guard ---

    [Fact]
    public void Constructor_NullSuffix_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => new ThrowingGuardEmitter(null!));
        Assert.Equal("coreMethodSuffix", ex.ParamName);
    }

    // --- Constructor invalid suffix ---

    [Theory]
    [InlineData("")]
    [InlineData("1start")]
    [InlineData("has space")]
    [InlineData("has-dash")]
    [InlineData("dot.name")]
    public void Constructor_InvalidSuffix_ThrowsArgumentException(string suffix)
    {
        var ex = Assert.Throws<ArgumentException>(() => new ThrowingGuardEmitter(suffix));
        Assert.Equal("coreMethodSuffix", ex.ParamName);
    }

    // --- Constructor valid suffixes ---

    [Theory]
    [InlineData("Core")]
    [InlineData("Impl")]
    [InlineData("_impl")]
    [InlineData("A")]
    [InlineData("_")]
    [InlineData("Do123")]
    public void Constructor_ValidSuffix_DoesNotThrow(string suffix)
    {
        var emitter = new ThrowingGuardEmitter(suffix);
        Assert.NotNull(emitter);
    }

    // --- Positive: custom suffix changes the core call ---

    [Fact]
    public void Emit_WithImplSuffix_ProducesPlaceOrderImpl()
    {
        var emitter = new ThrowingGuardEmitter("Impl");
        var model = CreatePlaceOrderModel();

        string output = emitter.Emit(model);

        Assert.Contains("PlaceOrderImpl(", output);
        Assert.DoesNotContain("PlaceOrderCore(", output);
    }

    // --- Positive: default suffix is Core ---

    [Fact]
    public void Emit_DefaultSuffix_ProducesPlaceOrderCore()
    {
        var emitter = new ThrowingGuardEmitter();
        var model = CreatePlaceOrderModel();

        string output = emitter.Emit(model);

        Assert.Contains("PlaceOrderCore(@customer, @sku, @quantity, @discount);", output);
    }

    // --- Non-void methods forward the core call's result ---

    [Fact]
    public void Emit_NonVoidMethod_ReturnsCoreResult()
    {
        var model = new GuardedMethodModel(
            @namespace: "Demo",
            containingTypeName: "Calc",
            methodName: "Compute",
            methodSignature: "public partial int Compute(int x)",
            parameterNames: new[] { "x" },
            rules: Array.Empty<GuardRule>());

        string output = new ThrowingGuardEmitter().Emit(model);

        Assert.Contains("        return ComputeCore(@x);\n", output);
    }

    [Fact]
    public void Emit_GenericMethod_ParsesNameFromSignature()
    {
        var model = new GuardedMethodModel(
            @namespace: "",
            containingTypeName: "Box",
            methodName: "Get",
            methodSignature: "internal partial T Get<T>(T value)",
            parameterNames: new[] { "value" },
            rules: Array.Empty<GuardRule>());

        string output = new ThrowingGuardEmitter().Emit(model);

        Assert.Contains("        return GetCore(@value);\n", output);
    }

    // --- Constructor validator: guard statements only, no Core call ---

    [Fact]
    public void Emit_Constructor_OmitsCoreCall()
    {
        var model = new GuardedMethodModel(
            @namespace: "Demo",
            containingTypeName: "Account",
            methodName: "ValidateArguments",
            methodSignature: "private void ValidateArguments(string owner)",
            parameterNames: new[] { "owner" },
            rules: new[] { new GuardRule("owner", "string", GuardKind.NotEmpty, Array.Empty<string>()) },
            isConstructor: true);

        string output = new ThrowingGuardEmitter().Emit(model);

        Assert.Contains("private void ValidateArguments(string owner)", output);
        Assert.Contains("IsNullOrWhiteSpace(@owner)", output);
        Assert.DoesNotContain("Core(", output);
    }

    // --- Nested types and exact layout ---

    [Fact]
    public void Emit_NestedGenericType_NestsOnePartialClassPerSegment()
    {
        var model = new GuardedMethodModel(
            @namespace: "",
            containingTypeName: "Outer<T>+Inner",
            methodName: "Run",
            methodSignature: "public partial void Run()",
            parameterNames: Array.Empty<string>(),
            rules: Array.Empty<GuardRule>());

        string output = new ThrowingGuardEmitter().Emit(model);

        const string expected =
            "// <auto-generated/>\n" +
            "#nullable enable\n" +
            "\n" +
            "partial class Outer<T>\n" +
            "{\n" +
            "    partial class Inner\n" +
            "    {\n" +
            "        public partial void Run()\n" +
            "        {\n" +
            "            RunCore();\n" +
            "        }\n" +
            "    }\n" +
            "}\n";
        Assert.Equal(expected, output);
    }

    [Fact]
    public void Emit_UsesLineFeedOnly()
    {
        string output = new ThrowingGuardEmitter().Emit(CreatePlaceOrderModel());

        Assert.DoesNotContain("\r", output);
    }

    // --- HintNameFactory null guard ---

    [Fact]
    public void HintNameFactory_Create_Null_ThrowsArgumentNullException()
    {
        var ex = Assert.Throws<ArgumentNullException>(() => HintNameFactory.Create(null!));
        Assert.Equal("model", ex.ParamName);
    }

    // --- HintNameFactory positive ---

    [Fact]
    public void HintNameFactory_Create_ProducesExpectedName()
    {
        var model = CreatePlaceOrderModel();

        string hintName = HintNameFactory.Create(model);

        Assert.Equal("Demo.OrderService.PlaceOrder_9aac1c33.g.cs", hintName);
    }

    [Fact]
    public void HintNameFactory_Create_Overloads_GetDifferentNames()
    {
        var first = CreateMethodModel("public partial void Run(int a)");
        var second = CreateMethodModel("public partial void Run(string a)");

        Assert.NotEqual(HintNameFactory.Create(first), HintNameFactory.Create(second));
    }

    [Fact]
    public void HintNameFactory_Create_GenericMethod_StripsTypeParameters()
    {
        var model = CreateMethodModel("public partial void Run<T>(T value)");

        string hintName = HintNameFactory.Create(model);

        Assert.StartsWith("Demo.OrderService.Run_", hintName, StringComparison.Ordinal);
        Assert.DoesNotContain("<", hintName, StringComparison.Ordinal);
    }

    [Fact]
    public void HintNameFactory_Create_SanitizesNestedAndGenericContainingTypes()
    {
        var model = new GuardedMethodModel(
            @namespace: "Demo",
            containingTypeName: "Outer<T>+Inner",
            methodName: "Run",
            methodSignature: "public partial void Run()",
            parameterNames: Array.Empty<string>(),
            rules: Array.Empty<GuardRule>());

        string hintName = HintNameFactory.Create(model);

        Assert.StartsWith("Demo.Outer_T_.Inner.Run_", hintName, StringComparison.Ordinal);
        Assert.Matches("^[A-Za-z0-9._-]+$", hintName);
    }

    [Fact]
    public void HintNameFactory_Create_LongName_TruncatesBaseAndKeepsHash()
    {
        string longNamespace = new string('N', 300);
        var model = new GuardedMethodModel(
            @namespace: longNamespace,
            containingTypeName: "Service",
            methodName: "Run",
            methodSignature: "public partial void Run()",
            parameterNames: Array.Empty<string>(),
            rules: Array.Empty<GuardRule>());

        string hintName = HintNameFactory.Create(model);

        Assert.Equal(200, hintName.Length);
        Assert.EndsWith("_263d8b2b.g.cs", hintName, StringComparison.Ordinal);
    }

    private static GuardedMethodModel CreateMethodModel(string methodSignature) =>
        new GuardedMethodModel(
            @namespace: "Demo",
            containingTypeName: "OrderService",
            methodName: "Run",
            methodSignature: methodSignature,
            parameterNames: Array.Empty<string>(),
            rules: Array.Empty<GuardRule>());

    [Fact]
    public void HintNameFactory_Create_GlobalNamespace_OmitsPrefix()
    {
        var model = new GuardedMethodModel(
            @namespace: "",
            containingTypeName: "Service",
            methodName: "Run",
            methodSignature: "public partial void Run()",
            parameterNames: Array.Empty<string>(),
            rules: Array.Empty<GuardRule>());

        string hintName = HintNameFactory.Create(model);

        Assert.Equal("Service.Run_263d8b2b.g.cs", hintName);
    }
}

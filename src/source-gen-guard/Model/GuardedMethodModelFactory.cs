using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SourceGenGuard.Diagnostics;

namespace SourceGenGuard.Model
{
    /// <summary>
    /// Builds <see cref="GuardedMethodModel"/> instances from a <c>[Guarded]</c> method or constructor reported by
    /// <c>ForAttributeWithMetadataName</c>. Symbols and syntax are only read here; the produced model
    /// holds plain strings and is safe to use as an incremental cache key.
    /// </summary>
    /// <remarks>
    /// Methods must be <c>partial</c>; the generator writes the implementation half.
    /// Constructors must be instance constructors with a block body. The generator emits a private
    /// <c>ValidateArguments(...)</c> method with the guard statements, and the constructor calls it as its
    /// first statement. The generator cannot check that call, so it is a convention.
    /// </remarks>
    internal static class GuardedMethodModelFactory
    {
        /// <summary>Name of the private validation method emitted for a <c>[Guarded]</c> constructor.</summary>
        public const string ConstructorValidatorName = "ValidateArguments";

        /// <summary>
        /// Creates the model for the <c>[Guarded]</c> method or constructor described by <paramref name="context"/>.
        /// </summary>
        /// <param name="context">The attribute match produced by <c>ForAttributeWithMetadataName</c>.</param>
        /// <param name="cancellationToken">Token checked between parameters.</param>
        /// <param name="reportDiagnostic">Receives diagnostics for the target and its guard attributes.</param>
        /// <returns>
        /// The model, or <see langword="null"/> when no model can be generated. A non-partial method is reported
        /// as <see cref="GuardDiagnostics.MethodMustBePartial"/>. A constructor that is static, expression-bodied,
        /// or has no body is reported as <see cref="GuardDiagnostics.ConstructorMustHaveBody"/>.
        /// </returns>
        /// <exception cref="OperationCanceledException">
        /// <paramref name="cancellationToken"/> was canceled.
        /// </exception>
        public static GuardedMethodModel? Create(
            GeneratorAttributeSyntaxContext context,
            CancellationToken cancellationToken,
            Action<Diagnostic> reportDiagnostic)
        {
            if (!(context.TargetSymbol is IMethodSymbol method))
            {
                return null;
            }

            if (context.TargetNode is ConstructorDeclarationSyntax constructorSyntax)
            {
                return CreateConstructorModel(method, constructorSyntax, cancellationToken, reportDiagnostic);
            }

            if (!(context.TargetNode is MethodDeclarationSyntax methodSyntax))
            {
                return null;
            }

            // SGG0001: the generated body lives in the other half of a partial method.
            if (!methodSyntax.Modifiers.Any(SyntaxKind.PartialKeyword))
            {
                reportDiagnostic(Diagnostic.Create(
                    GuardDiagnostics.MethodMustBePartial,
                    methodSyntax.Identifier.GetLocation(),
                    method.Name));
                return null;
            }

            return CreateModel(
                method,
                methodSyntax.ParameterList,
                method.Name,
                BuildMethodSignature(methodSyntax),
                isConstructor: false,
                cancellationToken,
                reportDiagnostic);
        }

        /// <summary>
        /// Creates the model for a <c>[Guarded]</c> constructor. The model describes the private
        /// <c>ValidateArguments</c> helper, not the constructor itself. SGG0001 is never reported here.
        /// </summary>
        private static GuardedMethodModel? CreateConstructorModel(
            IMethodSymbol constructor,
            ConstructorDeclarationSyntax constructorSyntax,
            CancellationToken cancellationToken,
            Action<Diagnostic> reportDiagnostic)
        {
            // SGG0004: the validation call must be a statement in a block body. A static constructor has no
            // instance to call the helper on, so it is rejected too.
            if (constructorSyntax.Body is null || constructor.IsStatic)
            {
                reportDiagnostic(Diagnostic.Create(
                    GuardDiagnostics.ConstructorMustHaveBody,
                    constructorSyntax.Identifier.GetLocation(),
                    constructor.ContainingType.Name));
                return null;
            }

            // SGG0009: the helper would be a second ValidateArguments with the same signature (CS0111).
            if (HasUserValidatorWithSameParameterTypes(constructor))
            {
                reportDiagnostic(Diagnostic.Create(
                    GuardDiagnostics.ValidatorNameCollision,
                    constructorSyntax.Identifier.GetLocation(),
                    constructor.ContainingType.Name,
                    string.Join(", ", constructor.Parameters.Select(parameter => parameter.Type.ToDisplayString()))));
                return null;
            }

            // SGG0010: the guards run after the chained constructor, so it has already consumed the arguments.
            if (constructorSyntax.Initializer?.ThisOrBaseKeyword.IsKind(SyntaxKind.ThisKeyword) == true)
            {
                reportDiagnostic(Diagnostic.Create(
                    GuardDiagnostics.GuardAfterThisChain,
                    constructorSyntax.Identifier.GetLocation(),
                    constructor.ContainingType.Name));
            }

            return CreateModel(
                constructor,
                constructorSyntax.ParameterList,
                ConstructorValidatorName,
                BuildConstructorValidatorSignature(constructorSyntax),
                isConstructor: true,
                cancellationToken,
                reportDiagnostic);
        }

        /// <summary>
        /// Returns <see langword="true"/> when the containing type declares a method named <c>ValidateArguments</c>
        /// whose parameter types equal the constructor's, ignoring methods that exist only in generated trees.
        /// </summary>
        private static bool HasUserValidatorWithSameParameterTypes(IMethodSymbol constructor)
        {
            ImmutableArray<ITypeSymbol> constructorTypes = constructor.Parameters.Select(parameter => parameter.Type).ToImmutableArray();

            foreach (ISymbol member in constructor.ContainingType.GetMembers(ConstructorValidatorName))
            {
                if (!(member is IMethodSymbol method) || IsDeclaredOnlyInGeneratedTrees(method))
                {
                    continue;
                }

                if (method.Parameters.Select(parameter => parameter.Type)
                    .SequenceEqual(constructorTypes, SymbolEqualityComparer.Default))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Returns <see langword="true"/> when every declaration of <paramref name="symbol"/> is in a generated
        /// <c>.g.cs</c> tree. A symbol without source declarations (metadata) is not generated.
        /// </summary>
        private static bool IsDeclaredOnlyInGeneratedTrees(ISymbol symbol)
        {
            ImmutableArray<SyntaxReference> references = symbol.DeclaringSyntaxReferences;
            return !references.IsEmpty
                && references.All(reference => reference.SyntaxTree.FilePath.EndsWith(".g.cs", StringComparison.Ordinal));
        }

        /// <summary>
        /// Builds the model from the symbol and the parameter list it was declared with. Returns <see langword="null"/>
        /// when the declaration cannot be represented: a parameter name is empty or duplicated, or a rule refers to a
        /// name that is not in the list. These come from declarations the compiler already rejects (for example CS0100),
        /// so the generator skips the target without reporting a diagnostic of its own.
        /// </summary>
        private static GuardedMethodModel? CreateModel(
            IMethodSymbol method,
            ParameterListSyntax parameterList,
            string methodName,
            string methodSignature,
            bool isConstructor,
            CancellationToken cancellationToken,
            Action<Diagnostic> reportDiagnostic)
        {
            List<string>? parameterNames = GetParameterNames(parameterList, cancellationToken);
            if (parameterNames is null)
            {
                return null;
            }

            List<GuardRule> rules = CreateRules(method, cancellationToken, reportDiagnostic);
            if (rules.Any(rule => !parameterNames.Contains(rule.ParameterName, StringComparer.Ordinal)))
            {
                return null;
            }

            return new GuardedMethodModel(
                GetNamespaceName(method.ContainingNamespace),
                BuildContainingTypeName(method.ContainingType),
                methodName,
                methodSignature,
                parameterNames,
                GetParameterModifiers(parameterList),
                rules,
                GetContainingTypeKinds(method.ContainingType),
                isConstructor);
        }

        /// <summary>
        /// Returns the passing mode of each parameter in declaration order, aligned with the names from
        /// <see cref="GetParameterNames"/>.
        /// </summary>
        private static List<ParameterPassingMode> GetParameterModifiers(ParameterListSyntax parameterList)
        {
            var modes = new List<ParameterPassingMode>(parameterList.Parameters.Count);
            foreach (ParameterSyntax parameterSyntax in parameterList.Parameters)
            {
                modes.Add(GetPassingMode(parameterSyntax.Modifiers));
            }

            return modes;
        }

        /// <summary>
        /// Maps a parameter's modifiers to its passing mode. <c>ref readonly</c> is passed as <c>in</c>, because a
        /// <c>ref</c> argument cannot be made from a read-only reference. <c>this</c>, <c>params</c> and <c>scoped</c>
        /// do not change how the argument is passed, so they map to <see cref="ParameterPassingMode.ByValue"/>.
        /// </summary>
        private static ParameterPassingMode GetPassingMode(SyntaxTokenList modifiers)
        {
            if (modifiers.Any(SyntaxKind.RefKeyword))
            {
                return modifiers.Any(SyntaxKind.ReadOnlyKeyword) ? ParameterPassingMode.In : ParameterPassingMode.Ref;
            }

            if (modifiers.Any(SyntaxKind.OutKeyword))
            {
                return ParameterPassingMode.Out;
            }

            return modifiers.Any(SyntaxKind.InKeyword) ? ParameterPassingMode.In : ParameterPassingMode.ByValue;
        }

        /// <summary>
        /// Returns the namespace name, or an empty string for the global namespace.
        /// </summary>
        private static string GetNamespaceName(INamespaceSymbol containingNamespace)
        {
            return containingNamespace.IsGlobalNamespace ? string.Empty : containingNamespace.ToDisplayString();
        }

        /// <summary>
        /// Builds the containing type chain from outermost to innermost, joined by <c>+</c>.
        /// Each segment is rendered with <see cref="SymbolDisplayFormat.MinimallyQualifiedFormat"/>,
        /// so generic arity is kept (for example <c>Repository&lt;T&gt;+Inner</c>).
        /// </summary>
        private static string BuildContainingTypeName(INamedTypeSymbol containingType)
        {
            var segments = new List<string>();
            for (INamedTypeSymbol? current = containingType; current is not null; current = current.ContainingType)
            {
                segments.Insert(0, current.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
            }

            return string.Join("+", segments);
        }

        /// <summary>
        /// Returns the declaration keyword of each type in the containing chain, outermost first, aligned with
        /// the segments produced by <see cref="BuildContainingTypeName"/>.
        /// </summary>
        private static List<string> GetContainingTypeKinds(INamedTypeSymbol containingType)
        {
            var kinds = new List<string>();
            for (INamedTypeSymbol? current = containingType; current is not null; current = current.ContainingType)
            {
                kinds.Insert(0, GetTypeKeyword(current));
            }

            return kinds;
        }

        /// <summary>
        /// Maps a type to the keyword that must be repeated on each of its partial declarations.
        /// </summary>
        private static string GetTypeKeyword(INamedTypeSymbol type)
        {
            if (type.IsRefLikeType)
            {
                return "ref struct";
            }

            if (type.IsRecord)
            {
                return type.IsValueType ? "record struct" : "record";
            }

            switch (type.TypeKind)
            {
                case TypeKind.Struct:
                    return "struct";

                case TypeKind.Interface:
                    return "interface";

                default:
                    return "class";
            }
        }

        /// <summary>
        /// Collects the parameter names in declaration order, or returns <see langword="null"/> when a name is empty
        /// or whitespace, or when two parameters share a name (ordinal). Error recovery can produce both cases.
        /// </summary>
        private static List<string>? GetParameterNames(ParameterListSyntax parameterList, CancellationToken cancellationToken)
        {
            var parameterNames = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ParameterSyntax parameterSyntax in parameterList.Parameters)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string name = parameterSyntax.Identifier.ValueText;
                if (string.IsNullOrWhiteSpace(name) || !seen.Add(name))
                {
                    return null;
                }

                parameterNames.Add(name);
            }

            return parameterNames;
        }

        /// <summary>
        /// Creates the rules for every parameter of <paramref name="method"/>, in declaration order.
        /// </summary>
        private static List<GuardRule> CreateRules(
            IMethodSymbol method,
            CancellationToken cancellationToken,
            Action<Diagnostic> reportDiagnostic)
        {
            var rules = new List<GuardRule>();
            foreach (IParameterSymbol parameter in method.Parameters)
            {
                cancellationToken.ThrowIfCancellationRequested();
                rules.AddRange(GuardRuleFactory.CreateRules(parameter, reportDiagnostic));
            }

            return rules;
        }

        /// <summary>
        /// Renders the method declaration as one line with attributes, body, and trailing semicolon removed,
        /// and with parameter attributes and default values removed. The <c>async</c> modifier is removed, so the
        /// generated method forwards the Core result synchronously. Other modifiers, return type, name, type
        /// parameters, parameters, and constraints are kept.
        /// </summary>
        private static string BuildMethodSignature(MethodDeclarationSyntax methodSyntax)
        {
            MethodDeclarationSyntax signature = methodSyntax
                .WithModifiers(SyntaxFactory.TokenList(methodSyntax.Modifiers.Where(modifier => !modifier.IsKind(SyntaxKind.AsyncKeyword))))
                .WithAttributeLists(default)
                .WithParameterList(StripParameterDecorations(methodSyntax.ParameterList))
                .WithBody(null)
                .WithExpressionBody(null)
                .WithSemicolonToken(default)
                .WithoutLeadingTrivia();

            return Render(signature);
        }

        /// <summary>
        /// Renders the private validator signature for a constructor: <c>private void ValidateArguments(...)</c>
        /// with the constructor's parameters, minus parameter attributes and default values.
        /// </summary>
        private static string BuildConstructorValidatorSignature(ConstructorDeclarationSyntax constructorSyntax)
        {
            MethodDeclarationSyntax signature = SyntaxFactory.MethodDeclaration(
                    SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword)),
                    SyntaxFactory.Identifier(ConstructorValidatorName))
                .WithModifiers(SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PrivateKeyword)))
                .WithParameterList(StripParameterDecorations(constructorSyntax.ParameterList));

            return Render(signature);
        }

        /// <summary>
        /// Removes attributes and default values from every parameter, keeping the rest of the list.
        /// </summary>
        private static ParameterListSyntax StripParameterDecorations(ParameterListSyntax parameterList)
        {
            return parameterList.WithParameters(
                SyntaxFactory.SeparatedList(
                    parameterList.Parameters.Select(parameter => parameter
                        .WithAttributeLists(default)
                        .WithDefault(null))));
        }

        /// <summary>
        /// Renders a declaration node as a single line of source text.
        /// </summary>
        private static string Render(MethodDeclarationSyntax signature)
        {
            return signature.NormalizeWhitespace(indentation: string.Empty, eol: " ").ToFullString().Trim();
        }
    }
}

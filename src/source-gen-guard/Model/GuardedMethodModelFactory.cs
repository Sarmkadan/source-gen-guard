using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SourceGenGuard.Diagnostics;

namespace SourceGenGuard.Model
{
    /// <summary>
    /// Builds <see cref="GuardedMethodModel"/> instances from a <c>[Guarded]</c> method reported by
    /// <c>ForAttributeWithMetadataName</c>. Symbols and syntax are only read here; the produced model
    /// holds plain strings and is safe to use as an incremental cache key.
    /// </summary>
    /// <remarks>
    /// Limitation: <c>[Guarded]</c> constructors are not supported yet. For them <see cref="Create"/>
    /// returns <see langword="null"/> without reporting a diagnostic.
    /// </remarks>
    internal static class GuardedMethodModelFactory
    {
        /// <summary>
        /// Creates the model for the <c>[Guarded]</c> method described by <paramref name="context"/>.
        /// </summary>
        /// <param name="context">The attribute match produced by <c>ForAttributeWithMetadataName</c>.</param>
        /// <param name="cancellationToken">Token checked between parameters.</param>
        /// <param name="reportDiagnostic">Receives diagnostics for the method and its guard attributes.</param>
        /// <returns>
        /// The model, or <see langword="null"/> when the target is not a method (constructors are not
        /// supported yet) or the method is not declared <c>partial</c>. A non-partial method is reported
        /// as <see cref="GuardDiagnostics.MethodMustBePartial"/>.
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

            // Constructors are a known gap: no model is produced for them yet.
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

            var parameterNames = new List<string>();
            foreach (ParameterSyntax parameterSyntax in methodSyntax.ParameterList.Parameters)
            {
                cancellationToken.ThrowIfCancellationRequested();
                parameterNames.Add(parameterSyntax.Identifier.Text);
            }

            var rules = new List<GuardRule>();
            foreach (IParameterSymbol parameter in method.Parameters)
            {
                cancellationToken.ThrowIfCancellationRequested();
                rules.AddRange(GuardRuleFactory.CreateRules(parameter, reportDiagnostic));
            }

            return new GuardedMethodModel(
                GetNamespaceName(method.ContainingNamespace),
                BuildContainingTypeName(method.ContainingType),
                method.Name,
                BuildMethodSignature(methodSyntax),
                parameterNames,
                rules);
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
        /// Renders the method declaration as one line with attributes, body, and trailing semicolon removed,
        /// and with parameter attributes removed. Modifiers, return type, name, type parameters, parameters,
        /// and constraints are kept.
        /// </summary>
        private static string BuildMethodSignature(MethodDeclarationSyntax methodSyntax)
        {
            ParameterListSyntax parameterList = methodSyntax.ParameterList.WithParameters(
                SyntaxFactory.SeparatedList(
                    methodSyntax.ParameterList.Parameters.Select(parameter => parameter.WithAttributeLists(default))));

            MethodDeclarationSyntax signature = methodSyntax
                .WithAttributeLists(default)
                .WithParameterList(parameterList)
                .WithBody(null)
                .WithExpressionBody(null)
                .WithSemicolonToken(default)
                .WithoutLeadingTrivia();

            return signature.NormalizeWhitespace(indentation: string.Empty, eol: " ").ToFullString().Trim();
        }
    }
}

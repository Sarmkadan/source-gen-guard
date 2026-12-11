using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace SourceGenGuard.Diagnostics
{
    /// <summary>
    /// Detects SGG0003: a guard attribute (<c>[NotNull]</c>, <c>[NotEmpty]</c>,
    /// <c>[Range]</c>, <c>[Positive]</c>) on a parameter whose containing method
    /// is not marked <c>[Guarded]</c>.
    /// </summary>
    internal static class OrphanGuardDetector
    {
        /// <summary>
        /// Inspects a parameter targeted by one of the guard attributes. If the
        /// containing method does not carry <c>[Guarded]</c> (on that declaration or on
        /// the other part of a partial method), returns a single
        /// <see cref="DiagnosticInfo"/> for SGG0003; otherwise returns empty.
        /// Lambda, local function and delegate parameters are always reported, since
        /// <c>[Guarded]</c> cannot be applied to them.
        /// </summary>
        /// <param name="context">
        /// The <see cref="GeneratorAttributeSyntaxContext"/> whose
        /// <see cref="GeneratorAttributeSyntaxContext.TargetSymbol"/> is the
        /// parameter carrying the guard attribute.
        /// </param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Zero or one diagnostic.</returns>
        public static ImmutableArray<DiagnosticInfo> Detect(
            GeneratorAttributeSyntaxContext context,
            CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            if (!(context.TargetSymbol is IParameterSymbol parameter))
                return ImmutableArray<DiagnosticInfo>.Empty;

            if (!(parameter.ContainingSymbol is IMethodSymbol method))
                return ImmutableArray<DiagnosticInfo>.Empty;

            INamedTypeSymbol? guardedAttribute =
                context.SemanticModel.Compilation.GetTypeByMetadataName(AttributeSource.GuardedAttributeMetadataName);

            if (HasGuardedAttribute(method, guardedAttribute, ct))
                return ImmutableArray<DiagnosticInfo>.Empty;

            // [Guarded] may sit on the defining part while the guard sits on the implementing part (or vice versa).
            IMethodSymbol? otherPart = method.PartialDefinitionPart ?? method.PartialImplementationPart;
            if (otherPart != null && HasGuardedAttribute(otherPart, guardedAttribute, ct))
                return ImmutableArray<DiagnosticInfo>.Empty;

            var parameterSyntax = context.TargetNode as ParameterSyntax;
            var location = parameterSyntax?.Identifier.GetLocation() ?? context.TargetNode.GetLocation();

            return ImmutableArray.Create(
                new DiagnosticInfo(
                    GuardDiagnostics.GuardWithoutGuardedMethod,
                    location,
                    parameter.Name));
        }

        private static bool HasGuardedAttribute(
            IMethodSymbol method,
            INamedTypeSymbol? guardedAttribute,
            CancellationToken ct)
        {
            if (guardedAttribute is null)
                return false;

            foreach (var attr in method.GetAttributes())
            {
                ct.ThrowIfCancellationRequested();

                if (SymbolEqualityComparer.Default.Equals(attr.AttributeClass, guardedAttribute))
                    return true;
            }

            return false;
        }
    }
}

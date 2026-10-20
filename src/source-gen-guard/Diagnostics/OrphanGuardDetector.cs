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
        /// containing method does not carry <c>[Guarded]</c>, returns a single
        /// <see cref="DiagnosticInfo"/> for SGG0003; otherwise returns empty.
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

            foreach (var attr in method.GetAttributes())
            {
                ct.ThrowIfCancellationRequested();

                if (attr.AttributeClass != null &&
                    attr.AttributeClass.ToDisplayString() == AttributeSource.GuardedAttributeMetadataName)
                {
                    return ImmutableArray<DiagnosticInfo>.Empty;
                }
            }

            var parameterSyntax = context.TargetNode as ParameterSyntax;
            var location = parameterSyntax?.Identifier.GetLocation() ?? context.TargetNode.GetLocation();

            return ImmutableArray.Create(
                new DiagnosticInfo(
                    GuardDiagnostics.GuardWithoutGuardedMethod,
                    location,
                    parameter.Name));
        }
    }
}

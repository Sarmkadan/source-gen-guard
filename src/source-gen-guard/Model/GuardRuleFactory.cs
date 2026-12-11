using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using SourceGenGuard.Diagnostics;

namespace SourceGenGuard.Model
{
    /// <summary>
    /// Builds <see cref="GuardRule"/> instances from the guard attributes applied to a parameter.
    /// Roslyn symbols are only read here; the produced rules are symbol-free cache keys.
    /// </summary>
    internal static class GuardRuleFactory
    {
        private const string _positiveInfinityLiteral = "double.PositiveInfinity";
        private const string _negativeInfinityLiteral = "double.NegativeInfinity";

        /// <summary>
        /// Creates one rule per recognized guard attribute on <paramref name="parameter"/>, in attribute order.
        /// Attributes whose kind does not apply to the parameter type, and any guard attribute on an <c>out</c>
        /// parameter, are reported as <see cref="GuardDiagnostics.IncompatibleParameterType"/> and skipped.
        /// </summary>
        /// <param name="parameter">The parameter whose attributes are read.</param>
        /// <param name="reportDiagnostic">Receives diagnostics for incompatible attributes.</param>
        /// <returns>The rules for the compatible guard attributes, in attribute order.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="parameter"/> or <paramref name="reportDiagnostic"/> is <see langword="null"/>.
        /// </exception>
        public static ImmutableArray<GuardRule> CreateRules(IParameterSymbol parameter, Action<Diagnostic> reportDiagnostic)
        {
            if (parameter is null)
            {
                throw new ArgumentNullException(nameof(parameter));
            }

            if (reportDiagnostic is null)
            {
                throw new ArgumentNullException(nameof(reportDiagnostic));
            }

            var rules = ImmutableArray.CreateBuilder<GuardRule>();
            string parameterType = parameter.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

            foreach (AttributeData attribute in parameter.GetAttributes())
            {
                if (!TryGetGuardKind(attribute.AttributeClass?.ToDisplayString(), out GuardKind kind))
                {
                    continue;
                }

                // An out parameter is unassigned when the method is entered, so a check on it would read garbage.
                if (parameter.RefKind == RefKind.Out || !GuardKindCompatibility.IsCompatible(kind, parameter.Type))
                {
                    string typeName = parameter.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
                    reportDiagnostic(Diagnostic.Create(
                        GuardDiagnostics.IncompatibleParameterType,
                        GetLocation(attribute),
                        GuardKindCompatibility.AttributeDisplayName(kind),
                        parameter.Name,
                        typeName));
                    continue;
                }

                if (kind == GuardKind.Range && HasNaNBound(attribute))
                {
                    reportDiagnostic(Diagnostic.Create(
                        GuardDiagnostics.RangeBoundNotANumber,
                        GetLocation(attribute),
                        parameter.Name));
                    continue;
                }

                if (TryBuildArguments(kind, attribute, out ImmutableArray<string> arguments))
                {
                    rules.Add(new GuardRule(parameter.Name, parameterType, kind, arguments));
                }
            }

            return rules.ToImmutable();
        }

        private static bool TryGetGuardKind(string? attributeMetadataName, out GuardKind kind)
        {
            switch (attributeMetadataName)
            {
                case AttributeSource.NotNullAttributeMetadataName:
                    kind = GuardKind.NotNull;
                    return true;

                case AttributeSource.NotEmptyAttributeMetadataName:
                    kind = GuardKind.NotEmpty;
                    return true;

                case AttributeSource.RangeAttributeMetadataName:
                    kind = GuardKind.Range;
                    return true;

                case AttributeSource.PositiveAttributeMetadataName:
                    kind = GuardKind.Positive;
                    return true;

                default:
                    kind = default;
                    return false;
            }
        }

        private static bool IsInfiniteLiteral(string literal)
        {
            return literal == _positiveInfinityLiteral || literal == _negativeInfinityLiteral;
        }

        private static bool HasNaNBound(AttributeData attribute)
        {
            foreach (TypedConstant ctorArg in attribute.ConstructorArguments)
            {
                if (ctorArg.Value is double d && double.IsNaN(d))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Renders the attribute arguments as source literals. Returns <see langword="false"/> when an
        /// argument has no constant value (for example, when the attribute has errors), so the rule is skipped
        /// instead of generating code from a placeholder value. A range whose two bounds are both infinite
        /// checks nothing, so it is skipped as well.
        /// </summary>
        private static bool TryBuildArguments(GuardKind kind, AttributeData attribute, out ImmutableArray<string> arguments)
        {
            var builder = ImmutableArray.CreateBuilder<string>();

            switch (kind)
            {
                case GuardKind.NotEmpty:
                    foreach (KeyValuePair<string, TypedConstant> named in attribute.NamedArguments)
                    {
                        if (named.Key == "AllowWhitespace" && named.Value.Value is bool allowWhitespace)
                        {
                            builder.Add(allowWhitespace ? "true" : "false");
                        }
                    }
                    break;

                case GuardKind.Range:
                    // A wrong-arity attribute is already a compile error; skip it rather than let GuardRule throw.
                    if (attribute.ConstructorArguments.Length != 2)
                    {
                        arguments = default;
                        return false;
                    }

                    foreach (TypedConstant ctorArg in attribute.ConstructorArguments)
                    {
                        string? literal = FormatValue(ctorArg.Value);
                        if (literal is null)
                        {
                            arguments = default;
                            return false;
                        }

                        builder.Add(literal);
                    }

                    if (IsInfiniteLiteral(builder[0]) && IsInfiniteLiteral(builder[1]))
                    {
                        arguments = default;
                        return false;
                    }
                    break;
            }

            arguments = builder.ToImmutable();
            return true;
        }

        private static string? FormatValue(object? value)
        {
            if (value is double d)
            {
                // Infinity has no numeric literal; the C# constants are valid in every consumer.
                if (double.IsNaN(d))
                {
                    return null;
                }

                if (double.IsPositiveInfinity(d))
                {
                    return _positiveInfinityLiteral;
                }

                if (double.IsNegativeInfinity(d))
                {
                    return _negativeInfinityLiteral;
                }

                // "R" yields the shortest string that round-trips to the same double.
                return d.ToString("R", CultureInfo.InvariantCulture);
            }

            return value is null
                ? null
                : SymbolDisplay.FormatPrimitive(value, quoteStrings: false, useHexadecimalNumbers: false);
        }

        private static Location GetLocation(AttributeData attribute)
        {
            return attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation() ?? Location.None;
        }
    }
}

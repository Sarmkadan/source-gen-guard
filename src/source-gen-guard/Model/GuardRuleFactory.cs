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
                    if (kind == GuardKind.Range && !ValidateRangeBounds(parameter, attribute, reportDiagnostic))
                    {
                        continue;
                    }

                    rules.Add(new GuardRule(parameter.Name, parameterType, kind, arguments));
                }
            }

            return rules.ToImmutable();
        }

        /// <summary>
        /// Checks that each finite <c>[Range]</c> bound can be written as a literal of the parameter's type, and
        /// that min is not above max. Bounds are always <see cref="double"/> in the attribute, so an integral
        /// parameter needs a whole number inside its value range, and a float or decimal parameter needs a value
        /// inside its magnitude limit. An infinite bound is unbounded on that side, so it is always accepted.
        /// </summary>
        /// <returns>
        /// <see langword="false"/> when a bound cannot be represented (SGG0006 is reported and the rule is skipped);
        /// otherwise <see langword="true"/>, after reporting SGG0007 when min is greater than max.
        /// </returns>
        private static bool ValidateRangeBounds(IParameterSymbol parameter, AttributeData attribute, Action<Diagnostic> reportDiagnostic)
        {
            if (!(attribute.ConstructorArguments[0].Value is double min) || !(attribute.ConstructorArguments[1].Value is double max))
            {
                return false;
            }

            ITypeSymbol type = GuardKindCompatibility.UnwrapNullable(parameter.Type);
            SpecialType specialType = type.SpecialType;
            string typeName = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
            bool representable = true;

            foreach (double bound in new[] { min, max })
            {
                if (!IsRepresentable(bound, specialType))
                {
                    representable = false;
                    reportDiagnostic(Diagnostic.Create(
                        GuardDiagnostics.RangeBoundNotRepresentable,
                        GetLocation(attribute),
                        FormatValue(bound),
                        typeName,
                        parameter.Name));
                }
            }

            if (!representable)
            {
                return false;
            }

            if (min > max)
            {
                reportDiagnostic(Diagnostic.Create(
                    GuardDiagnostics.RangeMinGreaterThanMax,
                    GetLocation(attribute),
                    parameter.Name,
                    FormatValue(min),
                    FormatValue(max)));
            }

            return true;
        }

        /// <summary>
        /// Decides whether a finite bound can be written as a literal of the given type without overflow or loss.
        /// Integral limits are exact powers of two, so the upper limit is exclusive; this keeps <c>long</c> and
        /// <c>ulong</c> exact, since <c>long.MaxValue</c> is not representable as a <see cref="double"/>.
        /// </summary>
        private static bool IsRepresentable(double bound, SpecialType specialType)
        {
            if (double.IsInfinity(bound))
            {
                return true;
            }

            switch (specialType)
            {
                case SpecialType.System_SByte:
                    return IsWholeInRange(bound, -128.0, 128.0);

                case SpecialType.System_Byte:
                    return IsWholeInRange(bound, 0.0, 256.0);

                case SpecialType.System_Int16:
                    return IsWholeInRange(bound, -32768.0, 32768.0);

                case SpecialType.System_UInt16:
                    return IsWholeInRange(bound, 0.0, 65536.0);

                case SpecialType.System_Int32:
                    return IsWholeInRange(bound, -2147483648.0, 2147483648.0);

                case SpecialType.System_UInt32:
                    return IsWholeInRange(bound, 0.0, 4294967296.0);

                case SpecialType.System_Int64:
                    return IsWholeInRange(bound, -9223372036854775808.0, 9223372036854775808.0);

                case SpecialType.System_UInt64:
                    return IsWholeInRange(bound, 0.0, 18446744073709551616.0);

                case SpecialType.System_Single:
                    return Math.Abs(bound) <= float.MaxValue;

                // Literals above this magnitude do not compile as decimal constants (CS0031).
                case SpecialType.System_Decimal:
                    return Math.Abs(bound) <= 7.9e28;

                default:
                    return true;
            }
        }

        private static bool IsWholeInRange(double bound, double minInclusive, double maxExclusive)
        {
            return Math.Floor(bound) == bound && bound >= minInclusive && bound < maxExclusive;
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

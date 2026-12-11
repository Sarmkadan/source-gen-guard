using System;
using Microsoft.CodeAnalysis;

namespace SourceGenGuard.Model
{
    /// <summary>
    /// Decides which <see cref="GuardKind"/> values may be applied to a parameter of a given type,
    /// and provides the attribute names used in diagnostic messages.
    /// </summary>
    internal static class GuardKindCompatibility
    {
        /// <summary>
        /// Determines whether a guard of the given kind can be applied to a parameter of the given type.
        /// </summary>
        /// <param name="kind">Guard kind requested by the attribute.</param>
        /// <param name="type">Declared type of the guarded parameter.</param>
        /// <returns><see langword="true"/> if the guard is applicable; otherwise <see langword="false"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined value.</exception>
        public static bool IsCompatible(GuardKind kind, ITypeSymbol type)
        {
            if (type is null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            switch (kind)
            {
                case GuardKind.NotNull:
                    return type.IsReferenceType
                        || type.TypeKind == TypeKind.TypeParameter
                        || IsNullableValueType(type);

                case GuardKind.NotEmpty:
                    return type.SpecialType == SpecialType.System_String;

                case GuardKind.Range:
                case GuardKind.Positive:
                    return IsNumeric(UnwrapNullable(type));

                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown guard kind.");
            }
        }

        /// <summary>
        /// Gets the attribute name for a guard kind, as it appears in diagnostic messages (for example <c>NotNull</c>).
        /// </summary>
        /// <param name="kind">Guard kind to name.</param>
        /// <returns>The short attribute name without the <c>Attribute</c> suffix.</returns>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined value.</exception>
        public static string AttributeDisplayName(GuardKind kind)
        {
            switch (kind)
            {
                case GuardKind.NotNull:
                    return "NotNull";

                case GuardKind.NotEmpty:
                    return "NotEmpty";

                case GuardKind.Range:
                    return "Range";

                case GuardKind.Positive:
                    return "Positive";

                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown guard kind.");
            }
        }

        private static bool IsNullableValueType(ITypeSymbol type)
        {
            return type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        }

        internal static ITypeSymbol UnwrapNullable(ITypeSymbol type)
        {
            if (IsNullableValueType(type) && type is INamedTypeSymbol named)
            {
                return named.TypeArguments[0];
            }

            return type;
        }

        private static bool IsNumeric(ITypeSymbol type)
        {
            switch (type.SpecialType)
            {
                case SpecialType.System_SByte:
                case SpecialType.System_Byte:
                case SpecialType.System_Int16:
                case SpecialType.System_UInt16:
                case SpecialType.System_Int32:
                case SpecialType.System_UInt32:
                case SpecialType.System_Int64:
                case SpecialType.System_UInt64:
                case SpecialType.System_Single:
                case SpecialType.System_Double:
                case SpecialType.System_Decimal:
                    return true;

                default:
                    return false;
            }
        }
    }
}

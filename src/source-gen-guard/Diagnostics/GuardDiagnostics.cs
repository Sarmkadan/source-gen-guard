using Microsoft.CodeAnalysis;

namespace SourceGenGuard.Diagnostics
{
    /// <summary>
    /// Diagnostic descriptors reported by the generator (ids <c>SGG0001</c>..).
    /// </summary>
    public static class GuardDiagnostics
    {
        private const string Category = "SourceGenGuard";

        /// <summary>SGG0001: [Guarded] method is not declared partial.</summary>
        public static readonly DiagnosticDescriptor MethodMustBePartial = new DiagnosticDescriptor(
            id: "SGG0001",
            title: "Guarded method must be partial",
            messageFormat: "Method '{0}' is marked [Guarded] but is not declared partial",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>SGG0002: guard attribute applied to a parameter of incompatible type.</summary>
        public static readonly DiagnosticDescriptor IncompatibleParameterType = new DiagnosticDescriptor(
            id: "SGG0002",
            title: "Guard attribute incompatible with parameter type",
            messageFormat: "[{0}] cannot be applied to parameter '{1}' of type '{2}'",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>SGG0003: guard attribute on a parameter of a method without [Guarded].</summary>
        public static readonly DiagnosticDescriptor GuardWithoutGuardedMethod = new DiagnosticDescriptor(
            id: "SGG0003",
            title: "Guard attribute has no effect",
            messageFormat: "Parameter '{0}' has a guard attribute but its method is not marked [Guarded]",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        /// <summary>SGG0004: [Guarded] constructor has no block body, is expression-bodied, or is static.</summary>
        public static readonly DiagnosticDescriptor ConstructorMustHaveBody = new DiagnosticDescriptor(
            id: "SGG0004",
            title: "Guarded constructor must have a block body",
            messageFormat: "Constructor of '{0}' is marked [Guarded] but must be an instance constructor with a block body that calls ValidateArguments",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>SGG0005: a [Range] bound is NaN, so the range cannot be checked and the rule is skipped.</summary>
        public static readonly DiagnosticDescriptor RangeBoundNotANumber = new DiagnosticDescriptor(
            id: "SGG0005",
            title: "Range bound is not a number",
            messageFormat: "[Range] on parameter '{0}' has a NaN bound; the range cannot be checked",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>SGG0006: a [Range] bound cannot be written as a literal of the parameter's type; the rule is skipped.</summary>
        public static readonly DiagnosticDescriptor RangeBoundNotRepresentable = new DiagnosticDescriptor(
            id: "SGG0006",
            title: "Range bound cannot be represented by parameter type",
            messageFormat: "Range bound {0} cannot be represented as '{1}' for parameter '{2}'",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Error,
            isEnabledByDefault: true);

        /// <summary>SGG0007: [Range] min is greater than max, so every value is rejected; the rule is still emitted.</summary>
        public static readonly DiagnosticDescriptor RangeMinGreaterThanMax = new DiagnosticDescriptor(
            id: "SGG0007",
            title: "Range min is greater than max",
            messageFormat: "[Range] on parameter '{0}' has min {1} greater than max {2}; every value would be rejected",
            category: Category,
            defaultSeverity: DiagnosticSeverity.Warning,
            isEnabledByDefault: true);
    }
}

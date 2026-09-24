using System;
using System.Collections.Generic;

namespace SourceGenGuard.Model
{
    /// <summary>
    /// Kind of validation to apply to a single parameter.
    /// </summary>
    public enum GuardKind
    {
        /// <summary>Parameter must not be null.</summary>
        NotNull,
        /// <summary>String must not be null or empty.</summary>
        NotEmpty,
        /// <summary>Numeric value must be within an inclusive range.</summary>
        Range,
        /// <summary>Numeric value must be greater than zero.</summary>
        Positive,
    }

    /// <summary>
    /// A single validation rule extracted from a parameter attribute.
    /// Immutable and equatable so the incremental pipeline can cache it.
    /// </summary>
    public sealed class GuardRule : IEquatable<GuardRule>
    {
        /// <summary>Initializes a new rule.</summary>
        /// <param name="parameterName">Name of the guarded parameter.</param>
        /// <param name="parameterType">Fully qualified type of the parameter.</param>
        /// <param name="kind">Validation kind.</param>
        /// <param name="arguments">Attribute constructor/named arguments as literal source text.</param>
        public GuardRule(string parameterName, string parameterType, GuardKind kind, IReadOnlyList<string> arguments)
        {
            ParameterName = parameterName;
            ParameterType = parameterType;
            Kind = kind;
            Arguments = arguments;
        }

        /// <summary>Gets the guarded parameter name.</summary>
        public string ParameterName { get; }

        /// <summary>Gets the fully qualified parameter type.</summary>
        public string ParameterType { get; }

        /// <summary>Gets the validation kind.</summary>
        public GuardKind Kind { get; }

        /// <summary>Gets the attribute arguments as source literals.</summary>
        public IReadOnlyList<string> Arguments { get; }

        /// <inheritdoc />
        public bool Equals(GuardRule? other)
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as GuardRule);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            throw new NotImplementedException();
        }
    }

    /// <summary>
    /// Semantic model of one <c>[Guarded]</c> partial method: everything the emitter needs,
    /// with no references to Roslyn symbols (so it is safe to cache across compilations).
    /// </summary>
    public sealed class GuardedMethodModel : IEquatable<GuardedMethodModel>
    {
        /// <summary>Initializes a new model.</summary>
        /// <param name="namespace">Containing namespace, or empty for global.</param>
        /// <param name="containingTypeName">Containing type name including generic arity.</param>
        /// <param name="methodSignature">Full partial method signature source text.</param>
        /// <param name="rules">Validation rules for parameters.</param>
        public GuardedMethodModel(string @namespace, string containingTypeName, string methodSignature, IReadOnlyList<GuardRule> rules)
        {
            Namespace = @namespace;
            ContainingTypeName = containingTypeName;
            MethodSignature = methodSignature;
            Rules = rules;
        }

        /// <summary>Gets the containing namespace.</summary>
        public string Namespace { get; }

        /// <summary>Gets the containing type name.</summary>
        public string ContainingTypeName { get; }

        /// <summary>Gets the partial method signature.</summary>
        public string MethodSignature { get; }

        /// <summary>Gets the validation rules.</summary>
        public IReadOnlyList<GuardRule> Rules { get; }

        /// <inheritdoc />
        public bool Equals(GuardedMethodModel? other)
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as GuardedMethodModel);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            throw new NotImplementedException();
        }
    }
}

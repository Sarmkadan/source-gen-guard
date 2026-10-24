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
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            if (!string.Equals(ParameterName, other.ParameterName, StringComparison.Ordinal)) return false;
            if (!string.Equals(ParameterType, other.ParameterType, StringComparison.Ordinal)) return false;
            if (Kind != other.Kind) return false;
            return ArgumentsEqual(Arguments, other.Arguments);
        }

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as GuardRule);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = ParameterName?.GetHashCode() ?? 0;
                hash = Combine(hash, ParameterType?.GetHashCode() ?? 0);
                hash = Combine(hash, (int)Kind);
                if (Arguments is not null)
                {
                    for (int i = 0; i < Arguments.Count; i++)
                    {
                        hash = Combine(hash, Arguments[i]?.GetHashCode() ?? 0);
                    }
                }
                return hash;
            }
        }

        private static bool ArgumentsEqual(IReadOnlyList<string>? left, IReadOnlyList<string>? right)
        {
            if (ReferenceEquals(left, right)) return true;
            if (left is null || right is null) return false;
            if (left.Count != right.Count) return false;
            for (int i = 0; i < left.Count; i++)
            {
                if (!string.Equals(left[i], right[i], StringComparison.Ordinal)) return false;
            }
            return true;
        }

        private static int Combine(int h1, int h2)
        {
            unchecked
            {
                return (h1 * 397) ^ h2;
            }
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
        /// <param name="methodName">The simple name of the method.</param>
        /// <param name="methodSignature">Full partial method signature source text.</param>
        /// <param name="parameterNames">All parameter names in declaration order.</param>
        /// <param name="rules">Validation rules for parameters.</param>
        public GuardedMethodModel(
            string @namespace,
            string containingTypeName,
            string methodName,
            string methodSignature,
            IReadOnlyList<string> parameterNames,
            IReadOnlyList<GuardRule> rules)
        {
            Namespace = @namespace;
            ContainingTypeName = containingTypeName;
            MethodName = methodName;
            MethodSignature = methodSignature;
            ParameterNames = parameterNames;
            Rules = rules;
        }

        /// <summary>Gets the containing namespace.</summary>
        public string Namespace { get; }

        /// <summary>Gets the containing type name.</summary>
        public string ContainingTypeName { get; }

        /// <summary>Gets the simple method name.</summary>
        public string MethodName { get; }

        /// <summary>Gets the partial method signature.</summary>
        public string MethodSignature { get; }

        /// <summary>Gets all parameter names in declaration order.</summary>
        public IReadOnlyList<string> ParameterNames { get; }

        /// <summary>Gets the validation rules.</summary>
        public IReadOnlyList<GuardRule> Rules { get; }

        /// <inheritdoc />
        public bool Equals(GuardedMethodModel? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            if (Namespace != other.Namespace) return false;
            if (ContainingTypeName != other.ContainingTypeName) return false;
            if (MethodName != other.MethodName) return false;
            if (MethodSignature != other.MethodSignature) return false;
            if (ParameterNames.Count != other.ParameterNames.Count) return false;
            for (int i = 0; i < ParameterNames.Count; i++)
            {
                if (ParameterNames[i] != other.ParameterNames[i]) return false;
            }
            if (Rules.Count != other.Rules.Count) return false;
            for (int i = 0; i < Rules.Count; i++)
            {
                if (!Rules[i].Equals(other.Rules[i])) return false;
            }
            return true;
        }

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as GuardedMethodModel);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Namespace.GetHashCode();
                hash = (hash * 397) ^ ContainingTypeName.GetHashCode();
                hash = (hash * 397) ^ MethodName.GetHashCode();
                hash = (hash * 397) ^ MethodSignature.GetHashCode();
                for (int i = 0; i < Rules.Count; i++)
                {
                    hash = (hash * 397) ^ Rules[i].GetHashCode();
                }
                return hash;
            }
        }
    }
}

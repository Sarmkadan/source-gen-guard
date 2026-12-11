using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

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
        private readonly ImmutableArray<string> _arguments;

        /// <summary>Initializes a new rule.</summary>
        /// <param name="parameterName">Name of the guarded parameter.</param>
        /// <param name="parameterType">Fully qualified type of the parameter.</param>
        /// <param name="kind">Validation kind.</param>
        /// <param name="arguments">Attribute constructor/named arguments as literal source text. Copied on construction.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="parameterName"/>, <paramref name="parameterType"/> or <paramref name="arguments"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="parameterName"/> or <paramref name="parameterType"/> is empty or whitespace, an element of
        /// <paramref name="arguments"/> is <see langword="null"/>, or the number of arguments does not match <paramref name="kind"/>
        /// (<see cref="GuardKind.Range"/> requires 2, <see cref="GuardKind.NotNull"/> and <see cref="GuardKind.Positive"/> require 0,
        /// <see cref="GuardKind.NotEmpty"/> allows 0 or 1).
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined <see cref="GuardKind"/> value.</exception>
        public GuardRule(string parameterName, string parameterType, GuardKind kind, IReadOnlyList<string> arguments)
        {
            if (parameterName is null)
            {
                throw new ArgumentNullException(nameof(parameterName));
            }

            if (string.IsNullOrWhiteSpace(parameterName))
            {
                throw new ArgumentException("Parameter name cannot be empty.", nameof(parameterName));
            }

            if (parameterType is null)
            {
                throw new ArgumentNullException(nameof(parameterType));
            }

            if (string.IsNullOrWhiteSpace(parameterType))
            {
                throw new ArgumentException("Parameter type cannot be empty.", nameof(parameterType));
            }

            if (!Enum.IsDefined(typeof(GuardKind), kind))
            {
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown guard kind.");
            }

            if (arguments is null)
            {
                throw new ArgumentNullException(nameof(arguments));
            }

            var copy = ImmutableArray.CreateBuilder<string>(arguments.Count);
            foreach (string argument in arguments)
            {
                if (argument is null)
                {
                    throw new ArgumentException("Arguments cannot contain null.", nameof(arguments));
                }

                copy.Add(argument);
            }

            ValidateArgumentCount(kind, copy.Count);

            ParameterName = parameterName;
            ParameterType = parameterType;
            Kind = kind;
            _arguments = copy.MoveToImmutable();
        }

        private static void ValidateArgumentCount(GuardKind kind, int count)
        {
            switch (kind)
            {
                case GuardKind.Range when count != 2:
                    throw new ArgumentException("Range requires exactly 2 arguments.", "arguments");

                case GuardKind.NotNull when count != 0:
                case GuardKind.Positive when count != 0:
                    throw new ArgumentException($"{kind} takes no arguments.", "arguments");

                case GuardKind.NotEmpty when count > 1:
                    throw new ArgumentException("NotEmpty allows at most 1 argument.", "arguments");
            }
        }

        /// <summary>Gets the guarded parameter name.</summary>
        public string ParameterName { get; }

        /// <summary>Gets the fully qualified parameter type.</summary>
        public string ParameterType { get; }

        /// <summary>Gets the validation kind.</summary>
        public GuardKind Kind { get; }

        /// <summary>Gets the attribute arguments as source literals.</summary>
        public IReadOnlyList<string> Arguments => _arguments;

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
                hash = HashHelper.Combine(hash, ParameterType?.GetHashCode() ?? 0);
                hash = HashHelper.Combine(hash, (int)Kind);
                if (Arguments is not null)
                {
                    for (int i = 0; i < Arguments.Count; i++)
                    {
                        hash = HashHelper.Combine(hash, Arguments[i]?.GetHashCode() ?? 0);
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

    }

    /// <summary>
    /// How a parameter is passed at the call site. Determines the keyword the emitter writes before the argument.
    /// </summary>
    public enum ParameterPassingMode
    {
        /// <summary>Passed by value; no keyword.</summary>
        ByValue,
        /// <summary>Passed with <c>ref</c>.</summary>
        Ref,
        /// <summary>Passed with <c>out</c>.</summary>
        Out,
        /// <summary>Passed with <c>in</c>, including <c>ref readonly</c> parameters.</summary>
        In,
    }

    /// <summary>
    /// Semantic model of one <c>[Guarded]</c> partial method: everything the emitter needs,
    /// with no references to Roslyn symbols (so it is safe to cache across compilations).
    /// </summary>
    public sealed class GuardedMethodModel : IEquatable<GuardedMethodModel>
    {
        private readonly ImmutableArray<string> _parameterNames;
        private readonly ImmutableArray<ParameterPassingMode> _parameterModifiers;
        private readonly ImmutableArray<GuardRule> _rules;
        private readonly ImmutableArray<string> _containingTypeKinds;

        private static readonly HashSet<string> _validContainingTypeKinds = new HashSet<string>(StringComparer.Ordinal)
        {
            "class",
            "struct",
            "record",
            "record struct",
            "interface",
            "ref struct",
        };

        /// <summary>
        /// Initializes a new model with every parameter passed by value.
        /// </summary>
        /// <param name="namespace">Containing namespace, or empty for global.</param>
        /// <param name="containingTypeName">Containing type name including generic arity.</param>
        /// <param name="methodName">The simple name of the method.</param>
        /// <param name="methodSignature">Full partial method signature source text, or the private validator signature for constructors.</param>
        /// <param name="parameterNames">All parameter names in declaration order. Copied on construction.</param>
        /// <param name="rules">Validation rules for parameters. Copied on construction.</param>
        /// <param name="isConstructor">
        /// <see langword="true"/> when the model describes a <c>[Guarded]</c> constructor. The emitted
        /// method only validates; it does not forward to a Core method.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="namespace"/>, <paramref name="containingTypeName"/>, <paramref name="methodSignature"/>,
        /// <paramref name="parameterNames"/> or <paramref name="rules"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// As for the overload that takes parameter modifiers.
        /// </exception>
        public GuardedMethodModel(
            string @namespace,
            string containingTypeName,
            string methodName,
            string methodSignature,
            IReadOnlyList<string> parameterNames,
            IReadOnlyList<GuardRule> rules,
            bool isConstructor = false)
            : this(
                @namespace,
                containingTypeName,
                methodName,
                methodSignature,
                parameterNames,
                // A null parameterNames is rejected by the overload below before the modifiers are read.
                parameterNames is null ? Array.Empty<ParameterPassingMode>() : new ParameterPassingMode[parameterNames.Count],
                rules,
                isConstructor)
        {
        }

        /// <summary>Initializes a new model.</summary>
        /// <param name="namespace">Containing namespace, or empty for global.</param>
        /// <param name="containingTypeName">Containing type name including generic arity.</param>
        /// <param name="methodName">The simple name of the method.</param>
        /// <param name="methodSignature">Full partial method signature source text, or the private validator signature for constructors.</param>
        /// <param name="parameterNames">All parameter names in declaration order. Copied on construction.</param>
        /// <param name="parameterModifiers">
        /// The passing mode of each parameter, aligned by index with <paramref name="parameterNames"/>. Copied on construction.
        /// </param>
        /// <param name="rules">Validation rules for parameters. Copied on construction.</param>
        /// <param name="isConstructor">
        /// <see langword="true"/> when the model describes a <c>[Guarded]</c> constructor. The emitted
        /// method only validates; it does not forward to a Core method.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="namespace"/>, <paramref name="containingTypeName"/>, <paramref name="methodSignature"/>,
        /// <paramref name="parameterNames"/>, <paramref name="parameterModifiers"/> or <paramref name="rules"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// As for the overload that takes containing type kinds.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">An element of <paramref name="parameterModifiers"/> is not a defined <see cref="ParameterPassingMode"/> value.</exception>
        public GuardedMethodModel(
            string @namespace,
            string containingTypeName,
            string methodName,
            string methodSignature,
            IReadOnlyList<string> parameterNames,
            IReadOnlyList<ParameterPassingMode> parameterModifiers,
            IReadOnlyList<GuardRule> rules,
            bool isConstructor = false)
            : this(
                @namespace,
                containingTypeName,
                methodName,
                methodSignature,
                parameterNames,
                parameterModifiers,
                rules,
                DefaultContainingTypeKinds(containingTypeName),
                isConstructor)
        {
        }

        /// <summary>Initializes a new model.</summary>
        /// <param name="namespace">Containing namespace, or empty for global.</param>
        /// <param name="containingTypeName">Containing type name including generic arity.</param>
        /// <param name="methodName">The simple name of the method.</param>
        /// <param name="methodSignature">Full partial method signature source text, or the private validator signature for constructors.</param>
        /// <param name="parameterNames">All parameter names in declaration order. Copied on construction.</param>
        /// <param name="parameterModifiers">
        /// The passing mode of each parameter, aligned by index with <paramref name="parameterNames"/>. Copied on construction.
        /// </param>
        /// <param name="rules">Validation rules for parameters. Copied on construction.</param>
        /// <param name="containingTypeKinds">
        /// The declaration keyword of each containing type, outermost first, aligned by index with the
        /// <c>+</c>-separated segments of <paramref name="containingTypeName"/>. Copied on construction.
        /// </param>
        /// <param name="isConstructor">
        /// <see langword="true"/> when the model describes a <c>[Guarded]</c> constructor. The emitted
        /// method only validates; it does not forward to a Core method.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="namespace"/>, <paramref name="containingTypeName"/>, <paramref name="methodSignature"/>,
        /// <paramref name="parameterNames"/>, <paramref name="parameterModifiers"/>, <paramref name="rules"/> or
        /// <paramref name="containingTypeKinds"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="containingTypeName"/> is empty or whitespace; <paramref name="methodSignature"/> is empty,
        /// whitespace, or has no <c>(</c>; an element of <paramref name="rules"/> is <see langword="null"/>;
        /// an element of <paramref name="parameterNames"/> is <see langword="null"/>, empty or whitespace; two
        /// elements of <paramref name="parameterNames"/> are equal (ordinal); a rule's <c>ParameterName</c>
        /// is not in <paramref name="parameterNames"/>; <paramref name="parameterModifiers"/> does not have
        /// the same number of elements as <paramref name="parameterNames"/>; <paramref name="containingTypeKinds"/>
        /// does not have one element per <c>+</c>-separated segment of <paramref name="containingTypeName"/>; or an
        /// element of <paramref name="containingTypeKinds"/> is not one of <c>class</c>, <c>struct</c>, <c>record</c>,
        /// <c>record struct</c>, <c>interface</c> or <c>ref struct</c>.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">An element of <paramref name="parameterModifiers"/> is not a defined <see cref="ParameterPassingMode"/> value.</exception>
        public GuardedMethodModel(
            string @namespace,
            string containingTypeName,
            string methodName,
            string methodSignature,
            IReadOnlyList<string> parameterNames,
            IReadOnlyList<ParameterPassingMode> parameterModifiers,
            IReadOnlyList<GuardRule> rules,
            IReadOnlyList<string> containingTypeKinds,
            bool isConstructor = false)
        {
            if (@namespace is null)
            {
                throw new ArgumentNullException(nameof(@namespace));
            }

            if (containingTypeName is null)
            {
                throw new ArgumentNullException(nameof(containingTypeName));
            }

            if (string.IsNullOrWhiteSpace(containingTypeName))
            {
                throw new ArgumentException("Containing type name cannot be empty.", nameof(containingTypeName));
            }

            if (containingTypeKinds is null)
            {
                throw new ArgumentNullException(nameof(containingTypeKinds));
            }

            if (containingTypeKinds.Count != containingTypeName.Split('+').Length)
            {
                throw new ArgumentException(
                    "Containing type kinds must have one entry per segment of containingTypeName.",
                    nameof(containingTypeKinds));
            }

            var kindCopy = ImmutableArray.CreateBuilder<string>(containingTypeKinds.Count);
            foreach (string kind in containingTypeKinds)
            {
                if (kind is null || !_validContainingTypeKinds.Contains(kind))
                {
                    throw new ArgumentException($"Unknown containing type kind '{kind}'.", nameof(containingTypeKinds));
                }

                kindCopy.Add(kind);
            }

            if (methodSignature is null)
            {
                throw new ArgumentNullException(nameof(methodSignature));
            }

            if (string.IsNullOrWhiteSpace(methodSignature) || methodSignature.IndexOf('(') < 0)
            {
                throw new ArgumentException("Method signature must contain a parameter list.", nameof(methodSignature));
            }

            if (rules is null)
            {
                throw new ArgumentNullException(nameof(rules));
            }

            var ruleCopy = ImmutableArray.CreateBuilder<GuardRule>(rules.Count);
            foreach (GuardRule rule in rules)
            {
                if (rule is null)
                {
                    throw new ArgumentException("Rules cannot contain null.", nameof(rules));
                }

                ruleCopy.Add(rule);
            }

            if (parameterNames is null)
            {
                throw new ArgumentNullException(nameof(parameterNames));
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            var nameCopy = ImmutableArray.CreateBuilder<string>(parameterNames.Count);
            foreach (string name in parameterNames)
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    throw new ArgumentException("Parameter names cannot be empty.", nameof(parameterNames));
                }

                if (!names.Add(name))
                {
                    throw new ArgumentException($"Duplicate parameter name '{name}'.", nameof(parameterNames));
                }

                nameCopy.Add(name);
            }

            if (parameterModifiers is null)
            {
                throw new ArgumentNullException(nameof(parameterModifiers));
            }

            if (parameterModifiers.Count != nameCopy.Count)
            {
                throw new ArgumentException(
                    "Parameter modifiers must have one entry per parameter name.",
                    nameof(parameterModifiers));
            }

            var modifierCopy = ImmutableArray.CreateBuilder<ParameterPassingMode>(parameterModifiers.Count);
            foreach (ParameterPassingMode mode in parameterModifiers)
            {
                if (!Enum.IsDefined(typeof(ParameterPassingMode), mode))
                {
                    throw new ArgumentOutOfRangeException(nameof(parameterModifiers), mode, "Unknown parameter passing mode.");
                }

                modifierCopy.Add(mode);
            }

            foreach (GuardRule rule in ruleCopy)
            {
                if (!names.Contains(rule.ParameterName))
                {
                    throw new ArgumentException(
                        $"Rule parameter '{rule.ParameterName}' is not in parameterNames.",
                        nameof(rules));
                }
            }

            Namespace = @namespace;
            ContainingTypeName = containingTypeName;
            MethodName = methodName;
            MethodSignature = methodSignature;
            _parameterNames = nameCopy.MoveToImmutable();
            _parameterModifiers = modifierCopy.MoveToImmutable();
            _rules = ruleCopy.MoveToImmutable();
            _containingTypeKinds = kindCopy.MoveToImmutable();
            IsConstructor = isConstructor;
        }

        private static IReadOnlyList<string> DefaultContainingTypeKinds(string? containingTypeName)
        {
            if (containingTypeName is null)
            {
                return Array.Empty<string>();
            }

            return Enumerable.Repeat("class", containingTypeName.Split('+').Length).ToArray();
        }

        /// <summary>Gets the containing namespace.</summary>
        public string Namespace { get; }

        /// <summary>Gets the containing type name.</summary>
        public string ContainingTypeName { get; }

        /// <summary>
        /// Gets the declaration keyword of each containing type, outermost first, aligned by index with the
        /// <c>+</c>-separated segments of <see cref="ContainingTypeName"/>. Each value is <c>class</c>,
        /// <c>struct</c>, <c>record</c>, <c>record struct</c>, <c>interface</c> or <c>ref struct</c>.
        /// </summary>
        public IReadOnlyList<string> ContainingTypeKinds => _containingTypeKinds;

        /// <summary>Gets the simple method name.</summary>
        public string MethodName { get; }

        /// <summary>Gets the partial method signature.</summary>
        public string MethodSignature { get; }

        /// <summary>Gets all parameter names in declaration order.</summary>
        public IReadOnlyList<string> ParameterNames => _parameterNames;

        /// <summary>Gets the passing mode of each parameter, aligned by index with <see cref="ParameterNames"/>.</summary>
        public IReadOnlyList<ParameterPassingMode> ParameterModifiers => _parameterModifiers;

        /// <summary>Gets the validation rules.</summary>
        public IReadOnlyList<GuardRule> Rules => _rules;

        /// <summary>Gets a value indicating whether the model describes a <c>[Guarded]</c> constructor.</summary>
        public bool IsConstructor { get; }

        /// <inheritdoc />
        public bool Equals(GuardedMethodModel? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            if (!string.Equals(Namespace, other.Namespace, StringComparison.Ordinal)) return false;
            if (!string.Equals(ContainingTypeName, other.ContainingTypeName, StringComparison.Ordinal)) return false;
            if (!SequenceEqual(ContainingTypeKinds, other.ContainingTypeKinds, StringComparer.Ordinal))
            {
                return false;
            }

            if (!string.Equals(MethodName, other.MethodName, StringComparison.Ordinal)) return false;
            if (!string.Equals(MethodSignature, other.MethodSignature, StringComparison.Ordinal)) return false;
            if (IsConstructor != other.IsConstructor) return false;
            if (!SequenceEqual(ParameterNames, other.ParameterNames, StringComparer.Ordinal)) return false;
            if (!SequenceEqual(ParameterModifiers, other.ParameterModifiers, EqualityComparer<ParameterPassingMode>.Default))
            {
                return false;
            }

            return SequenceEqual(Rules, other.Rules, EqualityComparer<GuardRule>.Default);
        }

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as GuardedMethodModel);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Namespace?.GetHashCode() ?? 0;
                hash = HashHelper.Combine(hash, ContainingTypeName?.GetHashCode() ?? 0);
                if (ContainingTypeKinds is not null)
                {
                    for (int i = 0; i < ContainingTypeKinds.Count; i++)
                    {
                        hash = HashHelper.Combine(hash, ContainingTypeKinds[i]?.GetHashCode() ?? 0);
                    }
                }
                hash = HashHelper.Combine(hash, MethodName?.GetHashCode() ?? 0);
                hash = HashHelper.Combine(hash, MethodSignature?.GetHashCode() ?? 0);
                hash = HashHelper.Combine(hash, IsConstructor.GetHashCode());
                if (ParameterNames is not null)
                {
                    for (int i = 0; i < ParameterNames.Count; i++)
                    {
                        hash = HashHelper.Combine(hash, ParameterNames[i]?.GetHashCode() ?? 0);
                    }
                }
                if (ParameterModifiers is not null)
                {
                    for (int i = 0; i < ParameterModifiers.Count; i++)
                    {
                        hash = HashHelper.Combine(hash, (int)ParameterModifiers[i]);
                    }
                }
                if (Rules is not null)
                {
                    for (int i = 0; i < Rules.Count; i++)
                    {
                        hash = HashHelper.Combine(hash, Rules[i]?.GetHashCode() ?? 0);
                    }
                }
                return hash;
            }
        }

        private static bool SequenceEqual<T>(IReadOnlyList<T>? left, IReadOnlyList<T>? right, IEqualityComparer<T> comparer)
        {
            if (ReferenceEquals(left, right)) return true;
            if (left is null || right is null) return false;
            if (left.Count != right.Count) return false;
            for (int i = 0; i < left.Count; i++)
            {
                if (!comparer.Equals(left[i], right[i])) return false;
            }
            return true;
        }
    }
}

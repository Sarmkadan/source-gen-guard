using System;

namespace SourceGenGuard
{
    /// <summary>
    /// Marks a method or constructor whose parameters should have validation code generated.
    /// The method must be declared <c>partial</c>; the generator emits the validating implementation.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor, Inherited = false)]
    public sealed class GuardedAttribute : Attribute
    {
    }

    /// <summary>
    /// Requires the annotated reference-type parameter to be non-null.
    /// Generates <c>throw new ArgumentNullException(nameof(param))</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class NotNullAttribute : Attribute
    {
    }

    /// <summary>
    /// Requires the annotated <see cref="string"/> parameter to be non-null and non-empty.
    /// Whitespace-only strings are rejected too, unless <c>AllowWhitespace</c> is <c>true</c>.
    /// </summary>
    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class NotEmptyAttribute : Attribute
    {
        /// <summary>When true, whitespace-only strings are accepted; by default (false) null, empty and whitespace-only strings are rejected.</summary>
        public bool AllowWhitespace { get; set; }
    }

    /// <summary>
    /// Requires the annotated numeric parameter to fall within an inclusive range.
    /// </summary>
    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class RangeAttribute : Attribute
    {
        /// <summary>Initializes a new instance with inclusive bounds.</summary>
        /// <param name="min">Minimum allowed value.</param>
        /// <param name="max">Maximum allowed value.</param>
        public RangeAttribute(double min, double max)
        {
            Min = min;
            Max = max;
        }

        /// <summary>Gets the inclusive lower bound.</summary>
        public double Min { get; }

        /// <summary>Gets the inclusive upper bound.</summary>
        public double Max { get; }
    }

    /// <summary>
    /// Requires the annotated numeric parameter to be strictly positive.
    /// </summary>
    [AttributeUsage(AttributeTargets.Parameter, Inherited = false)]
    public sealed class PositiveAttribute : Attribute
    {
    }
}

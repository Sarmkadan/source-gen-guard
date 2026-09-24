using System;
using SourceGenGuard.Model;

namespace SourceGenGuard.Emit
{
    /// <summary>
    /// Produces C# source text for a <see cref="GuardedMethodModel"/>.
    /// </summary>
    public interface IGuardEmitter
    {
        /// <summary>
        /// Emits a complete compilation unit containing the partial method implementation
        /// with all validation checks for <paramref name="model"/>.
        /// </summary>
        /// <param name="model">Method model to emit.</param>
        /// <returns>C# source text.</returns>
        string Emit(GuardedMethodModel model);

        /// <summary>
        /// Emits the single validation statement for one rule, e.g.
        /// <c>if (x is null) throw new ArgumentNullException(nameof(x));</c>.
        /// </summary>
        /// <param name="rule">Rule to emit.</param>
        /// <returns>One or more C# statements.</returns>
        string EmitRule(GuardRule rule);
    }

    /// <summary>
    /// Default <see cref="IGuardEmitter"/> that writes plain <c>if/throw</c> statements
    /// using <see cref="ArgumentException"/> family exceptions.
    /// </summary>
    public sealed class ThrowingGuardEmitter : IGuardEmitter
    {
        /// <inheritdoc />
        public string Emit(GuardedMethodModel model)
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public string EmitRule(GuardRule rule)
        {
            throw new NotImplementedException();
        }
    }
}

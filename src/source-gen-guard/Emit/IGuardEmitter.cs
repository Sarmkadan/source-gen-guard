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
        /// <exception cref="System.ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
        string Emit(GuardedMethodModel model);

        /// <summary>
        /// Emits the single validation statement for one rule, e.g.
        /// <c>if (x is null) throw new ArgumentNullException(nameof(x));</c>.
        /// </summary>
        /// <param name="rule">Rule to emit.</param>
        /// <returns>One or more C# statements.</returns>
        /// <exception cref="System.ArgumentNullException"><paramref name="rule"/> is <see langword="null"/>.</exception>
        string EmitRule(GuardRule rule);
    }
}

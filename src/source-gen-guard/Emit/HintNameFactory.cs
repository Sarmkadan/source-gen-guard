using System;
using SourceGenGuard.Model;

namespace SourceGenGuard.Emit
{
    /// <summary>
    /// Creates deterministic hint names for generated source files.
    /// </summary>
    public static class HintNameFactory
    {
        /// <summary>
        /// Creates a hint name for the generated file corresponding to <paramref name="model"/>.
        /// The name follows the pattern <c>{Namespace}.{Type}.{Method}.g.cs</c>.
        /// </summary>
        /// <param name="model">The guarded method model.</param>
        /// <returns>A hint name ending in <c>.g.cs</c>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
        public static string Create(GuardedMethodModel model)
        {
            if (model is null)
                throw new ArgumentNullException(nameof(model));

            string prefix = string.IsNullOrEmpty(model.Namespace)
                ? ""
                : model.Namespace + ".";

            return prefix + model.ContainingTypeName + "." + model.MethodName + ".g.cs";
        }
    }
}

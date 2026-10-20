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

            // Sanitize characters that are invalid in hint names (e.g. angle brackets from generics).
            string typeName = SanitizeHintName(model.ContainingTypeName);

            return prefix + typeName + "." + model.MethodName + ".g.cs";
        }

        /// <summary>
        /// Creates a hint name for an overloaded method, using a disambiguating index.
        /// </summary>
        /// <param name="model">The guarded method model.</param>
        /// <param name="overloadIndex">Zero-based index among overloads of the same name.</param>
        /// <returns>A hint name ending in <c>.g.cs</c>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
        public static string Create(GuardedMethodModel model, int overloadIndex)
        {
            if (model is null)
                throw new ArgumentNullException(nameof(model));

            string prefix = string.IsNullOrEmpty(model.Namespace)
                ? ""
                : model.Namespace + ".";

            string typeName = SanitizeHintName(model.ContainingTypeName);

            if (overloadIndex <= 0)
                return prefix + typeName + "." + model.MethodName + ".g.cs";

            return prefix + typeName + "." + model.MethodName + "_" + overloadIndex + ".g.cs";
        }

        private static string SanitizeHintName(string name)
        {
            // Replace characters invalid in hint names: < > , with underscores.
            var sb = new System.Text.StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                if (c == '<' || c == '>' || c == ',')
                    sb.Append('_');
                else
                    sb.Append(c);
            }
            return sb.ToString();
        }
    }
}

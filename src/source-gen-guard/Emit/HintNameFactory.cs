using System;
using System.Globalization;
using System.Text;
using SourceGenGuard.Model;

namespace SourceGenGuard.Emit
{
    /// <summary>
    /// Creates deterministic, unique hint names for generated source files.
    /// </summary>
    internal static class HintNameFactory
    {
        /// <summary>Maximum total length of a hint name, including the <c>.g.cs</c> suffix.</summary>
        private const int _maxLength = 200;

        private const string _extension = ".g.cs";

        private const uint _fnvOffsetBasis = 2166136261;

        private const uint _fnvPrime = 16777619;

        /// <summary>
        /// Creates the hint name for the generated file corresponding to <paramref name="model"/>.
        /// The name is <c>{Namespace}.{ContainingType}.{Method}_{hash}.g.cs</c>, where <c>hash</c> is
        /// the FNV-1a hash of the full method signature, so overloads never collide. The base part
        /// is truncated first when the total length would exceed 200 characters.
        /// </summary>
        /// <param name="model">The guarded method model.</param>
        /// <returns>A hint name made of ASCII letters, digits, <c>.</c>, <c>_</c> and <c>-</c>, ending in <c>.g.cs</c>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="model"/> is <see langword="null"/>.</exception>
        public static string Create(GuardedMethodModel model)
        {
            if (model is null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            string methodName = ParseMethodName(model.MethodSignature);
            string qualifiedName = string.IsNullOrEmpty(model.Namespace)
                ? model.ContainingTypeName + "." + methodName
                : model.Namespace + "." + model.ContainingTypeName + "." + methodName;

            string suffix = "_" + Fnv1a32(model.MethodSignature).ToString("x8", CultureInfo.InvariantCulture) + _extension;
            string baseName = Sanitize(qualifiedName);

            int maxBaseLength = _maxLength - suffix.Length;
            if (baseName.Length > maxBaseLength)
            {
                baseName = baseName.Substring(0, maxBaseLength);
            }

            return baseName + suffix;
        }

        /// <summary>
        /// Extracts the simple method name: the identifier before the first <c>(</c>, without a type parameter list.
        /// </summary>
        private static string ParseMethodName(string signature)
        {
            int paren = signature.IndexOf('(');
            string head = (paren < 0 ? signature : signature.Substring(0, paren)).TrimEnd();

            if (head.EndsWith(">", StringComparison.Ordinal))
            {
                int depth = 0;
                for (int i = head.Length - 1; i >= 0; i--)
                {
                    if (head[i] == '>')
                    {
                        depth++;
                    }
                    else if (head[i] == '<' && --depth == 0)
                    {
                        head = head.Substring(0, i).TrimEnd();
                        break;
                    }
                }
            }

            int start = head.Length;
            while (start > 0 && IsIdentifierChar(head[start - 1]))
            {
                start--;
            }

            return head.Substring(start);
        }

        private static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '@';

        /// <summary>
        /// Replaces characters that are not allowed in hint names: <c>+</c> becomes <c>.</c>,
        /// and any other character outside ASCII letters, digits, <c>.</c>, <c>_</c> and <c>-</c> becomes <c>_</c>.
        /// Non-ASCII characters are replaced so names stay portable across file systems; the hash keeps them unique.
        /// </summary>
        private static string Sanitize(string name)
        {
            var sb = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                if (c == '+')
                {
                    sb.Append('.');
                }
                else if ((c < 128 && char.IsLetterOrDigit(c)) || c == '.' || c == '_' || c == '-')
                {
                    sb.Append(c);
                }
                else
                {
                    sb.Append('_');
                }
            }

            return sb.ToString().TrimStart('.');
        }

        /// <summary>Computes the 32-bit FNV-1a hash of <paramref name="text"/> over its UTF-16 code units.</summary>
        private static uint Fnv1a32(string text)
        {
            unchecked
            {
                uint hash = _fnvOffsetBasis;
                foreach (char c in text)
                {
                    hash ^= c;
                    hash *= _fnvPrime;
                }

                return hash;
            }
        }
    }
}

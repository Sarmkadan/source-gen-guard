using System;

namespace SourceGenGuard.Emit
{
    /// <summary>
    /// Splits a rendered method signature (as produced by the model factory) into its return type and simple name.
    /// </summary>
    internal static class SignatureParser
    {
        /// <summary>
        /// Splits <paramref name="signature"/> such as <c>public partial (int a, string b) Get&lt;T&gt;(T x) where T : new()</c>
        /// into the return type <c>(int a, string b)</c> and the name <c>Get</c>. The parameter list is the one that
        /// matches the last top-level <c>)</c> before an optional <c>where</c> clause, so parentheses in the return type
        /// (tuples) and in constraints (<c>new()</c>) do not affect the result. Leading modifiers are dropped from the
        /// return type; the name excludes its type parameter list and any <c>@</c> prefix.
        /// </summary>
        /// <param name="signature">A single-line method signature with a parameter list.</param>
        /// <param name="returnType">The return type with leading modifiers removed.</param>
        /// <param name="methodName">The simple method name.</param>
        /// <exception cref="ArgumentException">The signature has no parameter list or no name before it.</exception>
        public static void Split(string signature, out string returnType, out string methodName)
        {
            int whereStart = FindWhereClause(signature);
            int close = SkipWhitespaceBackward(signature, whereStart) - 1;
            if (close < 0 || signature[close] != ')')
                throw new ArgumentException("Method signature must contain a parameter list.", nameof(signature));

            int paren = FindMatchingOpenParen(signature, close);
            if (paren < 0)
                throw new ArgumentException("Method signature must contain a parameter list.", nameof(signature));

            // Walk back from '(' over an optional type-parameter list, then read the identifier.
            int end = SkipWhitespaceBackward(signature, paren);
            if (end > 0 && signature[end - 1] == '>')
            {
                int depth = 0;
                for (int i = end - 1; i >= 0; i--)
                {
                    if (signature[i] == '>')
                    {
                        depth++;
                    }
                    else if (signature[i] == '<' && --depth == 0)
                    {
                        end = SkipWhitespaceBackward(signature, i);
                        break;
                    }
                }
            }

            int start = end;
            while (start > 0 && IsIdentifierChar(signature[start - 1]))
                start--;

            if (start == end)
                throw new ArgumentException("Method signature must contain a method name before the parameter list.", nameof(signature));

            methodName = signature.Substring(start, end - start);

            // Drop leading modifiers; whatever remains before the name is the return type.
            string rest = signature.Substring(0, start).Trim();
            int space;
            while ((space = rest.IndexOf(' ')) > 0 && IsModifier(rest.Substring(0, space)))
            {
                rest = rest.Substring(space + 1).TrimStart();
            }

            returnType = rest;
        }

        /// <summary>
        /// Returns the index of the <c>where</c> keyword that starts the constraint clause, or the signature length when
        /// there is none. The keyword counts only outside parentheses and type argument lists, directly after a <c>)</c>.
        /// </summary>
        private static int FindWhereClause(string signature)
        {
            int parenDepth = 0;
            int angleDepth = 0;
            for (int i = 0; i < signature.Length; i++)
            {
                char c = signature[i];
                switch (c)
                {
                    case '(':
                        parenDepth++;
                        break;

                    case ')':
                        parenDepth--;
                        break;

                    case '<':
                        angleDepth++;
                        break;

                    case '>':
                        if (angleDepth > 0)
                            angleDepth--;
                        break;

                    case 'w':
                        if (parenDepth == 0 && angleDepth == 0 && IsWhereKeywordAt(signature, i))
                            return i;
                        break;
                }
            }

            return signature.Length;
        }

        private static bool IsWhereKeywordAt(string signature, int index)
        {
            if (index == 0 || !char.IsWhiteSpace(signature[index - 1]))
                return false;

            if (index + 5 >= signature.Length || string.CompareOrdinal(signature, index, "where", 0, 5) != 0)
                return false;

            if (!char.IsWhiteSpace(signature[index + 5]))
                return false;

            int previous = SkipWhitespaceBackward(signature, index);
            return previous > 0 && signature[previous - 1] == ')';
        }

        /// <summary>
        /// Returns the index of the <c>(</c> that matches the <c>)</c> at <paramref name="close"/>, or -1 if none.
        /// </summary>
        private static int FindMatchingOpenParen(string signature, int close)
        {
            int depth = 0;
            for (int i = close; i >= 0; i--)
            {
                if (signature[i] == ')')
                {
                    depth++;
                }
                else if (signature[i] == '(' && --depth == 0)
                {
                    return i;
                }
            }

            return -1;
        }

        private static int SkipWhitespaceBackward(string text, int index)
        {
            while (index > 0 && char.IsWhiteSpace(text[index - 1]))
                index--;
            return index;
        }

        private static bool IsIdentifierChar(char c)
        {
            return char.IsLetterOrDigit(c) || c == '_';
        }

        private static bool IsModifier(string word)
        {
            switch (word)
            {
                case "public":
                case "private":
                case "protected":
                case "internal":
                case "static":
                case "partial":
                case "virtual":
                case "override":
                case "abstract":
                case "sealed":
                case "extern":
                case "readonly":
                case "unsafe":
                case "new":
                case "async":
                    return true;

                default:
                    return false;
            }
        }
    }
}

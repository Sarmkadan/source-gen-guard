namespace SourceGenGuard.Model
{
    /// <summary>
    /// Shared hash-combining helpers for the immutable model types.
    /// </summary>
    internal static class HashHelper
    {
        /// <summary>Combines two hash codes into one using a multiply-xor step.</summary>
        /// <param name="h1">The accumulated hash code.</param>
        /// <param name="h2">The hash code to fold in.</param>
        /// <returns>The combined hash code.</returns>
        internal static int Combine(int h1, int h2)
        {
            unchecked
            {
                return (h1 * 397) ^ h2;
            }
        }
    }
}

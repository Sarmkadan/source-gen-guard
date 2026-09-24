using System;
using Microsoft.CodeAnalysis;

namespace SourceGenGuard
{
    /// <summary>
    /// Incremental source generator entry point. Discovers methods annotated with
    /// <see cref="GuardedAttribute"/> and emits partial method bodies containing
    /// argument validation derived from parameter attributes.
    /// </summary>
    [Generator(LanguageNames.CSharp)]
    public sealed class GuardGenerator : IIncrementalGenerator
    {
        /// <summary>Hint name of the generated attributes file.</summary>
        public const string AttributesHintName = "SourceGenGuard.Attributes.g.cs";

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            throw new NotImplementedException();
        }
    }
}

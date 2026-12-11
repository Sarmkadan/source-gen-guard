using System;
using Microsoft.CodeAnalysis.Diagnostics;
using SourceGenGuard.Emit;
using SourceGenGuard.Model;

namespace SourceGenGuard
{
    /// <summary>
    /// Generator options read from MSBuild properties exposed to the compiler through
    /// <c>CompilerVisibleProperty</c> (see <c>build/SourceGenGuard.props</c>). Options are compared by value
    /// so the incremental pipeline only re-runs emission when they actually change.
    /// </summary>
    internal sealed class GuardGeneratorOptions : IEquatable<GuardGeneratorOptions>
    {
        /// <summary>The <c>build_property</c> key for <see cref="EmitAttributes"/>.</summary>
        internal const string EmitAttributesKey = "build_property.SourceGenGuard_EmitAttributes";

        /// <summary>The <c>build_property</c> key for <see cref="CoreMethodSuffix"/>.</summary>
        internal const string CoreMethodSuffixKey = "build_property.SourceGenGuard_CoreMethodSuffix";

        /// <summary>The default value of <see cref="EmitAttributes"/>.</summary>
        internal const bool DefaultEmitAttributes = true;

        /// <summary>The default value of <see cref="CoreMethodSuffix"/>.</summary>
        internal const string DefaultCoreMethodSuffix = "Core";

        /// <summary>
        /// Initializes a new instance of the <see cref="GuardGeneratorOptions"/> class.
        /// </summary>
        /// <param name="emitAttributes">
        /// Whether the guard attributes are expected to be embedded into the consumer compilation.
        /// The generator does not act on this value: the post-init output cannot depend on options. The
        /// <c>build/SourceGenGuard.targets</c> file maps <c>SourceGenGuard_EmitAttributes=false</c> to the
        /// <c>SOURCEGENGUARD_EXCLUDE_ATTRIBUTES</c> define, which removes the attributes from the compilation.
        /// </param>
        /// <param name="coreMethodSuffix">
        /// The suffix appended to the method name for the delegated call to the core implementation.
        /// </param>
        public GuardGeneratorOptions(bool emitAttributes = DefaultEmitAttributes, string coreMethodSuffix = DefaultCoreMethodSuffix)
        {
            EmitAttributes = emitAttributes;
            CoreMethodSuffix = coreMethodSuffix;
        }

        /// <summary>
        /// Gets a value indicating whether the guard attributes should be emitted.
        /// Informational only: the generator output does not change with it. Setting <c>SourceGenGuard_EmitAttributes</c>
        /// to <c>false</c> defines <c>SOURCEGENGUARD_EXCLUDE_ATTRIBUTES</c> through <c>build/SourceGenGuard.targets</c>.
        /// </summary>
        public bool EmitAttributes { get; }

        /// <summary>
        /// Gets the suffix appended to the method name for the delegated core call.
        /// </summary>
        public string CoreMethodSuffix { get; }

        /// <summary>
        /// Reads the options from the global analyzer config options of a compilation.
        /// Invalid or missing values fall back to their defaults.
        /// </summary>
        /// <param name="options">The global analyzer config options exposing the <c>build_property</c> values.</param>
        /// <returns>The resolved options.</returns>
        public static GuardGeneratorOptions From(AnalyzerConfigOptions options)
        {
            bool emitAttributes = DefaultEmitAttributes;
            if (options.TryGetValue(EmitAttributesKey, out string? emitValue) &&
                bool.TryParse(emitValue, out bool parsedEmit))
            {
                emitAttributes = parsedEmit;
            }

            string coreMethodSuffix = DefaultCoreMethodSuffix;
            if (options.TryGetValue(CoreMethodSuffixKey, out string? suffixValue) && suffixValue is not null)
            {
                string trimmed = suffixValue.Trim();
                if (ThrowingGuardEmitter.IsValidIdentifierSuffix(trimmed))
                {
                    coreMethodSuffix = trimmed;
                }
            }

            return new GuardGeneratorOptions(emitAttributes, coreMethodSuffix);
        }

        /// <inheritdoc />
        public bool Equals(GuardGeneratorOptions? other)
        {
            if (other is null)
            {
                return false;
            }

            if (ReferenceEquals(this, other))
            {
                return true;
            }

            return EmitAttributes == other.EmitAttributes
                && string.Equals(CoreMethodSuffix, other.CoreMethodSuffix, StringComparison.Ordinal);
        }

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as GuardGeneratorOptions);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = EmitAttributes ? 1 : 0;
                return HashHelper.Combine(hash, CoreMethodSuffix.GetHashCode());
            }
        }
    }
}

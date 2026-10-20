using System;
using Microsoft.CodeAnalysis;

namespace SourceGenGuard.Diagnostics
{
    /// <summary>
    /// Lightweight, equatable snapshot of a diagnostic to report.
    /// Carries no Roslyn symbols so it is safe to cache in the incremental pipeline.
    /// </summary>
    internal sealed class DiagnosticInfo : IEquatable<DiagnosticInfo>
    {
        /// <summary>Initializes a new diagnostic info.</summary>
        /// <param name="descriptor">The diagnostic descriptor to report.</param>
        /// <param name="location">Source location of the diagnostic.</param>
        /// <param name="messageArgs">Format arguments for the descriptor's message.</param>
        public DiagnosticInfo(DiagnosticDescriptor descriptor, Location location, params string[] messageArgs)
        {
            Descriptor = descriptor;
            Location = location;
            MessageArgs = messageArgs;
        }

        /// <summary>Gets the diagnostic descriptor.</summary>
        public DiagnosticDescriptor Descriptor { get; }

        /// <summary>Gets the source location.</summary>
        public Location Location { get; }

        /// <summary>Gets the message format arguments.</summary>
        public string[] MessageArgs { get; }

        /// <inheritdoc />
        public bool Equals(DiagnosticInfo? other)
        {
            if (other is null) return false;
            if (ReferenceEquals(this, other)) return true;
            return Descriptor.Id == other.Descriptor.Id
                && Location == other.Location;
        }

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as DiagnosticInfo);

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                return (Descriptor.Id.GetHashCode() * 397) ^ Location.GetHashCode();
            }
        }
    }
}

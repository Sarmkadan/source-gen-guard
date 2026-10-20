namespace SourceGenGuard
{
    /// <summary>
    /// Centralizes the fully-qualified metadata names used by
    /// <c>ForAttributeWithMetadataName</c> registrations.
    /// </summary>
    internal static class AttributeSource
    {
        /// <summary>Metadata name of <see cref="GuardedAttribute"/>.</summary>
        public const string GuardedAttributeMetadataName = "SourceGenGuard.GuardedAttribute";

        /// <summary>Metadata name of <see cref="NotNullAttribute"/>.</summary>
        public const string NotNullAttributeMetadataName = "SourceGenGuard.NotNullAttribute";

        /// <summary>Metadata name of <see cref="NotEmptyAttribute"/>.</summary>
        public const string NotEmptyAttributeMetadataName = "SourceGenGuard.NotEmptyAttribute";

        /// <summary>Metadata name of <see cref="RangeAttribute"/>.</summary>
        public const string RangeAttributeMetadataName = "SourceGenGuard.RangeAttribute";

        /// <summary>Metadata name of <see cref="PositiveAttribute"/>.</summary>
        public const string PositiveAttributeMetadataName = "SourceGenGuard.PositiveAttribute";
    }
}

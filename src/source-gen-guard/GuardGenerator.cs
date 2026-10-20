using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SourceGenGuard.Diagnostics;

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
            // --- SGG0003: orphan guard detection ---
            var notNullOrphans = RegisterOrphanProvider(context, AttributeSource.NotNullAttributeMetadataName, "OrphanGuards_NotNull");
            var notEmptyOrphans = RegisterOrphanProvider(context, AttributeSource.NotEmptyAttributeMetadataName, "OrphanGuards_NotEmpty");
            var rangeOrphans = RegisterOrphanProvider(context, AttributeSource.RangeAttributeMetadataName, "OrphanGuards_Range");
            var positiveOrphans = RegisterOrphanProvider(context, AttributeSource.PositiveAttributeMetadataName, "OrphanGuards_Positive");

            var combined = notNullOrphans.Collect()
                .Combine(notEmptyOrphans.Collect())
                .Combine(rangeOrphans.Collect())
                .Combine(positiveOrphans.Collect());

            context.RegisterSourceOutput(combined, static (spc, tuple) =>
            {
                var seen = new HashSet<(string filePath, int start, string paramName)>();

                ReportAll(spc, tuple.Left.Left.Left, seen);
                ReportAll(spc, tuple.Left.Left.Right, seen);
                ReportAll(spc, tuple.Left.Right, seen);
                ReportAll(spc, tuple.Right, seen);
            });
        }

        private static IncrementalValuesProvider<DiagnosticInfo> RegisterOrphanProvider(
            IncrementalGeneratorInitializationContext context,
            string metadataName,
            string trackingName)
        {
            return context.SyntaxProvider
                .ForAttributeWithMetadataName<ImmutableArray<DiagnosticInfo>>(
                    metadataName,
                    predicate: static (node, _) => node is ParameterSyntax,
                    transform: static (ctx, ct) => OrphanGuardDetector.Detect(ctx, ct))
                .SelectMany(static (diags, _) => diags)
                .WithTrackingName(trackingName);
        }

        private static void ReportAll(
            SourceProductionContext spc,
            ImmutableArray<DiagnosticInfo> diagnostics,
            HashSet<(string filePath, int start, string paramName)> seen)
        {
            foreach (var info in diagnostics)
            {
                var span = info.Location.SourceSpan;
                var filePath = info.Location.SourceTree?.FilePath ?? string.Empty;
                var paramName = info.MessageArgs.Length > 0 ? info.MessageArgs[0] : string.Empty;
                var key = (filePath, span.Start, paramName);

                if (!seen.Add(key))
                    continue;

                spc.ReportDiagnostic(
                    Diagnostic.Create(info.Descriptor, info.Location, (object[])info.MessageArgs));
            }
        }
    }
}

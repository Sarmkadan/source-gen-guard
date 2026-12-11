using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SourceGenGuard.Diagnostics;
using SourceGenGuard.Emit;
using SourceGenGuard.Model;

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
            // Post-init: inject the attribute source so consumers need no runtime reference.
            // This output cannot depend on options; SOURCEGENGUARD_EXCLUDE_ATTRIBUTES disables it instead.
            context.RegisterPostInitializationOutput(static ctx =>
            {
                ctx.AddSource(AttributesHintName, AttributeSource.Text);
            });

            // --- MSBuild options (SourceGenGuard_* CompilerVisibleProperty values) ---
            var options = context.AnalyzerConfigOptionsProvider
                .Select(static (p, _) => GuardGeneratorOptions.From(p.GlobalOptions));

            // --- Main pipeline: [Guarded] methods ---
            var guardedMethods = context.SyntaxProvider
                .ForAttributeWithMetadataName<GuardedMethodResult>(
                    AttributeSource.GuardedAttributeMetadataName,
                    predicate: static (node, _) => node is MethodDeclarationSyntax or ConstructorDeclarationSyntax,
                    transform: static (ctx, ct) => ExtractModel(ctx, ct))
                .WithTrackingName("GuardedMethods")
                .Where(static r => r.Model != null || !r.Diagnostics.IsEmpty)
                .Collect();

            context.RegisterSourceOutput(guardedMethods.Combine(options), static (spc, input) =>
            {
                var emitter = new ThrowingGuardEmitter(input.Right.CoreMethodSuffix);

                foreach (var result in input.Left)
                {
                    foreach (var diagnostic in result.Diagnostics)
                    {
                        spc.ReportDiagnostic(diagnostic);
                    }
                }

                var models = input.Left.Where(static r => r.Model != null).Select(static r => r.Model!);
                foreach (var (hintName, model) in AssignHintNames(models))
                {
                    spc.AddSource(hintName, emitter.Emit(model));
                }
            });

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

        /// <summary>
        /// Pairs each model with a unique hint name. Models with equal hint names but different content
        /// get <c>_2</c>, <c>_3</c>, ... inserted before <c>.g.cs</c>; a model equal to one already named is dropped.
        /// </summary>
        /// <param name="models">The models in discovery order.</param>
        /// <returns>The hint name and model for each file to emit, in input order.</returns>
        internal static List<(string HintName, GuardedMethodModel Model)> AssignHintNames(IEnumerable<GuardedMethodModel> models)
        {
            const string extension = ".g.cs";
            var assigned = new Dictionary<string, GuardedMethodModel>(StringComparer.Ordinal);
            var result = new List<(string HintName, GuardedMethodModel Model)>();

            foreach (GuardedMethodModel model in models)
            {
                string baseName = HintNameFactory.Create(model);
                string stem = baseName.Substring(0, baseName.Length - extension.Length);
                string candidate = baseName;

                for (int suffix = 2; ; suffix++)
                {
                    if (!assigned.TryGetValue(candidate, out GuardedMethodModel? existing))
                    {
                        assigned.Add(candidate, model);
                        result.Add((candidate, model));
                        break;
                    }

                    // A repeat of an equal model is a duplicate declaration, which the compiler already reports (CS0111).
                    if (existing.Equals(model))
                    {
                        break;
                    }

                    candidate = stem + "_" + suffix.ToString(CultureInfo.InvariantCulture) + extension;
                }
            }

            return result;
        }

        private static GuardedMethodResult ExtractModel(
            GeneratorAttributeSyntaxContext ctx,
            CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
            GuardedMethodModel? model = GuardedMethodModelFactory.Create(ctx, ct, diagnostics.Add);

            return new GuardedMethodResult(model, diagnostics.ToImmutable());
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
                    Diagnostic.Create(info.Descriptor, info.Location, (object[])info.MessageArgs.ToArray()));
            }
        }

        /// <summary>
        /// Result of extracting a guarded method: an optional model plus the diagnostics to report.
        /// </summary>
        private readonly struct GuardedMethodResult
        {
            /// <summary>Initializes a new result.</summary>
            /// <param name="model">The extracted model, or null.</param>
            /// <param name="diagnostics">The diagnostics to report, possibly empty.</param>
            public GuardedMethodResult(GuardedMethodModel? model, ImmutableArray<Diagnostic> diagnostics)
            {
                Model = model;
                Diagnostics = diagnostics;
            }

            /// <summary>Gets the extracted model.</summary>
            public GuardedMethodModel? Model { get; }

            /// <summary>Gets the diagnostics to report.</summary>
            public ImmutableArray<Diagnostic> Diagnostics { get; }
        }
    }
}

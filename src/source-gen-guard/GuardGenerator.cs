using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
            context.RegisterPostInitializationOutput(static ctx =>
            {
                ctx.AddSource(AttributesHintName, AttributeSource.Text);
            });

            // --- Main pipeline: [Guarded] methods ---
            var guardedMethods = context.SyntaxProvider
                .ForAttributeWithMetadataName<GuardedMethodResult>(
                    AttributeSource.GuardedAttributeMetadataName,
                    predicate: static (node, _) => node is MethodDeclarationSyntax,
                    transform: static (ctx, ct) => ExtractModel(ctx, ct))
                .Where(static r => r.Model != null || r.Diagnostic != null)
                .Collect();

            context.RegisterSourceOutput(guardedMethods, static (spc, results) =>
            {
                var emitter = new ThrowingGuardEmitter();
                var hintNameCounts = new Dictionary<string, int>();

                foreach (var result in results)
                {
                    if (result.Diagnostic != null)
                    {
                        spc.ReportDiagnostic(
                            Diagnostic.Create(result.Diagnostic.Descriptor, result.Diagnostic.Location,
                                (object[])result.Diagnostic.MessageArgs));
                        continue;
                    }

                    if (result.Model != null)
                    {
                        string source = emitter.Emit(result.Model);
                        string baseHintName = HintNameFactory.Create(result.Model);

                        if (!hintNameCounts.TryGetValue(baseHintName, out int count))
                            count = 0;

                        string hintName = count == 0
                            ? baseHintName
                            : HintNameFactory.Create(result.Model, count);

                        hintNameCounts[baseHintName] = count + 1;
                        spc.AddSource(hintName, source);
                    }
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

        private static GuardedMethodResult ExtractModel(
            GeneratorAttributeSyntaxContext ctx,
            CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            if (!(ctx.TargetSymbol is IMethodSymbol method))
                return default;

            // SGG0001: must be partial
            if (!(ctx.TargetNode is MethodDeclarationSyntax methodSyntax) ||
                !methodSyntax.Modifiers.Any(SyntaxKind.PartialKeyword))
            {
                return new GuardedMethodResult(null, new DiagnosticInfo(
                    GuardDiagnostics.MethodMustBePartial,
                    ctx.TargetNode.GetLocation(),
                    method.Name));
            }

            string ns = method.ContainingType.ContainingNamespace != null &&
                         !method.ContainingType.ContainingNamespace.IsGlobalNamespace
                ? method.ContainingType.ContainingNamespace.ToDisplayString()
                : "";

            string typeName = BuildContainingTypeName(method.ContainingType);

            var rules = new List<GuardRule>();
            var parameterNames = new List<string>();

            foreach (var param in method.Parameters)
            {
                ct.ThrowIfCancellationRequested();
                parameterNames.Add(param.Name);

                foreach (var attr in param.GetAttributes())
                {
                    if (attr.AttributeClass is null) continue;
                    string attrName = attr.AttributeClass.ToDisplayString();

                    GuardKind? kind = null;
                    var args = new List<string>();

                    if (attrName == AttributeSource.NotNullAttributeMetadataName)
                    {
                        kind = GuardKind.NotNull;
                    }
                    else if (attrName == AttributeSource.NotEmptyAttributeMetadataName)
                    {
                        kind = GuardKind.NotEmpty;
                    }
                    else if (attrName == AttributeSource.PositiveAttributeMetadataName)
                    {
                        kind = GuardKind.Positive;
                    }
                    else if (attrName == AttributeSource.RangeAttributeMetadataName)
                    {
                        kind = GuardKind.Range;
                        foreach (var ctorArg in attr.ConstructorArguments)
                        {
                            args.Add(ctorArg.Value?.ToString() ?? "0");
                        }
                    }

                    if (kind.HasValue)
                    {
                        string paramType = param.Type.ToDisplayString(
                            SymbolDisplayFormat.FullyQualifiedFormat);
                        rules.Add(new GuardRule(param.Name, paramType, kind.Value, args));
                    }
                }
            }

            // Build the method signature text
            string returnType = method.ReturnsVoid ? "void" : method.ReturnType.ToDisplayString(
                SymbolDisplayFormat.MinimallyQualifiedFormat);

            string signature = BuildSignature(methodSyntax, method, returnType);

            var model = new GuardedMethodModel(
                ns,
                typeName,
                method.Name,
                signature,
                parameterNames,
                rules);

            return new GuardedMethodResult(model, null);
        }

        /// <summary>
        /// Builds the containing type chain from outermost to innermost, joined by <c>+</c>
        /// (e.g. <c>Outer&lt;T&gt;+Inner</c>), with each segment carrying its type parameters.
        /// </summary>
        private static string BuildContainingTypeName(INamedTypeSymbol containingType)
        {
            var segments = new List<string>();
            for (INamedTypeSymbol? current = containingType; current != null; current = current.ContainingType)
            {
                string segment = current.Name;
                if (current.TypeParameters.Length > 0)
                {
                    var parameters = new List<string>();
                    foreach (var typeParameter in current.TypeParameters)
                    {
                        parameters.Add(typeParameter.Name);
                    }

                    segment += "<" + string.Join(", ", parameters) + ">";
                }

                segments.Insert(0, segment);
            }

            return string.Join("+", segments);
        }

        private static string BuildSignature(MethodDeclarationSyntax syntax, IMethodSymbol method, string returnType)
        {
            var sb = new System.Text.StringBuilder();

            foreach (var mod in syntax.Modifiers)
            {
                // Skip attributes-related tokens; keep access, partial, async, etc.
                sb.Append(mod.Text).Append(' ');
            }

            sb.Append(returnType).Append(' ');
            sb.Append(method.Name).Append('(');

            for (int i = 0; i < method.Parameters.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                var p = method.Parameters[i];
                sb.Append(p.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
                sb.Append(' ');
                sb.Append(p.Name);
            }

            sb.Append(')');
            return sb.ToString();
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

        /// <summary>
        /// Result of extracting a guarded method: either a model or a diagnostic.
        /// </summary>
        private readonly struct GuardedMethodResult
        {
            /// <summary>Initializes a new result.</summary>
            /// <param name="model">The extracted model, or null.</param>
            /// <param name="diagnostic">The diagnostic to report, or null.</param>
            public GuardedMethodResult(GuardedMethodModel? model, DiagnosticInfo? diagnostic)
            {
                Model = model;
                Diagnostic = diagnostic;
            }

            /// <summary>Gets the extracted model.</summary>
            public GuardedMethodModel? Model { get; }

            /// <summary>Gets the diagnostic.</summary>
            public DiagnosticInfo? Diagnostic { get; }
        }
    }
}

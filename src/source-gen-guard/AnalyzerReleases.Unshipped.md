; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
SGG0001 | SourceGenGuard | Error | Guarded method must be partial
SGG0002 | SourceGenGuard | Error | Guard attribute incompatible with parameter type
SGG0003 | SourceGenGuard | Warning | Guard attribute has no effect
SGG0004 | SourceGenGuard | Error | Guarded constructor must have a block body
SGG0005 | SourceGenGuard | Error | Range bound is not a number
SGG0006 | SourceGenGuard | Error | Range bound cannot be represented by parameter type
SGG0007 | SourceGenGuard | Warning | Range min is greater than max
SGG0009 | SourceGenGuard | Error | ValidateArguments already declared with the same parameter types
SGG0010 | SourceGenGuard | Warning | Guards run after the chained constructor

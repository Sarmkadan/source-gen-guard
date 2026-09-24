# source-gen-guard

[![CI](https://github.com/Sarmkadan/source-gen-guard/actions/workflows/ci.yml/badge.svg)](https://github.com/Sarmkadan/source-gen-guard/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/SourceGenGuard.svg)](https://www.nuget.org/packages/SourceGenGuard)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)

Roslyn source generator that auto-generates argument validation from attributes - zero reflection, zero runtime cost.

Annotate parameters, declare the method `partial`, and the generator writes the `if/throw` guards for you at compile time. No runtime library, no reflection, nothing to ship except the code you would have written by hand.

## Features

- `[NotNull]`, `[NotEmpty]`, `[Range(min, max)]`, `[Positive]` parameter guards
- Emits plain `ArgumentNullException` / `ArgumentOutOfRangeException` / `ArgumentException` - fully debuggable, steppable code
- Incremental generator (`IIncrementalGenerator`) - fast in IDE, cacheable models
- Compile-time diagnostics (`SGG0001`..) for misuse: non-partial methods, incompatible parameter types
- Targets `netstandard2.0`; works with any consuming TFM
- Development dependency: nothing is added to your published output

## Quick start

```csharp
using SourceGenGuard;

public partial class OrderService
{
    [Guarded]
    public partial void PlaceOrder([NotNull] Customer customer, [NotEmpty] string sku, [Positive] int quantity);

    private void PlaceOrderCore(Customer customer, string sku, int quantity)
    {
        // business logic - arguments are already validated
    }
}
```

Generated (simplified):

```csharp
public partial void PlaceOrder(Customer customer, string sku, int quantity)
{
    if (customer is null) throw new ArgumentNullException(nameof(customer));
    if (string.IsNullOrEmpty(sku)) throw new ArgumentException("Value cannot be null or empty.", nameof(sku));
    if (quantity <= 0) throw new ArgumentOutOfRangeException(nameof(quantity), quantity, "Value must be positive.");
    PlaceOrderCore(customer, sku, quantity);
}
```

## Installation

```sh
dotnet add package SourceGenGuard
```

Or in the `.csproj`:

```xml
<PackageReference Include="SourceGenGuard" Version="0.1.0" PrivateAssets="all" />
```

## API overview

| Attribute | Target | Generated check |
|---|---|---|
| `[Guarded]` | method / ctor | Marks a partial method for generation |
| `[NotNull]` | reference-type parameter | `ArgumentNullException` when null |
| `[NotEmpty]` | `string` parameter | `ArgumentException` when null/empty (`AllowWhitespace` opt-in) |
| `[Range(min, max)]` | numeric parameter | `ArgumentOutOfRangeException` outside inclusive bounds |
| `[Positive]` | numeric parameter | `ArgumentOutOfRangeException` when `<= 0` |

Diagnostics:

| Id | Severity | Meaning |
|---|---|---|
| `SGG0001` | Error | `[Guarded]` method is not `partial` |
| `SGG0002` | Error | Guard attribute applied to an incompatible parameter type |
| `SGG0003` | Warning | Guard attribute on a method without `[Guarded]` |

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE) - Copyright 2026 Vladyslav Zaiets

# Contributing

1. Open an issue first for anything beyond a small fix - describe the attribute/diagnostic you want and the generated code you expect.
2. Fork, branch from `main` (`feat/...`, `fix/...`).
3. `dotnet build && dotnet test` must pass with zero warnings (warnings are errors).
4. Every new guard kind needs: attribute, model mapping, emitter case, diagnostic for incompatible types, and a generator test using `CSharpGeneratorDriver`.
5. Public API gets XML docs. Diagnostic ids are append-only.
6. Use conventional commit messages (`feat:`, `fix:`, `test:`, `docs:`, `chore:`).
7. Open a PR against `main`; CI must be green.

To run only the incremental-pipeline tests (`GuardGeneratorIncrementalTests`, which check that cached step outputs are reused):

```sh
dotnet test --filter FullyQualifiedName~GuardGeneratorIncrementalTests
```

If one of them fails after a change, a model type probably gained a symbol reference or lost its value equality. Check `GuardedMethodModel`, `GuardRule` and `GuardGeneratorOptions`.

By contributing you agree your changes are licensed under the MIT license.

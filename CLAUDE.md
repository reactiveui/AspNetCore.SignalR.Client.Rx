# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build & Test Commands

This project uses **Microsoft Testing Platform (MTP)** with the **TUnit** testing framework. Test commands differ significantly from traditional VSTest.

See: https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-test?tabs=dotnet-test-with-mtp

### Solution Format

This repository uses the **SLNX** (solution) format.

**File Location:** `src/ReactiveUI.AspNetCore.SignalR.Client.Rx.slnx`

### Build Commands

**Working Directory:** All build commands must be run from the `./src` folder.

```powershell
# Restore and build the solution
cd src
dotnet build ReactiveUI.AspNetCore.SignalR.Client.Rx.slnx -c Release

# Clean the solution
dotnet clean ReactiveUI.AspNetCore.SignalR.Client.Rx.slnx
```

### Test Commands (Microsoft Testing Platform)

**CRITICAL:** This repository uses MTP configured in `global.json`. MTP syntax requires `--project` or `--solution` flags. Run tests from `./src` without `--no-build`.

```powershell
# All tests
dotnet test --solution ReactiveUI.AspNetCore.SignalR.Client.Rx.slnx -c Release

# One test project
dotnet test --project tests/ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests

# One test (TUnit flags go after --)
dotnet test --project tests/ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests -- --treenode-filter "/*/*/*/MyTestMethod"

# One test class
dotnet test --project tests/ReactiveUI.AspNetCore.SignalR.Client.Rx.Tests -- --treenode-filter "/*/*/MyClassName/*"

# Coverage (Cobertura)
dotnet test --solution ReactiveUI.AspNetCore.SignalR.Client.Rx.slnx --coverage --coverage-output-format cobertura
```

The `--treenode-filter` pattern is `/{AssemblyName}/{Namespace}/{ClassName}/{TestMethodName}`. Use single asterisks to match a segment; `/**` is not supported.

See https://tunit.dev/docs/reference/command-line-flags for the TUnit flags.

### Key Configuration Files

- `src/global.json` - Selects `Microsoft.Testing.Platform` as the test runner
- `src/testconfig.json` - Test execution (`"parallel": false`) and code coverage (Cobertura, which modules to include)
- `src/Directory.Build.props` - Common build properties, target frameworks, analyzers, versioning and packing
- `src/Directory.Packages.props` - Central package management, with separate .NET 10 and .NET 11 package bands
- `.editorconfig` - C# code style and analyzer severities

## Architecture Overview

The library adds observable APIs to `Microsoft.AspNetCore.SignalR.Client`. It ships as two packages built from one set of sources:

- `src/ReactiveUI.AspNetCore.SignalR.Client.Rx` is the lean package built on `ReactiveUI.Primitives`. It holds the sources.
- `src/ReactiveUI.AspNetCore.SignalR.Client.Rx.Reactive` compiles the same sources with `REACTIVE_SHIM` against `ReactiveUI.Primitives.Reactive` (System.Reactive types).

**Core types:**
- `HubBuilder.cs` - Creates a hub connection with a disposable scope for its subscriptions
- `HubConnectionMixins.cs` - Start, stop, invoke, send, stream and connection state observables
- `OnMixins.cs` - Hub method subscriptions with up to eight arguments
- `HubMethod.cs` - A named hub method with a result type

### Folder layout

- `src/<Project>` - Shipped libraries, each with its own `PublicAPI/<tfm>/PublicAPI.txt` baselines
- `src/tests/<Project>.Tests` - TUnit test projects. The `.Reactive.Tests` project compiles the lean tests against the Reactive package
- `src/examples/<Name>` - Runnable examples. They are minimal API apps and are Native AOT compatible

### Target Frameworks

- Libraries target `net47;net471;net472;net48;net481;net10.0;net11.0` (`$(LibraryTargetFrameworks)`)
- Tests and examples target `net10.0;net11.0` (`$(NetTargetFrameworks)`); the WPF example targets the matching `-windows` frameworks
- The .NET Framework targets build on any OS through the reference assemblies package

### AOT

All code targeting net10.0 and later must be AOT and trim compatible. The examples publish with Native AOT: they use `WebApplication.CreateSlimBuilder`, a source-generated `JsonSerializerContext` and the `Microsoft.AspNetCore.SignalR.Hub.IsCustomAwaitableSupported=false` feature switch.

## Code Style & Quality Requirements

- The repository `.editorconfig` and the StyleSharp, PerformanceSharp and SecuritySharp analyzers run on every build with warnings as errors.
- **Never weaken the `.editorconfig`.** Do not add `NoWarn`, `#pragma`, `[SuppressMessage]`, `GlobalSuppressions` or severity overrides, and do not add another `.editorconfig`. Fix every diagnostic in the code.
- All public APIs need XML documentation comments.
- Public API changes must be additive and recorded in the `PublicAPI/<tfm>/PublicAPI.txt` baselines. Regenerate them with actions-common's `publicapi-regenerate.cs`.
- Use file-scoped namespaces, nullable reference types, explicit `CancellationToken` parameters and no blocking calls.

## Testing Guidelines

- Unit tests use **TUnit** on **Microsoft Testing Platform**; test projects are found by the `.Tests` suffix.
- Production code must keep **100% line and branch coverage**.
- Always add tests for new features and bug fixes.
- Do not sleep in tests; wait on the observable or task that signals the condition.

## Important Notes

- **Source Location:** `src/` holds the solution and every project
- **Required .NET SDKs:** .NET 10.0 and 11.0
- **Version Management:** MinVer, using `v`-prefixed git tags
- **Releases:** run the `Release` workflow. It builds, signs and publishes both packages, then creates the GitHub release
- **Package Management:** Central Package Management via `src/Directory.Packages.props`

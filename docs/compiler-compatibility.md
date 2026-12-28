# Compiler package compatibility

The core and runtime libraries target `net8.0`, `net9.0`, `net10.0` and `net11.0`.
These runtime targets describe what the application runs on, not what compiler can load an analyzer.

All six build-time packages are built for `netstandard2.0` against the centrally pinned
`Microsoft.CodeAnalysis.CSharp` 5.12.0. Their assemblies are packaged as versioned C# analyzer
assets, not application references:

| Package | Asset relative to the NuGet package | Representative consumer check |
| --- | --- | --- |
| `ResulTus.Analyzers` | `analyzers/dotnet/roslyn5.12/cs/ResulTus.Analyzers.dll` and `analyzers/dotnet/roslyn5.12/cs/ResulTus.Analyzers.CodeFixes.dll` | `RESULT001` and `RESULT010` are reported; compiler and IDE assets remain isolated. |
| `ResulTus.SourceGenerators` | `analyzers/dotnet/roslyn5.12/cs/ResulTus.SourceGenerators.dll` | Generated error factory and error code. |
| `ResulTus.Mediator.SourceGenerators` | `analyzers/dotnet/roslyn5.12/cs/ResulTus.Mediator.SourceGenerators.dll` | Generated mediator registration and request dispatch. |
| `ResulTus.Mapper.SourceGenerators` | `analyzers/dotnet/roslyn5.12/cs/ResulTus.Mapper.SourceGenerators.dll` | Generated object mapping. |
| `ResulTus.Union.SourceGenerators` | `analyzers/dotnet/roslyn5.12/cs/ResulTus.Union.SourceGenerators.dll` | Generated union factory and exhaustive match. |
| `ResulTus.Contracts.SourceGenerators` | `analyzers/dotnet/roslyn5.12/cs/ResulTus.Contracts.SourceGenerators.dll` | Generated validator, valid and invalid inputs. |

## Supported compiler SDK

Use the stock .NET 11 SDK (`11.0.x`) with Roslyn 5.12 or later to build applications that
consume these packages. The application's target framework does not need to be .NET 11.

| Stock SDK used to compile | Target framework tested | Compiler packages |
| --- | --- | --- |
| 11.0.x | net8.0, net9.0, net10.0, net11.0 | Supported |
| 8.0.x, 9.0.x, 10.0.x | net8.0 | Intentionally unsupported; CI checks absence of the versioned analyzer assets and missing generated source. |

The SDK matrix installs stock SDKs and explicitly selects each one with an isolated `global.json`.
It records both `dotnet --version` and the selected SDK's C# compiler version. An IDE, a custom
compiler toolset, or another SDK/compiler line is outside the verified matrix; do not infer support
from the assembly's netstandard target or from the runtime TFM.

## Diagnosing missing generated source or diagnostics

An older compiler can silently skip the versioned analyzer assets. A successful build without
expected analyzer diagnostics is not evidence that the analyzer loaded. A source generator may
instead leave a missing partial method implementation or generated type at compile time. No
new MSBuild error or warning is injected into an existing consumer's project.

Check the selected SDK from the application's working directory with `dotnet --version`,
and check that its Roslyn compiler satisfies the minimum. Install and select SDK 11 (for example
by pinning an installed 11.0.x version in the application's `global.json`), then restore and
rebuild with the correct compiler package explicitly referenced. Keep the project's runtime TFM
if it is within the supported runtime range.

## How CI proves the package contract

The reusable compiler-package consumer workflow downloads the exact local NuGet feed and
prebuilt C# consumer tool (`scripts/PackedConsumers`) built by the packed-consumer CI gate.
The net8.0 orchestration executable is independent of the selected stock SDK: each fixture
pins its own compiler in its isolated working directory. The fixture lives outside the repository build hierarchy and
references the packages only by their identities and exact candidate versions. Restore verifies
the isolated package graph; the build captures the actual `@(Analyzer)` items passed toward the
compiler and requires the seven versioned assemblies from six packages from that isolated package cache. A successful
supported build additionally reports `RESULT001`, compiles the five generated APIs and executes
assertions over the resulting program.

The negative SDK checks use the same source fixture, require all seven assets to be absent,
and expect the specifically missing error-factory partial implementation. They report the
unsupported compiler explicitly, rather than treating an arbitrary failing build as success.
The tests do not publish packages or rely on already published ResulTus binaries.

The optional RESULT004 code fix lives in a separate non-packable IDE assembly in the
analyzer package. Its private C# Workspaces 5.12.0 dependency and MEF components are
host services, not application or compiler dependencies. The package gate checks the
exact two analyzer-package DLLs, empty dependency graph and absence of runtime assets.
The compiler fixture verifies no Workspace/MEF packages in the restored application
graph and no analyzer load warnings. Real Roslyn AdhocWorkspace and MEF tests exercise
the provider and Fix All; individual IDE installations remain outside the verified matrix.

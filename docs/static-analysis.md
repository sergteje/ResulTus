# Static analysis: progressive Meziantou pilot

Q01 (#326) adds [Meziantou.Analyzer 3.0.366](https://www.nuget.org/packages/Meziantou.Analyzer/3.0.366)
for **ResulTus.Mapper only**. This is a build-time quality change, not a new
public API, library dependency or package release. Existing compiler, .NET SDK,
ResulTus analyzer and warnings-as-errors settings remain enabled.

## Scope and compatibility

- `Directory.Packages.props` pins the exact version using central package management.
- `src/ResulTus.Mapper/ResulTus.Mapper.csproj` opts in with
  `IncludeAssets="analyzers"` and `PrivateAssets="all"`; no other project opts in.
- The versioned NuGet archive is MIT-licensed, marks itself as a development
  dependency, has no dependency groups with dependencies, and ships analyzer
  assemblies for Roslyn 5.0, 5.6 and 5.9. The source solution compiles with
  .NET SDK 11 (tested with 11.0.101); all four Mapper targets build without
  warnings. This analyzer does not run in older SDK consumer projects because
  the published Mapper package does not carry it.
- Upstream default rule severities are retained. The following three rule
  severities are explicitly set to errors in the Mapper source path only:

| Diagnostic | Intent |
| --- | --- |
| [MA0001](https://github.com/meziantou/Meziantou.Analyzer/blob/main/docs/Rules/MA0001.md) | Require explicit string comparison semantics. |
| [MA0040](https://github.com/meziantou/Meziantou.Analyzer/blob/main/docs/Rules/MA0040.md) | Forward an available cancellation token. |
| [MA0042](https://github.com/meziantou/Meziantou.Analyzer/blob/main/docs/Rules/MA0042.md) | Avoid synchronous blocking calls in asynchronous methods. |

There are no new suppressions, changes to generated-code settings or global
Meziantou references. A clean pilot compile is not proof that every configured
rule occurs in this project's sources.

## Reproducible verification

Run the following from the repository root with its configured SDK:

```bash
dotnet build src/ResulTus.Mapper/ResulTus.Mapper.csproj -c Release
dotnet pack src/ResulTus.Mapper/ResulTus.Mapper.csproj -c Release --no-build -o /tmp/resultus-pilot-feed
bash scripts/validate-meziantou-pilot.sh /tmp/resultus-pilot-feed
```

The validation script copies the actual project and its repository configuration
into a temporary directory, adds a deliberate implicit string comparison, and
requires `error MA0001` at that source file (a generic failed build is not enough).
It then corrects the comparison to use `StringComparison.Ordinal` and demands a
successful Release compilation. It checks the candidate `.nupkg` manifest and
file list, restores the exact Mapper version from that feed alone in a fresh
consumer and isolated package directory, inspects the resolved dependency graph,
and builds and executes the consumer. It cleans up the temporary files. The
existing packed-consumers CI job runs this check on its exact release candidate
feed, leaving the full package, API compatibility and AOT gates intact.

Local validation of the pilot using version 3.0.366: all four Mapper Release
TFMs built with zero warnings/errors; the negative fixture reported MA0001;
the corrected fixture compiled; the Mapper 1.4.0 package and the consumer graph
contained no Meziantou files/dependencies; the isolated consumer built and ran.

## Build overhead observation

Before and after the analyzer reference and the path-specific severity changes,
three warm Release rebuilds of the same Mapper `net11.0` target were timed with
Bash wall clock timing. Both sets used the same command, with the corresponding
restores completed beforehand:

```bash
dotnet build src/ResulTus.Mapper/ResulTus.Mapper.csproj -c Release -f net11.0 --no-restore --disable-build-servers -m:1 -t:Rebuild -p:UseSharedCompilation=false -v:minimal
```

Environment: .NET SDK 11.0.101, Linux x64 (Debian 13), shared AMD EPYC 7763 host
with 9 visible CPUs and concurrent repository work. No consumer build, restore,
full solution build or BenchmarkDotNet execution is included in this sample.

| Build | Run 1 (s) | Run 2 (s) | Run 3 (s) | Median (s) |
| --- | ---: | ---: | ---: | ---: |
| Before | 5.600 | 6.744 | 6.892 | 6.744 |
| After | 6.805 | 6.789 | 6.453 | 6.789 |

The observed median difference is 0.045 seconds (about 0.7%). With this small,
shared-host sample, the difference is within run-to-run variation: it is not a
performance guarantee or a bound on solution-wide cost. Repeat paired,
interleaved measurements on a dedicated runner when evaluating broader adoption.

## Expansion policy

Opt more projects in only after reviewing their diagnostics, fixing actual
violations, checking package and compiler compatibility, and collecting new
build-cost evidence. Keep version pinning, private assets and existing gates.
Treat an individual rule exception as a documented, narrowly scoped decision;
never disable the analyzer or its rule family globally to make builds pass.
Compiler projects and generators require separate compatibility and generated
code review before joining the pilot.

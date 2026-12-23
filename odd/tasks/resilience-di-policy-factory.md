# ResulTus.Resilience.DependencyInjection policy factory registration

**Objective.** Let a composition root register a resilience policy from its own factory or
options binding without adding `IConfiguration`, `IOptions` or any application type to
`ResulTus.Resilience.DependencyInjection`. The factory overloads build the policy lazily from the
resolved `IServiceProvider`, so an application can read its own settings and still keep the
package dependency-limited to the DI abstractions.
**Branch.** `feat/resilience-di-policy-factory`
**Delivery.** Additive API on the existing `ResulTus.Resilience.DependencyInjection` package
(independent SemVer; release preparation keeps `<Version>`/baseline handling for the owner). No new
dependency or package; push/PR/merge/release stay with the owner.
**Test runner.** `dotnet test ResulTus.slnx -c Release` (focused:
`dotnet test tests/ResulTus.Resilience.DependencyInjection.Tests/ResulTus.Resilience.DependencyInjection.Tests.csproj -c Release`).

## Specs

**S1 - Compatibility and package.** `ResulTus.Resilience.DependencyInjection` keeps targeting
`net8.0;net9.0;net10.0;net11.0` and referencing only `ResulTus.Resilience` and
`Microsoft.Extensions.DependencyInjection.Abstractions`. The existing `AddResiliencePolicy`
overloads (default configure, named configure, named instance) keep their signatures, eager
behavior and first-registration-wins semantics. The new surface is additive and XML-documented.

**S2 - Default policy factory.** `ResilienceServiceCollectionExtensions` exposes
`AddResiliencePolicy(this IServiceCollection services, Func<IServiceProvider, ResiliencePolicy>
factory)`. It registers a default `ResiliencePolicy` singleton backed by `factory` without invoking
the factory during registration; the factory runs once when the policy is first resolved and
receives the resolving `IServiceProvider`. The registration uses `TryAdd` semantics: an existing
`ResiliencePolicy` registration wins and the factory is never invoked. `null` `services` or
`factory` throws `ArgumentNullException` naming the argument. The method returns the same
`IServiceCollection` for chaining.

**S3 - Named policy factory.** `ResilienceServiceCollectionExtensions` exposes
`AddResiliencePolicy(this IServiceCollection services, string name,
Func<IServiceProvider, ResiliencePolicy> factory)`. It registers a keyed `ResiliencePolicy`
singleton for `name` with the same lazy, once-per-resolution, provider-passing and first-wins
behavior as S2. A blank or `null` `name` throws `ArgumentException` naming `name`; `null`
`services` or `factory` throws `ArgumentNullException` naming the argument. The method returns the
same `IServiceCollection` for chaining.

**S4 - Verification.** Tests cover both factory overloads through public behavior: the factory is
not invoked at registration, runs exactly once when resolved, receives the service provider and can
resolve a consumer-owned settings service, the resolved policy is a singleton and applies its
configured retry policy, named policies resolve independently by key, existing default/keyed
registrations win and suppress the factory, earlier factory registrations win over later ones,
invalid arguments throw with the documented exceptions and parameter names, and registration
returns the same service collection. The `ResulTus.Resilience.DependencyInjection` module stays at
or above the 90% coverage gate; Release build, full solution tests, ApiCompat snapshot, SnippetGate
and DocFX stay green.

**S5 - Documentation.** `src/ResulTus.Resilience.DependencyInjection/README.md` and
`docs/resilience.md` document the factory overloads with a compiled snippet using a consumer-owned
settings type; `src/ResulTus.Resilience.DependencyInjection/CHANGELOG.md` and the root
`CHANGELOG.md` record the additive change under `[Unreleased]`.

## Tasks

| ID | Spec | Route | Status | Commit |
| -- | ---- | ----- | ------ | ------ |
| T1 | S1, S2, S3 | inline | done | aa7b0ef |
| T2 | S4 | inline | done | aa7b0ef |
| T3 | S4, S5 | inline | done | this commit |

## Log

**L1 - Owner request (2026-12-23).** "El helper y después el mapper" — add the optional DI helper
from the proposal (register a policy from a factory/own options without putting `IConfiguration`
in the package) before the `ResulTus.Mapper` improvements.

**L2 - RED/GREEN and verification evidence (2026-12-23).** Test-first: the factory registration
tests were written first and failed RED as missing-overload/parameter-fitting compile errors
(CS1929/CS8030); the implementation made the focused suite GREEN 11/11 on net8/9/10/11. Release
build 0 warnings/0 errors; full solution tests green (exit 0); ApiCompat snapshot regenerated with
the 2 new `ResulTus.Resilience.DependencyInjection` surface lines;
`ResulTus.Resilience.DependencyInjection` module coverage 100% lines (60/60, gate >=90%);
SnippetGate 42 documents/239 blocks; DocFX 0 warnings/0 errors. Registration uses
`TryAddSingleton`/`TryAddKeyedSingleton` factory overloads so the policy is built lazily on first
resolution with the resolving provider, existing registrations win and a suppressed factory never
runs; the package still references only the DI abstractions.

**L3 - Release preparation (2026-12-23).** Owner requested uploading and preparing the release.
`ResulTus.Resilience.DependencyInjection` moves to `<Version>0.2.0</Version>` with the package
changelog section `[0.2.0] - 2026-12-23`; local `dotnet pack` produced the `0.2.0` nupkg/snupkg;
release tag `ResulTus.Resilience.DependencyInjection-v0.2.0`.

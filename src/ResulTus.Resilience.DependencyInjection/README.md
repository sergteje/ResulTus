# ResulTus.Resilience.DependencyInjection — register Resilience policies in DI

[![NuGet](https://img.shields.io/nuget/v/ResulTus.Resilience.DependencyInjection?label=nuget)](https://www.nuget.org/packages/ResulTus.Resilience.DependencyInjection)
[![Downloads](https://img.shields.io/nuget/dt/ResulTus.Resilience.DependencyInjection?label=downloads)](https://www.nuget.org/packages/ResulTus.Resilience.DependencyInjection)

Registers [`ResulTus.Resilience`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Resilience/README.md)
policies in `Microsoft.Extensions.DependencyInjection` so application services receive them from DI
instead of rebuilding them. It references the dependency-injection abstractions plus the
configuration/options abstractions used by its binding overloads; no Polly or
`Microsoft.Extensions.Resilience` dependency is added.

## Install

```bash
dotnet add package ResulTus.Resilience
dotnet add package ResulTus.Resilience.DependencyInjection
```

## Usage

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus.Resilience;
using ResulTus.Resilience.DependencyInjection;

var services = new ServiceCollection();
services.AddResiliencePolicy(builder => builder
    .Retry(maxAttempts: 3, baseDelay: TimeSpan.FromMilliseconds(50))
    .Timeout(TimeSpan.FromSeconds(2)));

services.AddResiliencePolicy("http", builder => builder
    .Retry(maxAttempts: 2, baseDelay: TimeSpan.FromMilliseconds(100))
    .CircuitBreaker(failureThreshold: 5, openDuration: TimeSpan.FromSeconds(30)));

using var provider = services.BuildServiceProvider();

ResiliencePolicy defaultPolicy = provider.GetRequiredService<ResiliencePolicy>();
ResiliencePolicy httpPolicy = provider.GetRequiredKeyedService<ResiliencePolicy>("http");
```

## Registration helpers

| Helper | Registers |
| --- | --- |
| `AddResiliencePolicy(configure)` | The default `ResiliencePolicy` singleton (`TryAddSingleton`), built eagerly. |
| `AddResiliencePolicy(name, configure)` | A keyed `ResiliencePolicy` singleton for `name` (`TryAddKeyedSingleton`), built eagerly. |
| `AddResiliencePolicy(name, policy)` | An existing policy instance as the keyed singleton for `name`. |
| `AddResiliencePolicy(factory)` | The default `ResiliencePolicy` singleton built lazily by `Func<IServiceProvider, ResiliencePolicy>` on first resolution. |
| `AddResiliencePolicy(name, factory)` | A keyed `ResiliencePolicy` singleton for `name` built lazily by the factory on first resolution. |
| `AddResiliencePolicy(options)` / `(name, options)` | Builds the policy from `ResilienceOptions` through `ResiliencePolicyBuilder.Configure`. |
| `AddResiliencePolicy(IOptions<ResilienceOptions>)` / `(name, IOptions<ResilienceOptions>)` | Same, reading `options.Value`. |
| `AddResiliencePolicy(IConfigurationSection)` / `(name, IConfigurationSection)` | Binds the section to `ResilienceOptions` and builds the policy; annotated for trimming/Native AOT because configuration binding uses reflection and dynamic code. |
| `TryAddNamedResiliencePolicies(policies)` | Validates a batch of typed named options, returning typed configuration issues without adding any descriptors if a policy is invalid. |
| `AddResiliencePolicy<TRequest>(configure)` / `(factory)` / `(options)` / `(IOptions<ResilienceOptions>)` / `(IConfigurationSection)` | Registers a policy keyed by `typeof(TRequest)` so each request type owns its circuit breaker and rate limiter; resolve it with `GetRequiredKeyedService<ResiliencePolicy>(typeof(TRequest))`. |

Registration uses `TryAdd` semantics: an earlier registration for the same service or key wins, so
application defaults are never silently overridden and a suppressed factory never runs. Names must
not be blank and arguments are validated eagerly. Each helper returns the same `IServiceCollection`
for chaining.

Typed options and bound configuration sections build their policy during registration. An
incomplete option group is therefore rejected before that registration adds a service descriptor;
for example, setting a circuit-breaker threshold without an open duration throws the existing
builder's `ArgumentOutOfRangeException` with the parameter name `openDuration`. Previously
registered valid services remain unchanged. This is eager, first-error builder validation, not an
aggregate diagnostic report for all named policies, and it does not reload registered singleton
policies. Factory overloads remain lazy until their first resolution.

Resolve the default policy with `GetRequiredService<ResiliencePolicy>()` and named policies with
`GetRequiredKeyedService<ResiliencePolicy>(name)`.

## Validate a named batch at startup

Use `TryAddNamedResiliencePolicies` when you want to collect configuration issues before adding
any named policies instead of throwing at the first invalid registration:

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus.Resilience;
using ResulTus.Resilience.DependencyInjection;

var namedServices = new ServiceCollection();
var namedOptions = new Dictionary<string, ResilienceOptions>
{
    ["http"] = new() { RetryMaxAttempts = 2 },
    ["jobs"] = new() { CircuitBreakerFailureThreshold = 5, CircuitBreakerOpenDuration = TimeSpan.FromSeconds(30) },
};
var registration = namedServices.TryAddNamedResiliencePolicies(namedOptions);
if (registration.TryGetError(out var issues) && issues is not null)
{
    foreach (var issue in issues)
        Console.WriteLine($"{issue.PolicyName}: {issue.Field}");
}
```

The method returns the same service collection on success. On validation failure, no descriptors
are added and existing registrations stay unchanged. It uses the same builder as individual
typed registrations; each invalid policy contributes its first invalid field, in input
enumeration order, not every independently invalid field in that policy. Policy keys must be
non-secret identifiers suitable for diagnostics. Issues contain only the supplied policy key
(or an empty string for a blank key) and a fixed options property name or `Name`/`Options`;
no values or exception text. The batch validates even previously registered keys, but a successful
batch still preserves first-registration-wins semantics. Unexpected exceptions propagate.
Call at startup with typed options that are not being changed concurrently. No reflection-based
binding or reload occurs.

The typed result is part of the DI package's public API. The package now explicitly declares its
existing Core runtime dependency with a minimum version of `ResulTus` 1.9.0, rather than relying on
a potentially older transitive version through `ResulTus.Resilience`.

## Registering from your own factory or options

The factory overloads receive the resolving `IServiceProvider`, so the composition root can read
its own settings while the built-in `ResilienceOptions`/`IOptions<ResilienceOptions>`/
`IConfigurationSection` overloads cover the common binding cases. A factory runs once, when the
singleton is first resolved:

```csharp
public sealed record MediatorResilienceSettings(int MaxAttempts, TimeSpan BaseDelay);
```

```csharp
using Microsoft.Extensions.DependencyInjection;
using ResulTus.Resilience;
using ResulTus.Resilience.DependencyInjection;

var settingsServices = new ServiceCollection();
settingsServices.AddSingleton(new MediatorResilienceSettings(3, TimeSpan.FromMilliseconds(50)));
settingsServices.AddResiliencePolicy("mediator", provider =>
{
    var settings = provider.GetRequiredService<MediatorResilienceSettings>();
    return new ResiliencePolicyBuilder()
        .Retry(settings.MaxAttempts, settings.BaseDelay)
        .Build();
});

using var settingsProvider = settingsServices.BuildServiceProvider();
ResiliencePolicy mediatorPolicy = settingsProvider.GetRequiredKeyedService<ResiliencePolicy>("mediator");
```

## Limitations

- Policies are singletons; circuit breaker and rate limiter state is shared through the policy
  instance as intended. Use `AddResiliencePolicy<TRequest>` when unrelated request types must not
  share that state.
- Named and per-request policies use keyed DI services from .NET 8+, so the consumer must target
  .NET 8 or later.

## Related packages

- [`ResulTus.Resilience`](https://github.com/sergteje/ResulTus/blob/main/src/ResulTus.Resilience/README.md)
  — the policies registered here.
- [All ResulTus packages](https://github.com/sergteje/ResulTus#packages) — the full package table.

## Learn more

- [Resilience guide](https://github.com/sergteje/ResulTus/blob/main/docs/resilience.md) — policies,
  hedging, rate limiting, telemetry, cancellation and limits.

## Agent skills

Install this package's consumer-facing agent skill explicitly:

```bash
dotnet tool install -g dotnet-package-skills --prerelease
dotnet-package-skills install
```

Restore alone only caches the skill under `~/.nuget/packages/<package-id>/<version>/skills/`; the tool copies it into `.agents/skills/`. See [package agent skills](https://github.com/sergteje/ResulTus/blob/main/docs/package-skills.md) for the manual copy fallback and the full mapping.

MIT licensed. Source: [`sergteje/ResulTus`](https://github.com/sergteje/ResulTus).

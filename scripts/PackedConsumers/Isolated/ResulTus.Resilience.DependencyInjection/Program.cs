// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Resilience;
using ResulTus.Resilience.DependencyInjection;

var services = new ServiceCollection().AddResiliencePolicy(builder => builder.Retry(2, TimeSpan.Zero));
var invalid = services.TryAddNamedResiliencePolicies(new Dictionary<string, ResilienceOptions>
{
    ["good"] = new(),
    ["bad"] = new() { CircuitBreakerFailureThreshold = 2 },
});
if (!invalid.TryGetError(out var issues) || issues is null ||
    issues.Count != 1 || issues[0] != new ResiliencePolicyConfigurationIssue("bad", nameof(ResilienceOptions.CircuitBreakerOpenDuration)))
    throw new InvalidOperationException("Named batch did not return the expected safe issue.");
var valid = services.TryAddNamedResiliencePolicies(new Dictionary<string, ResilienceOptions>
{
    ["batch"] = new() { RetryMaxAttempts = 2 },
});
if (!valid.TryGetValue(out var returned) || !ReferenceEquals(services, returned))
    throw new InvalidOperationException("Valid named batch could not register.");
using var provider = services.BuildServiceProvider();
var batch = provider.GetRequiredKeyedService<ResiliencePolicy>("batch");
if (provider.GetKeyedService<ResiliencePolicy>("good") is not null ||
    !ReferenceEquals(batch, provider.GetRequiredKeyedService<ResiliencePolicy>("batch")))
    throw new InvalidOperationException("Named batch changed the wrong service descriptors.");
var result = await provider.GetRequiredService<ResiliencePolicy>()
    .ExecuteAsync(_ => Task.FromResult(Result<int>.Success(42)));
if (!result.TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Registered resilience policy failed.");

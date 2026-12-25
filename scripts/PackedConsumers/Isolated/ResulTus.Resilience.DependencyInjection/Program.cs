// Copyright (c) ResulTus. All rights reserved.

using Microsoft.Extensions.DependencyInjection;
using ResulTus;
using ResulTus.Resilience;
using ResulTus.Resilience.DependencyInjection;

var services = new ServiceCollection().AddResiliencePolicy(builder => builder.Retry(2, TimeSpan.Zero));
using var provider = services.BuildServiceProvider();
var result = await provider.GetRequiredService<ResiliencePolicy>()
    .ExecuteAsync(_ => Task.FromResult(Result<int>.Success(42)));
if (!result.TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Registered resilience policy failed.");

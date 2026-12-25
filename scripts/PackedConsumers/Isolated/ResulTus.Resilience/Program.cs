// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Resilience;

var policy = new ResiliencePolicyBuilder().Retry(2, TimeSpan.Zero).Build();
var result = await policy.ExecuteAsync(_ => Task.FromResult(Result<int>.Success(42)));
if (!result.TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Resilience policy failed.");

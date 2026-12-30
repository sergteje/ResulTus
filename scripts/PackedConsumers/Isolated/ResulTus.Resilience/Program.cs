// Copyright (c) ResulTus. All rights reserved.

using ResulTus;
using ResulTus.Resilience;

var policy = new ResiliencePolicyBuilder().Retry(2, TimeSpan.Zero).Build();
var result = await policy.ExecuteAsync(_ => Task.FromResult(Result<int>.Success(42)));
if (!result.TryGetValue(out var value) || value != 42)
    throw new InvalidOperationException("Resilience policy failed.");

var clock = new PackedDeadlineClock();
var bounded = new ResiliencePolicyBuilder().WithTimeProvider(clock)
    .Configure(new ResilienceOptions { Deadline = TimeSpan.FromMinutes(1) }).Build();
var expired = await bounded.ExecuteValueTaskAsync<int, string>(_ =>
{
    clock.Timestamp = TimeSpan.FromMinutes(1).Ticks;
    return ValueTask.FromResult(Result<int, string>.Success(1));
}, error => error.Code);
if (!expired.TryGetError(out var deadlineError) || deadlineError != ResilienceErrors.DeadlineExceededCode)
    throw new InvalidOperationException("Resilience total deadline failed.");

file sealed class PackedDeadlineClock : TimeProvider
{
    internal long Timestamp { get; set; }
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => Timestamp;
}

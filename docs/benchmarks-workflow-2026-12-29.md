# Workflow composition: scoped benchmark observations

Measured on 2026-12-29 using BenchmarkDotNet 0.15.8 DefaultJob, Release, .NET SDK 11.0.101 and runtime 10.0.16, Linux Ubuntu 24.04 GitHub-hosted shared runner (Intel Xeon 6975P-C 3.87 GHz; 4 logical, 2 physical cores). Both runs were sequential on the same host. Benchmark setup verifies scenario behavior before measurement.

| Method | Failure step | Run 1 mean | Run 2 mean | Allocated run 1 | Allocated run 2 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Inline | 0 | 123.3 ns | 130.0 ns | 32 B | 32 B |
| Composed | 0 | 124.4 ns | 121.5 ns | 32 B | 32 B |
| Observed | 0 | 357.6 ns | 352.6 ns | 64 B | 64 B |
| Inline | 1 | 121.7 ns | 125.4 ns | 80 B | 80 B |
| Composed | 1 | 122.0 ns | 128.1 ns | 80 B | 80 B |
| Observed | 1 | 212.1 ns | 221.1 ns | 112 B | 112 B |
| Inline | 3 | 149.2 ns | 150.5 ns | 80 B | 80 B |
| Composed | 3 | 149.0 ns | 149.8 ns | 80 B | 80 B |
| Observed | 3 | 362.5 ns | 384.6 ns | 112 B | 112 B |

Results are descriptive observations for the specified input and runner, not a general speed ranking or comparison with other hosts. High-priority scheduling was unavailable; shared-host contention and run-to-run variation limit precision. Allocations are managed allocations per operation and include any materialized outputs. The two measured runs and environment information are retained in [Actions artifact 18154676270](https://github.com/sergteje/ResulTus/actions/runs/52542965880/artifacts/18154676270) for 30 days; after expiry rerun the documented workflow to reproduce.

Run the scoped benchmark twice sequentially on the same host with SDK 11 and .NET 10 runtime:

```bash
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter '*WorkflowCompositionBenchmark*'
```

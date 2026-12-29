# Contracts context: scoped benchmark observations

Measured on 2026-12-29 using BenchmarkDotNet 0.15.8 DefaultJob, Release, .NET SDK 11.0.101 and runtime 10.0.16, Linux Ubuntu 24.04 GitHub-hosted shared runner (AMD EPYC 7763 3.24 GHz; 4 logical, 2 physical cores). Both runs were sequential on the same host. Benchmark setup checks scenario behavior before measurement.

| Method | Lines | Scenario | Run 1 mean | Run 2 mean | Allocated run 1 | Allocated run 2 |
| --- | ---: | --- | ---: | ---: | ---: | ---: |
| FixedRule | 16 | EarlyFailure | 2.774 us | 2.741 us | 2.47 KB | 2.47 KB |
| ContextRule | 16 | EarlyFailure | 3.000 us | 2.715 us | 2.47 KB | 2.47 KB |
| FixedRule | 16 | LateFailure | 2.851 us | 2.805 us | 2.55 KB | 2.55 KB |
| ContextRule | 16 | LateFailure | 2.785 us | 2.966 us | 2.55 KB | 2.55 KB |
| FixedRule | 16 | Success | 2.476 us | 2.428 us | 1.63 KB | 1.63 KB |
| ContextRule | 16 | Success | 2.575 us | 2.659 us | 1.63 KB | 1.63 KB |

Results describe these inputs and this runner, not a general speed ranking or comparison with other hosts. Shared-host contention, run-to-run variation and unavailable high-priority scheduling limit precision. Allocations are managed bytes per operation, not peak live memory. The two measured runs and environment information are retained in [Actions artifact 18184175173](https://github.com/sergteje/ResulTus/actions/runs/52610474903/artifacts/18184175173) for 30 days; after expiry rerun the documented workflow to reproduce.

Run the scoped benchmark twice sequentially on the same host with SDK 11 and .NET 10 runtime:

```bash
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter '*ContractContextBenchmark*'
```

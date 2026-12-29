# Collections traversal: scoped benchmark observations

Measured on 2026-12-29 using BenchmarkDotNet 0.15.8 DefaultJob, Release, .NET SDK 11.0.101 and runtime 10.0.16, Linux Ubuntu 24.04 GitHub-hosted shared runner (AMD EPYC 7763 3.24 GHz; 4 logical, 2 physical cores). Both runs were sequential on the same host. Benchmark setup verifies scenario behavior before measurement.

| Method | Count | Mixed | Run 1 mean | Run 2 mean | Allocated run 1 | Allocated run 2 |
| --- | ---: | --- | ---: | ---: | ---: | ---: |
| CollectSequential | 1024 | False | 491.6 us | 508.5 us | 152.76 KB | 152.76 KB |
| CollectParallel | 1024 | False | 588.9 us | 588.0 us | 328.89 KB | 316.34 KB |
| CollectBatches | 1024 | False | 621.0 us | 623.8 us | 322.75 KB | 313.55 KB |
| CollectSequential | 1024 | True | 498.6 us | 483.2 us | 152.76 KB | 152.76 KB |
| CollectParallel | 1024 | True | 571.9 us | 584.4 us | 293.99 KB | 321.77 KB |
| CollectBatches | 1024 | True | 631.0 us | 625.8 us | 321.23 KB | 312.74 KB |
| CollectSequential | 16384 | False | 7,999.9 us | 7,968.1 us | 2432.93 KB | 2432.93 KB |
| CollectParallel | 16384 | False | 9,442.7 us | 9,546.5 us | 5077.45 KB | 5047.73 KB |
| CollectBatches | 16384 | False | 10,077.8 us | 9,630.3 us | 4858.83 KB | 5031.66 KB |
| CollectSequential | 16384 | True | 8,024.0 us | 7,908.0 us | 2432.93 KB | 2432.93 KB |
| CollectParallel | 16384 | True | 9,102.8 us | 9,365.3 us | 4849.85 KB | 4709.27 KB |
| CollectBatches | 16384 | True | 9,646.0 us | 9,589.1 us | 4977.65 KB | 4975.44 KB |

Results are descriptive observations for the specified input and runner, not a general speed ranking or comparison with other hosts. High-priority scheduling was unavailable; shared-host contention and run-to-run variation limit precision. Allocations are managed allocations per operation and include any materialized outputs. The two measured runs and environment information are retained in [Actions artifact 18153698322](https://github.com/sergteje/ResulTus/actions/runs/52543117090/artifacts/18153698322) for 30 days; after expiry rerun the documented workflow to reproduce.

Run the scoped benchmark twice sequentially on the same host with SDK 11 and .NET 10 runtime:

```bash
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter '*TraversalReportBenchmark*'
```

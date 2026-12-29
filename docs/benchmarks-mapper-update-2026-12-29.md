# Mapper Update: scoped benchmark observations

Measured on 2026-12-29 using BenchmarkDotNet 0.15.8 DefaultJob, Release, .NET SDK 11.0.101 and runtime 10.0.16, Linux Ubuntu 24.04 GitHub-hosted shared runner (Intel Xeon Platinum 8370C 2.80 GHz; 4 logical, 2 physical cores). Both runs were sequential on the same host. The benchmark setup validates five destination fields against the hand-written mapping before measurement.

| Method | Run 1 mean | Run 2 mean | Allocated run 1 | Allocated run 2 |
| --- | ---: | ---: | ---: | ---: |
| Update_ResulTus | 2.303 ns | 2.312 ns | 0 B | 0 B |
| Update_HandWritten | 1.943 ns | 2.010 ns | 0 B | 0 B |

BenchmarkDotNet reported `-` for allocated bytes (no managed allocation detected per operation). These values are observations for this input and runner, not a general speed ranking or comparison with other hosts. High-priority scheduling was unavailable; shared-host contention, run-to-run variation and very short timings limit precision. The two measured runs and environment information are retained in [Actions artifact 18183416415](https://github.com/sergteje/ResulTus/actions/runs/52612032719/artifacts/18183416415) for 30 days; after expiry rerun the documented workflow to reproduce.

Run the scoped benchmark twice sequentially on the same host with SDK 11 and .NET 10 runtime:

```bash
dotnet run -c Release --project tests/ResulTus.Benchmarks -- --filter '*MapperBenchmark.Update_*'
```

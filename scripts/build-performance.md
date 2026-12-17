# Local build performance record

## Backend build (#4007)

Measured on a 12-core development machine under heavy load (load average 20-40), so absolute numbers are ranges from single runs. Execution time is dotnet's own Time Elapsed, separate from queue time. Debug configuration unless stated.

### What changed and the before/after

| Change | Before | After |
|---|---|---|
| Embedded Screenplay generation skip (Screenplay.Embedded) | `Samples/Shared` no-op rebuild 7.6 s, generation about 65% of it | no-op 2.3 s, generation 40-59 ms |
| Proxy generation skip | already incremental through the generator `--state-file` | no change needed: a no-op `Samples/Shared` rebuild is 2.5 s, `CratisProxyGenerator` 415 ms over 2 calls (about 200 ms per call to start the host) |
| `CratisDebugSingleTargetFramework=net11.0` (opt-in) | `Arc.Core` cold, both frameworks: 22-30 s (CoreCompile 41-57 s summed) | net11.0 only: 11-25 s (CoreCompile 10-23 s) |
| Analyzers off (`-p:RunAnalyzers=false -p:EnforceCodeStyleInBuild=false`, existing) | `Arc.Core` cold, both frameworks: 41-57 s CoreCompile | 12 s CoreCompile; with net11.0 only 2.8 s |
| `scripts/affected-build.mjs` (opt-in) | every project analyzed | only changed projects and their referrers analyzed, others compiled |

Analyzers are 60-85% of compile time, so the affected-project helper and the analyzers-off switch give the larger local saving; the single framework saving applies to compatible graphs only.

### Compatibility

- Shipped frameworks, full analyzers, warnings as errors and all frameworks in CI are unchanged: both opt-ins default off and never apply to Release.
- Projects that pin their own framework (net10.0-only OpenApi, OpenApi.Specs and the two build tools) keep it when the property is set. Forcing net11.0 on them fails with NETSDK1005, so graphs containing them are built without the property.

### Restore once, build once, run prebuilt tests (not pursued)

Arc.Core.Specs, 8,205 specs, single runs: no-op `dotnet build` 5.3 s; `dotnet test --no-build` 24.0 s; `dotnet test` with implicit restore and build 29.3 s; the prebuilt xUnit executable run directly 16.7 s.

Repeating restore and build costs about 5 s per test run when nothing changed, and the test host adds about 7 s over the executable: 5-12 s locally. That does not justify a build stamp target in the shared `Directory.Build.targets`. CI already builds once and runs prebuilt executables with TRX validation (`scripts/ci-test-shards.py`), so mismatched or missing results already fail there.

## Frontend incremental build (#4006)

Timings were not measured yet.

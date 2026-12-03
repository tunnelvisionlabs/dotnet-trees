# .NET Trees

Efficient implementations of standard .NET collection interfaces using tree data structures.

[![Build status](https://ci.appveyor.com/api/projects/status/wdrb3wg41lomsaxt/branch/main?svg=true)](https://ci.appveyor.com/project/sharwell/dotnet-trees/branch/main)

[![codecov](https://codecov.io/gh/tunnelvisionlabs/dotnet-trees/branch/main/graph/badge.svg)](https://codecov.io/gh/tunnelvisionlabs/dotnet-trees)

[![Join the chat at https://gitter.im/tunnelvisionlabs/dotnet-trees](https://badges.gitter.im/Join%20Chat.svg)](https://gitter.im/tunnelvisionlabs/dotnet-trees?utm_source=badge&utm_medium=badge&utm_campaign=pr-badge&utm_content=badge)

## Releases

[![NuGet](https://img.shields.io/nuget/v/TunnelVisionLabs.Collections.Trees.svg)](https://www.nuget.org/packages/TunnelVisionLabs.Collections.Trees) [![NuGet Beta](https://img.shields.io/nuget/vpre/TunnelVisionLabs.Collections.Trees.svg)](https://www.nuget.org/packages/TunnelVisionLabs.Collections.Trees/absoluteLatest)

* [Binaries (NuGet)](https://www.nuget.org/packages/TunnelVisionLabs.Collections.Trees)
* [Release Notes](https://github.com/tunnelvisionlabs/dotnet-trees/releases)
* [License](https://github.com/tunnelvisionlabs/dotnet-trees/blob/main/LICENSE)

## Build and test

On Windows, run `.\build\validate.ps1` from the repository root to build all
targets and run the tests with coverage in Debug and Release. For a single
configuration, run `.\build\validate.ps1 -Configuration Debug`. The command
prints the directory containing the build logs, test results, and coverage.

## Random indexed-read benchmarks

On Windows, use the repository SDK with the .NET 8 and .NET 10 runtimes and the
.NET Framework 4.8 Developer Pack. Run this command from
`TunnelVisionLabs.Collections.Trees.Benchmarks`.

```powershell
dotnet run -c Release -f net8.0 --no-launch-profile -- --filter '*RandomIndexedRead*' --runtimes net8.0 net10.0 net48
```

The cases compare `ImmutableTreeList<int>` with `ImmutableList<int>` on a packed
65,536-element list and on a list of the same size after 2,048 seeded insert/remove
pairs. Construction, edits, and index generation happen before timing. Each
operation in the report is one indexed read.

Add `--job Dry` to check that every case runs. Look in `BenchmarkDotNet.Artifacts`
for the report and the log, which records the tree library target and the
`ImmutableList<int>` reference assembly version.

BenchmarkDotNet searches the solution directory for the benchmark project by
filename. Keep additional copies of the project outside that directory.

## Single-element edit benchmarks

Run the point-edit suites from `TunnelVisionLabs.Collections.Trees.Benchmarks`.

```powershell
dotnet run -c Release -f net8.0 --no-launch-profile -- --filter '*PointEdit*' '*BuilderSetItem*' --runtimes net10.0 net48
```

| Suite | Timed work |
| --- | --- |
| `ImmutablePointEdit` | One edit on a frozen list. The scenarios cover `SetItem`, append, insert, and removal around leaf and root boundaries. |
| `PointEditBatch` | The same 32 edits with a new immutable result after each edit or with one builder. The builder timing includes `ToBuilder()` and the final `ToImmutable()`. |
| `BuilderSetItem` | One replacement per prepared builder. Setup prepares fresh builders, builders that just published a snapshot, or builders with an already-writable path to the same index. |

Each suite compares `ImmutableTreeList<T>` with `ImmutableList<T>` for integers,
strings, and a 32-byte value of four longs. The report's `Mean` and
`Allocated` columns show time and managed bytes per edit. Boundary scenario
names describe the current eight-slot tree. Keep those input sizes fixed when
comparing capacity changes so the cases remain comparable.

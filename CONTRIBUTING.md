# Contributor Guide

## Open Discussion

The most important part of an open source project is *open discussion*. If a developer, user, or other contributor has
a question, comment, suggestion, or concern about any part of this project, **please speak up**: create an issue or add
a comment to an existing issue or pull request.

This policy especially affects the emoji described below. Any user or contributor may freely use these symbols to
clarify intent during discussions. Questions and concerns from first-time contributors matter just as much as questions
and concerns from the original project developers.

## License

The code in this repository is licensed under the MIT license. A complete description of the license, as well as license
notices for 3rd-party code incorporated into this project, is available in the repository:

* [LICENSE](https://github.com/tunnelvisionlabs/dotnet-trees/blob/main/LICENSE)

## Build and test

On Windows, run `.\build\validate.ps1` from the repository root. It builds all
targets in Debug and Release and runs the x86 .NET Framework suite with coverage.
The extended suite runs on x64 .NET Framework, .NET Core 3.0, .NET 8, and .NET 10.
It exercises the portable library builds as well as the runtime-specific builds,
including the isolated wide-value copy checks. The .NET 10 suite uses the `net8.0`
builds of both shipping libraries. See [the validator](build/validate.ps1)
for the runtime versions and library pairings. The first local run downloads
and verifies the private runtimes under `obj/validation/cache`. AppVeyor passes
`-SkipExtendedTests` for its coverage jobs.

For a single configuration, run `.\build\validate.ps1 -Configuration Debug`.
The command prints the directory containing the build logs, test results, and coverage.

## Run benchmarks

On Windows, use the repository SDK, the .NET 8 and .NET 10 runtimes, and the
.NET Framework 4.8 Developer Pack. Run these commands from
`TunnelVisionLabs.Collections.Trees.Benchmarks`.

Compare indexed reads on packed and edited lists.

```powershell
dotnet run -c Release -f net8.0 --no-launch-profile -- --filter '*RandomIndexedRead*' --runtimes net8.0 net10.0 net48
```

Compare individual immutable edits, batches of edits, and builder replacement workflows.
Run the point-edit comparisons on one runtime at a time so each report uses the
`ImmutableList<T>` baseline for that runtime. For the next two commands, set
`$runtime` to `net48`, `net8.0`, or `net10.0`.

```powershell
$runtime = 'net8.0'
dotnet run -c Release -f net8.0 --no-launch-profile -- --filter '*ImmutablePointEdit<*' '*PointEditBatch*' '*BuilderSetItem*' --runtimes $runtime --artifacts "BenchmarkDotNet.Artifacts/$runtime"
```

Measure how the average time and allocation for a single edit change with list length.
The size sweep writes a `*-report-brief.json` file with the scenario and nominal count
in `Parameters`, nanoseconds per edit in `Statistics.Mean`, and bytes per edit in
`Memory.BytesAllocatedPerOperation`.

```powershell
dotnet run -c Release -f net8.0 --no-launch-profile -- --filter '*ImmutablePointEditBySize*' --runtimes $runtime --artifacts "BenchmarkDotNet.Artifacts/$runtime"
```

Compare `AddRange` and `InsertRange` when both operands are immutable lists.
Run one runtime at a time and write the baseline and candidate results to
separate artifact directories. The example records the baseline on .NET 10.

```powershell
dotnet run -c Release -f net8.0 --no-launch-profile -- --filter '*ImmutableTreeListJoin*' --runtimes net10.0 --artifacts 'BenchmarkDotNet.Artifacts/joins-baseline-net10'
```

For a shorter baseline, add `--job Short --warmupCount 4 --iterationCount 8
--iterationTime 100`. Use the same settings when measuring a candidate.

In the `AddRange` report, `P65536+E65536` indicates a packed destination and a
previously edited source, each with 65,536 elements. Both implementations replay
the same seeded edits for each edited operand and restore its original values
before timing. The scenarios cover equal sizes, unequal sizes in both operand
orders, partial and full leaf boundaries, and mixed edit histories. The full
matrix uses integers, with selected cases for strings and 32-byte tuples. The
workflows report uses a 4,099-element destination and a 2,051-element source.
Each builder benchmark measures `ToBuilder()`, one call to `AddRange` or
`InsertRange`, and `ToImmutable()`.

Use the Markdown reports for tables or the `*-report-brief.json` files for
plots. `Statistics.Mean` and `Memory.BytesAllocatedPerOperation` report
nanoseconds and managed bytes per complete range operation. `Parameters`
records the operand pair for `AddRange` or the `Edited` flag for the workflows.
Identify the measured runtime from the benchmark job. The JSON host runtime
identifies the process that launched BenchmarkDotNet.

Compare immutable queues and stacks with `ImmutableQueue<T>` and
`ImmutableStack<T>`. Run the first command for each of `net48`, `net8.0`, and
`net10.0`. After changing the tree implementation, use the second command
with the same runtime to measure only the tree cases. Keep the original
`Reference*` results for comparison.

```powershell
$runtime = 'net8.0'
dotnet run -c Release -f net8.0 --no-launch-profile -- --filter '*ImmutableQueueStack*' --runtimes $runtime --artifacts "BenchmarkDotNet.Artifacts/queue-stack-baseline/$runtime"
dotnet run -c Release -f net8.0 --no-launch-profile -- --filter '*ImmutableQueueStack*.Tree*' --runtimes $runtime --artifacts "BenchmarkDotNet.Artifacts/queue-stack-candidate/$runtime"
```

Match the job, benchmark type (including the element type), method, and
`Count` across runs. The brief JSON reports give mean nanoseconds and managed
bytes allocated per invocation. An invocation measures one operation on a
prepared snapshot, one factory call, one full enumeration, or one complete
workflow. Repeated dequeues and scans of the same snapshot let the reference
queue reuse its reversed back stack. Fill-and-drain includes that first
reversal on a fresh queue. Allocation totals include temporary objects and
cannot tell you how much memory a live snapshot retains.

Add `--job Dry` for a smoke check. Look in `BenchmarkDotNet.Artifacts` for the
reports and logs. The logs record the tree library target and the
`ImmutableList<T>` assembly version. BenchmarkDotNet searches the solution
directory for the benchmark project by filename. Keep additional copies of the
project outside that directory.

## Labels

This project uses many labels for categorizing issues and pull requests.

| Label | Meaning on Issue | Meaning on Pull Request |
| --- | --- | --- |
| bug | The issue concerns a bug in the code | The issue concerns a bug in the code |
| enhancement | The issue is an improvement to the code | The pull request is an improvement to the code |
| up for grabs | The issue is not assigned to a particular person. If you want to work on it, just add a comment saying so and it's yours! | Normally not applicable (see comments if observed on a pull request) |
| question | The issue is a question | Normally not applicable (see comments if observed on a pull request) |
| code review | n/a | The pull request is under review |
| needs discussion | The issue needs further discussion before an actionable decision can be made | The pull request needs further discussion before an actionable decision can be made |
| pull request | A pull request intended to address the issue has been created, but not yet merged | n/a |
| blocked | The issue cannot be fixed until another issue, which may be external, is addressed | The pull request cannot be merged until another issue, which may be external, is addressed |
| do not merge | n/a | The pull request should not be merged at this time. This could indicate a work-in-progress, a problem in the implementation code, or cases where the pull request depends on (is blocked by) another issue or pull request which has not been addressed. |
| in progress | A developer is currently working on the issue | A developer is currently making updates to the code in the pull request |
| fixed | The issue has been resolved | The pull request describes a new issue (i.e. no separate issue exists), and the content of the pull request was merged to fix the issue |
| duplicate | Another issue or pull request contains the original report for this topic | Another pull request was submitted to correct the issue. This is generally only applied to pull requests after another pull request to correct the issue is merged. |
| wontfix | The issue will not be corrected. The current behavior could be by design, out of scope, or cannot be changed due to the breaking changes policy for the project (see comments for details). | The pull request will not be merged due to a fundamental issue (see description for this label on issues) |

## Emoji

GitHub provides several emoji which can be included in many areas of the site, especially including comments on issues
and pull requests. To reduce confusion during evaluation of a pull request, the following emoji convey special intent.

* :question: (`:question:`) Indicates a question. This emoji comes with **no strings attached**, which means it's fine
  to simply answer the question in another comment without making any changes to code.

  In general, pull requests with an unanswered question will not be merged until *someone* addresses it. This could be
  the original creator of the issue or pull request, another contributor to the project, or even the person who asked
  the question.

* :exclamation: (`:exclamation:`) Indicates a problem with the code which will need to be addressed before changes can
  be merged into `main`. This *may* be accompanied by a specific suggestion for how to change the code. Any
  contributor is completely welcome to open a discussion regarding alternative solutions, even if the originally
  proposed change has already been made.

  Every active contributor to a project is likely to use the :exclamation: emoji (or similar) due to a simple
  misunderstanding or oversight in their evaluation. **This is absolutely fine.** If you notice a case like this, simply
  add a comment to clarify the intent and the exclamation can be considered resolved.

  Pull requests with an unresolved exclamation will not be merged until they are addressed by either a change in the
  code or a detailed explanation. While it is possible for code with an exclamation to be merged, this will usually only
  occur if *all* of the following conditions hold:

    * The rationale is fully and clearly explained
    * The code corrects an issue that is likely to affect users
    * All other proposed solutions are either too time-consuming to implement or are equally (or more) problematic

* :bulb: (`:bulb:`) Indicates an idea or suggestion regarding a potential change in the code. These items will not
  necessarily block the inclusion of code into the `main` branch, especially in cases where suggestions are trivial
  and no other issues were found during code review.

  In certain trivial cases (e.g. a simple formatting change), a core contributor on the project may make the suggested
  change themselves in the process of merging a pull request. Like the :exclamation: emoji, :bulb: suggestions invite
  open discussion about alternative solutions from any contributor.

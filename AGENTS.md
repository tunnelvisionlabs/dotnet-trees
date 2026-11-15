# Repository guidance

## Project and scope

This repository implements standard .NET collection interfaces with tree data
structures. Run commands from the repository root unless stated otherwise.

| Path | Purpose |
| --- | --- |
| `TunnelVisionLabs.Collections.Trees/` | Public mutable and immutable collections |
| `TunnelVisionLabs.Collections.Trees.Experimental/` | Companion library sharing the main namespace |
| `TunnelVisionLabs.Collections.Trees.Test/` | xUnit tests for both libraries |
| `TunnelVisionLabs.Collections.Trees.Benchmarks/` | BenchmarkDotNet executable |
| `build/` | Legacy PowerShell build, coverage, key-check, and publication scripts |

When changing C# or reviewing XML API comments, read
[the C# and API guidance](docs/agent-guidance/csharp.md). For issue, PR, or
review work, read [CONTRIBUTING.md](CONTRIBUTING.md); its labels, open-discussion
policy, and review emoji meanings remain authoritative.

## Working conventions

- Inspect nearby code, manifests, and applicable configuration before choosing
  an approach. Preserve local idioms, compatibility, and unrelated user work.
  Keep cleanup tied to the requested outcome.
- Let `.editorconfig`, `stylecop.json`, the project-selected `*.ruleset`, and
  `Directory.Build.*` govern mechanical C# style and diagnostics. There is no
  configured standalone formatter; do not introduce one for incidental cleanup.
- For larger changes, use coherent, reviewable steps with observable outcomes,
  real dependencies, and appropriate checks. Add regression coverage with the
  behavior it protects; introduce infrastructure with its first real consumer.
- Write documentation for readers who have not seen the conversation. Lead
  with purpose, scope, and the useful answer; keep material qualifications with
  their claims. Use examples or tables when they reduce interpretation, and
  keep explanation proportional to the reader's task.
- Code and public declarations establish implemented behavior. Current guides
  explain the applicable branch or release; GitHub issues own future scope and
  progress; completed issues, PRs, and Git history preserve earlier decisions.
  Keep one primary home per topic. Update affected contracts when behavior
  changes, label plans as plans, and remove superseded instructions unless
  they still explain migration or a current limitation. Closure alone does
  not establish implementation or acceptance.
- Report changed behavior, significant tradeoffs, checks actually performed,
  and material limitations. Distinguish compilation, test execution, benchmarks,
  packaging, and publication; none establishes the others.

## Tooling and verification

- `global.json` selects SDK `3.1.400` with `latestPatch` roll-forward;
  `Directory.Build.props` selects C# 8.0. Preserve the SDK, language version,
  target frameworks, pinned dependencies, NuGet sources, and package/versioning
  conventions unless the requested work changes them. A newer installed SDK
  does not establish compatibility. Pin newly needed tools; do not repeat the
  legacy script's moving `latest/nuget.exe` download in new workflows.
- The two libraries target `net45`, `netstandard1.1`, `netstandard2.0`, and
  `netstandard2.1`. Tests target `net452`; benchmarks target `net461`. The test
  and benchmark executables require Windows .NET Framework support. Check all
  affected library targets and both Debug and Release for implementation work.
- Use the Windows/Visual Studio 2019 CI workflow in `appveyor.yml` as the build
  reference. With compatible SDK, NuGet, MSBuild, and targeting packs available,
  the restore and build commands from the root are:

  ```powershell
  nuget restore dotnet-trees.sln
  MSBuild.exe dotnet-trees.sln /m /nr:false /p:Configuration=Debug
  MSBuild.exe dotnet-trees.sln /m /nr:false /p:Configuration=Release
  ```

  Command-line warnings are errors through `Directory.Build.props`; preserve
  its existing Visual Studio exception and explicit diagnostic suppressions.
- CI runs the built `TunnelVisionLabs.Collections.Trees.Test.dll` using the
  x86 xUnit console under OpenCover in each configuration. In AppVeyor, where
  `xunit20` identifies the installed runner directory, a direct Debug test run
  after building is:

  ```powershell
  & "$env:xunit20\xunit.console.x86.exe" .\TunnelVisionLabs.Collections.Trees.Test\bin\Debug\net452\TunnelVisionLabs.Collections.Trees.Test.dll -noshadow
  ```

  Use the corresponding Release output for Release. Outside CI, locate a
  compatible installed x86 runner rather than assuming this variable exists.
  Preserve CI's configured coverage checks for implementation work. A build
  alone does not run tests, and this test project has no `Microsoft.NET.Test.Sdk`
  reference establishing a `dotnet test` workflow.
- `build/build.ps1` expects its working directory to be `build/`; it restores,
  builds, signs, checks keys, and copies packages. Inspect prerequisites before
  using it: its MSBuild discovery and key-target list have legacy assumptions.
  `build/opencover-report.ps1` also expects runner/report packages missing from
  the current `.nuget/packages.config`. Do not bypass checks or change the
  toolchain merely to make these scripts pass; report the specific limitation.
- Match checks to the change. For prose-only changes, review accuracy, links,
  commands, whitespace, and instruction scope; do not add tests or run an
  unrelated build solely to restate prose. For code, run affected regression
  tests and required build/CI checks. Broaden checks only for a new change,
  failure, or unresolved concern. Report unavailable checks as unverified.
- Limit formatting and generated output to intended paths. Inspect output
  destinations and preserve unrelated artifacts and the Git index. Do not
  install system tools or change machine/security settings without authorization.

## GitHub work and external actions

- Before authorized issue work, resolve the repository, search existing work,
  and read relevant bodies and comments. Use self-contained titles and bodies
  describing the problem, impact, outcome, and acceptance before design detail.
  Separate observations, assumptions, and proposed approaches.
- Preserve CONTRIBUTING.md's labels and review conditions. Discover supported
  native issue types and parent/blocker relationships rather than inferring
  them from labels or tool omissions. Use actual dependencies, keep ordering
  in the parent, and avoid duplicate relationship lists. If a connector omits
  native types, use an authorized API route when available; verify saved types
  and relationships, or report the access/tool limitation.
- Put substantial issue-specific technical detail below the introduction in
  a closed details section. Preserve unrelated metadata and acceptance criteria.
  Keep the body current as scope changes. Prefer structured arguments or body
  files with actual newlines, and read saved changes back after writing.
- Local builds and package preparation do not authorize publishing NuGet
  packages, uploads, GitHub writes, pushing, merging, or account changes.
  Establish operation, target, and scope before external writes; reuse existing
  authorization. Inspect uncertain results before retrying. Preserve endpoint
  identity and authentication checks. `build/push.ps1` publishes to NuGet.
- Existing strong-name signing with repository-configured development/test
  keys is part of the local build. Release signing, changing keys, or publishing
  requires authorization for that operation. Keep deliberate checked-in keys
  intact; do not add credentials, tokens, private logs, or unrelated reference
  data to tracked files, diagnostics, issues, or packages. Use fictional fixtures
  and keep tests independent of live services. Verify ignore coverage before
  storing sensitive evidence and redact evidence before sharing.

## Personal-origin rules shared by this project

The following Git and writing rules originate as personal guidance and apply
to agent work throughout this repository. Their authorization constraints are
requirements, separate from commit-message and presentation defaults.

### Git authorization

- Treat staging/index changes and commit creation as separate user-controlled
  actions. Never treat either as an implied finishing step. Do not run `git add`,
  `git commit`, `git commit --amend`, `git reset`, `git restore --staged`, or an
  equivalent operation unless the user explicitly and unambiguously requests
  that specific action in the current task. Permission to commit does not
  permit staging, and permission to stage does not permit committing.
- Requests such as "finish", "wrap up", "ship", "prepare the changes", or
  "make it ready" do not authorize staging or committing. If a requested
  operation needs an additional staging or commit action without authorization,
  stop and ask. Preserve the existing staging state; leave changes unstaged by
  default and report modified files.
- When staging is authorized, select explicit paths, inspect the staged diff,
  and preserve unrelated staged content.
- A request for a commit message authorizes drafting only. Suggest a message
  after completed repository changes unless the user requests otherwise, using
  the agent's supported draft presentation format.
- Direct issue closure requires explicit authorization. An authorized resolving
  commit may include `Fixes #123` for bugs or `Closes #123` for completed behavior
  or tasks without separate closure permission; this does not authorize pushing
  or merging. Use `Refs #123` for partial work or outstanding acceptance, preserve
  merge/acceptance conditions, and explain what remains open.

### Commit messages

Apply construction rules only when commit creation is explicitly authorized.
Prefer an action that accepts the complete formatted message verbatim. If
using PowerShell directly, use PowerShell syntax only, preferably a here-string
for multiline text. In a double-quoted PowerShell string, actual newline escapes
are `` `n `` and `` `n`n ``; use `` `r`n `` only when CRLF is explicitly required.
Never use literal `\n`, `\\n`, Bash `$'...'` quoting, or another shell layer for
message newlines. Verify the stored message with `git log -1 --format=%B` after
creation. Do not amend without explicit authorization.

Unless more specific repository instructions establish another convention:

- Use `feat|fix|chore|docs|refactor|test|build|ci(<scope>): <summary>` with a
  specific imperative subject at most 50 characters long. Wrap body text at
  72 characters, with blank lines after the subject and between paragraphs.
- Explain the problem and why the change is needed before what changed, for
  a reader who has not seen the discussion. Describe user-visible behavior,
  important defaults/flags/environment variables, useful implementation context,
  and compatibility risks. Use `BREAKING CHANGE:` when applicable.
- Prefer paragraphs; use bullets when they improve organization. Omit routine
  successful validation from the message and report it in the response. Mention
  validation in the message only for critical failures, skipped checks, or
  checks that were impossible.

### Writing and review presentation

- Use clear, familiar language, concrete examples, and Oxford commas.
- Include material tradeoffs, validation, and remaining limits in change
  explanations. Use concise, action-oriented PR titles naming the actual
  change and scope; PR titles do not inherit commit prefixes or the 50-character
  subject limit.
- Align PR titles and descriptions with the final diff. Omit abandoned work
  unless it explains a decision reviewers need. Show complete proposed titles
  and bodies for review, or clearly label excerpts; label alternatives stably.

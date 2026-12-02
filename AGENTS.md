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
[the C# and API guidance](docs/agent-guidance/csharp.md). When changing reusable
PowerShell scripts/functions or writing or reviewing documentation, API
explanations, script help, or review material, also read
[the documentation guidance](docs/agent-guidance/documentation.md).
For issue, PR, or review work, read [CONTRIBUTING.md](CONTRIBUTING.md); its labels,
open-discussion policy, and review emoji meanings remain authoritative.

## Working conventions

- Inspect nearby code, manifests, and applicable configuration before choosing
  an approach. Preserve local idioms, compatibility, and unrelated user work.
  Keep cleanup tied to the requested outcome.
- Let `.editorconfig`, `stylecop.json`, the project-selected `*.ruleset`, and
  `Directory.Build.*` govern mechanical C# style and diagnostics. There is no
  configured standalone formatter; do not introduce one for incidental cleanup.
- For larger changes, use coherent, reviewable steps with observable outcomes,
  reasons, real dependencies, and appropriate checks. Suggested order does not
  create a dependency; keep independent work independent. Keep completed steps
  buildable or otherwise usable, with their applicable checks. Add regression
  and failure coverage in the step introducing the behavior, rather than a
  final generic testing task; later integration work covers paths first
  testable there. Introduce infrastructure, dependencies, runtime choices,
  modules, and abstractions with their first real consumer.
  If commits are separately authorized, each should make an understandable
  contribution; a work item may need several commits.
- Preserve all supported library targets while building and testing on Windows.
  State any additional development or deployment target when it becomes
  relevant. Defer unrelated deployment or packaging research until its first
  useful validation point.
- Write for readers who have not seen the conversation, and keep material
  qualifications with their claims. Distinguish required outcomes, preferred
  representations, tentative or selected approaches, observed behavior, and
  accepted readiness. Label plans, performance targets, and scaffolding.
- Code and public declarations establish implemented behavior. Current guides
  explain the applicable branch or release; GitHub issues own future scope and
  progress; completed issues, PRs, and Git history preserve earlier decisions.
  Keep one primary home per topic. Update affected contracts when behavior
  changes, label plans as plans, and remove superseded instructions unless
  they still explain migration or a current limitation. Closure alone does
  not establish implementation or acceptance. Useful summaries and repeated
  contracts may serve distinct readers without duplicating work tracking.
- Report changed behavior, significant tradeoffs, checks actually performed,
  and material limitations. Distinguish compilation, test execution, benchmarks,
  packaging, and publication; none establishes the others.

## Tooling and verification

- `global.json` selects the .NET SDK feature band and patch roll-forward policy.
  AppVeyor pins the SDK patch it installs. `Directory.Build.props` selects the
  C# language version through `LangVersion`. Preserve the SDK, language version,
  target frameworks, pinned dependencies, NuGet sources, and package/versioning
  conventions unless the requested work changes them. A newer installed SDK
  does not establish compatibility. Pin introduced tools, dependencies, SDKs,
  components, and build assets with their first consumer; avoid moving tags,
  unpinned downloads, and incidental upgrades. Do not repeat the legacy script's
  moving `latest/nuget.exe` download in new workflows.
- Both libraries target multiple frameworks. See `TargetFrameworks` in the
  [main library project](TunnelVisionLabs.Collections.Trees/TunnelVisionLabs.Collections.Trees.csproj)
  and [experimental library project](TunnelVisionLabs.Collections.Trees.Experimental/TunnelVisionLabs.Collections.Trees.Experimental.csproj).
- Build all affected library targets in Debug and Release for implementation
  work. The test and benchmark executables require Windows .NET Framework
  support.
- Use the Windows .NET CLI workflow in `appveyor.yml` as the build reference.
  Install an SDK that satisfies `global.json`. From the repository root, run

  ```powershell
  dotnet restore dotnet-trees.sln
  dotnet build dotnet-trees.sln --configuration Debug --no-restore
  dotnet build dotnet-trees.sln --configuration Release --no-restore
  ```

  AppVeyor restores the coverage tools from `.nuget/packages.config` separately.
  `Directory.Build.props` treats command-line warnings as errors. Preserve its
  existing Visual Studio exception and explicit diagnostic suppressions.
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
- `build/build.ps1` implements the legacy Visual Studio build and packaging
  workflow and expects `build/` as its working directory. Use the .NET CLI
  commands above for current builds. The script's MSBuild discovery, key-target
  list, and package filenames still reflect the older workflow.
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
  Respect generated files, caches, private data, and tool exclusions; a check
  for one format does not cover every repository format. Use explicit paths or
  existing changed-file commands when appropriate, review the diff, and run
  applicable checks after preparation. Repeat preparation or checks when later
  edits invalidate them. Preserve configured suites, dependency integrity
  checks, and relevant lockfiles; report actual tool/platform identities and
  unavailable checks without bypassing them.

## GitHub work and external actions

- Before authorized issue work, resolve the repository, search existing work,
  and read relevant bodies and comments. Use self-contained titles and bodies
  describing the problem, impact, outcome, and acceptance before design detail.
  Match title verbs to the deliverable: investigate, add, validate, or decide.
  Investigations state questions, expected evidence, significant version
  differences, and uncertainty; implementation/acceptance work states observable
  outcomes and reviewable completion. Separate confirmed observations,
  documented capabilities, assumptions, and proposed approaches.
- Preserve CONTRIBUTING.md's labels and review conditions. Discover supported
  native issue types and parent/blocker relationships rather than inferring
  them from labels or tool omissions. For new issues, select an appropriate
  supported native type following repository conventions; a label is not a
  substitute. If a connector omits the field, use an authorized GitHub API
  route to read/set it while preserving issue identity and other metadata.
  Verify the saved type through an interface exposing it; an omitted field
  proves nothing. Distinguish unsupported types, connector limitations, and
  API access/operation failures in reports. Use native parent/blocker relations
  for actual dependencies where supported, organize stories as reviewable
  logical children, keep overall order in the parent, and avoid duplicate
  relationship lists, redundant transitive blockers, or child sequence metadata.
- Put substantial issue-specific technical detail below the introduction in
  a closed details section with a descriptive summary. Keep global privacy,
  testing, and authorization rules here instead of repeating them in issues.
  Preserve state, labels, native type, relationships, unrelated metadata, and
  accurate requirements and acceptance criteria. Keep the body current as scope
  changes; comments may retain evidence but must not become the only current
  scope. Prefer structured arguments or body files with actual newlines, and
  read saved text and changed relationships back after writing. Reuse existing
  authorization without adding a redundant approval step. Local completion
  does not satisfy an outstanding merge or broader acceptance condition.
- Local builds and package preparation do not authorize publishing NuGet
  packages, uploads, GitHub writes, pushing, merging, or account changes.
  Establish operation, target, and scope before external writes; reuse existing
  authorization. Inspect uncertain results before retrying. Preserve endpoint
  identity and authentication checks. `build/push.ps1` publishes to NuGet.
  Judge read-only investigations by their effects, not their HTTP method or
  label. Do not probe a live mutation endpoint to discover its behavior.
  Preserve certificate checks and protocol integrity; verify service identity
  before credentials or writes, since an address alone may not establish it.
  After failure, do not silently switch targets, transports, or recovery
  methods. Report exact evidence: an accepted request or local check does not
  establish deployment, publication, or durable remote state.
- Existing strong-name signing with repository-configured development/test
  keys is part of the local build. Release signing, changing keys, or publishing
  requires authorization for that operation. Keep deliberate checked-in keys
  intact; do not add credentials, tokens, private logs, or unrelated reference
  data to tracked files, diagnostics, issues, or packages. Use fictional fixtures
  and keep tests independent of live services. Verify ignore coverage before
  storing sensitive evidence and redact evidence before sharing.
  Store it only in a repository-local private location with verified ignore
  coverage or a deliberately established ignore policy. Protect private
  addresses, identities, raw captures, databases, and logs as well as secrets;
  client-visible settings are not private storage. Keep unrelated private
  reference names, links, and machine paths out of ordinary deliverables;
  attribute sources only when authorized in an appropriate maintenance record.
  Inspect the actual sharing package for secrets, stale artifacts, local paths,
  and raw evidence. Retain outputs by purpose, preserving intentional packages,
  saved configurations, and requested evidence instead of blanket deletion or
  ignore rules.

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

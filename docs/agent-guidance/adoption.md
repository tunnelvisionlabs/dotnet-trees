# Guidance adoption record

Read this maintenance record when asked to adopt or refresh guidance,
including guidance for a new language or technology. It is not required
reading during routine development and is not active agent guidance.

- Source library: `C:\dev\agent-guidance`, remote
  `https://github.com/tunnelvisionlabs/agent-guidance.git`.
- Source revision: `5835d510bc499ceb51a0a6af378c888009cf8b74`.
  The source working tree was clean when inspected.
- Adopted on: 2026-11-15.
- Destination baseline: `d41d0203d1c248a5468a92e65038d0582c9e53dd`;
  initially clean working tree and empty staging area.
- Workflow: source `skills/adopt-guidance/SKILL.md` and `docs/adopting.md`;
  record structure follows `templates/adoption-record.md`.
- Destination instructions: `AGENTS.md` and its explicitly required local
  reference `docs/agent-guidance/csharp.md`.

## Selected modules

Paths in the source column are relative to the source library at the exact
revision above. Team modules have shared project scope. The two personal
modules retain their personal source audience despite shared adoption.

| Module ID | Source path | Agreed scope and destination | Local adaptations and reasons |
| --- | --- | --- | --- |
| shared.defaults | `guidance/shared/defaults.md` | Shared; `AGENTS.md`, Working conventions and Tooling and verification | Uses existing configuration and CI, preserves unrelated work, and scales checks to changes. Mechanical settings remain in their existing files. |
| shared.documentation | `guidance/shared/documentation.md` | Shared; `AGENTS.md`, Working conventions; `docs/agent-guidance/csharp.md`, API documentation | Condensed reader/task-based prose rules; XML details are required only for C#/API work. |
| shared.documentation-lifecycle | `guidance/shared/documentation-lifecycle.md` | Shared; `AGENTS.md`, Working conventions and GitHub work | Existing reusable library, not a pre-MVP product. Code/contracts, current guides, GitHub work, and history retain distinct authority; no new roadmap/archive system. |
| shared.api-contracts | `guidance/shared/api-contracts.md` | Shared; `docs/agent-guidance/csharp.md` | Required collection/comparer, mutation, builder, enumeration, ownership, and compatibility documentation; keep repairs scoped to new/changed/requested contracts. Public API manifests remain authoritative for declared surface. |
| shared.sensitive-data | `guidance/shared/sensitive-data.md` | Shared; `AGENTS.md`, GitHub work and external actions | Relevant to keys, package publication, and reference material. Preserve deliberately tracked development/test keys; protect newly introduced secrets and sensitive evidence. No blanket artifact/key deletion. |
| shared.live-system-access | `guidance/shared/live-system-access.md` | Shared; `AGENTS.md`, GitHub work and external actions | NuGet publication and GitHub writes are external actions. Existing local strong-name signing is part of configured builds; release signing/key changes/publication retain separate authorization. No device workflow. |
| strategies.behavior-testing | `guidance/strategies/behavior-testing.md` | Shared; `AGENTS.md`, Tooling and verification; `docs/agent-guidance/csharp.md`, Tests and performance evidence | Retains xUnit, BCL comparison tests, randomized fixtures, throwing enumerables, and meaningful internal tree-invariant tests. No prose-mirroring tests. |
| strategies.incremental-delivery | `guidance/strategies/incremental-delivery.md` | Shared; `AGENTS.md`, Working conventions and GitHub work | Applies to larger implementation/issue work; regression tests accompany behavior. Does not authorize commits or select a new deployment platform. |
| strategies.github-planning | `guidance/strategies/github-planning.md` | Shared; `AGENTS.md`, GitHub work; existing `CONTRIBUTING.md` retained | Repository explicitly uses GitHub issues/PRs. Preserve local labels and review semantics; discover native types/relationships when authorized issue work needs them. Do not assume labels establish native types. |
| strategies.reproducible-verification | `guidance/strategies/reproducible-verification.md` | Shared; `AGENTS.md`, Tooling and verification | Windows/VS2019 CI, pinned SDK/C# and NuGet packages, explicit command prerequisites, Debug/Release checks, and legacy-script limitations. No new formatter/tool installation or toolchain migration. |
| languages.csharp | `guidance/languages/csharp.md` | Shared, C# tasks in all four projects; `docs/agent-guidance/csharp.md` | C# 8.0 and all actual targets govern feature/BCL availability. Retain current nullable settings, public API files, metadata filenames, and collection idioms. Exclude unsupported modern syntax and host/ORM guidance. Async rules are conditional on actual new work. |
| languages.dotnet-xml-docs | `guidance/languages/dotnet-xml-docs.md` | Shared, API documentation work; `docs/agent-guidance/csharp.md` | Documentation is required, directly or through accurate inheritance/includes. The user's clarification establishes that suppressed warnings accommodate compiler limitations around inheritdoc, not optional coverage. Preserve diagnostics, require complete new/changed contracts, and keep repairs within scope without runtime redesign or assuming renderer support. |
| personal.git | `guidance/personal/git.md` | Shared project adoption; `AGENTS.md`, Personal-origin rules shared by this project | User explicitly chose shared project scope for the additional Git rules. Existing personal authorization constraints and message conventions are preserved in the shared text without weakening them; user-level instructions are unchanged. Additional rules cover explicit staging paths/diff review, draft-only messages, issue closure/partial acceptance, and paragraph preference. Repository scope does not change the user's every-repository constraints elsewhere. |
| personal.writing | `guidance/personal/writing.md` | Shared project adoption; `AGENTS.md`, Writing and review presentation | User explicitly chose shared project scope. Retains Oxford commas, concrete explanations, final-diff PR descriptions, complete review drafts, and PR-title/commit-subject distinction; uses the agent's required presentation format. |

## Selected skills

No skills were installed or copied. `adopt-guidance` was invoked from the
source revision above for this maintenance task only. It is not needed for
routine development. `docpass` was evaluated separately: the selected standing
API/XML rules cover current needs, and no recurring documentation-only workflow
was requested. Its omission keeps this initial adoption small; it can be
selected explicitly during a later refresh without changing these modules.

## Equivalent existing guidance retained unchanged

These are retained authorities or established practices, not files regenerated
from the library. Active instructions require the relevant local guide, defer
mechanical details to configuration, and make implicit development practices
explicit only where useful. No source-library access is needed to follow them.

| Library module(s) | Existing destination/evidence retained unchanged | Mapping |
| --- | --- | --- |
| personal.git | User-supplied Personal Git Safety, Commit Message Construction, and Commit Message Guidelines | Existing personal rules already establish separate staging/commit authorization, preservation of staging, PowerShell multiline handling, stored-message verification, Conventional Commits, 50/72 wrapping, issue keywords, and compatibility notices. Those instructions were not edited. Shared repository text preserves these semantics and adds only the selected scope/rules. |
| shared.defaults; strategies.reproducible-verification; languages.csharp | `.editorconfig`, `stylecop.json`, `TunnelVisionLabs.Collections.Trees.ruleset`, `TunnelVisionLabs.Collections.Trees.Internal.ruleset` | Mechanical naming, qualification, `var`, braces, file encoding, headers, element ordering, and analyzer policy stay configured once. No parallel style checklist replaces them. |
| languages.csharp; strategies.reproducible-verification | `global.json`, `Directory.Build.props`, `Directory.Build.targets`, all four `*.csproj`, `NuGet.Config` | SDK 3.1.400/latestPatch, C# 8.0, nullable annotations, framework matrix, warnings-as-errors/IDE exception, pinned packages/sources, resource generation, signing, package generation, and Nerdbank.GitVersioning remain unchanged. |
| shared.api-contracts; languages.csharp | Both libraries' `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`; PublicApiAnalyzers in `Directory.Build.props` | Retain analyzer-checked surface baselines and nullable API entries, with ordinary additions in Unshipped. No manifest regeneration or release-baseline promotion. |
| languages.dotnet-xml-docs; shared.api-contracts | XML generation and CS1573/CS1591 suppression in `Directory.Build.props`; SA1600/SA1601 settings in the public ruleset; existing XML in `ValidationRules.cs` and enumerator files | Keep existing diagnostic configuration unchanged. Per the user's clarification, warning suppression accommodates compiler limitations around inherited documentation; required contracts may be documented directly or inherited accurately. Sparse comments and absent warnings do not establish that documentation is optional. |
| strategies.behavior-testing | `TunnelVisionLabs.Collections.Trees.Test/TreeListTest.cs`, `Immutable/ImmutableTreeListTest.cs`, abstract set/dictionary tests, `Generator.cs`, `EverythingThrowsEnumerable*` | Existing public/interface behavior, BCL equivalence, range/failure, randomized, and deliberate packed-tree checks remain intact. Shared helpers remain in their current locations. |
| strategies.reproducible-verification | `appveyor.yml`, `.nuget/packages.config`, `codecov.yml`, benchmark project and `Program.cs` | Retain Windows/VS2019 Debug+Release builds, OpenCover+x86 xUnit, coverage exclusions/flags, and BenchmarkDotNet. No new coverage target or benchmark-as-test requirement. |
| strategies.github-planning; shared.documentation-lifecycle | `CONTRIBUTING.md`, Open Discussion, Labels, and Emoji | The local label table and question/problem/suggestion semantics remain the single detailed reference, including discussion and merge conditions. They are explicitly required for relevant work, not copied into another table. |
| shared.documentation-lifecycle | `README.md`, `version.json`, `CONTRIBUTING.md`, current Git history | Current release links and main-branch references remain in place; provenance stays in this maintenance record. No duplicate roadmap, changelog, or historical archive was introduced. |
| shared.live-system-access; shared.sensitive-data | `build/push.ps1`, project signing properties, `build/keys/`, `.gitignore` | Preserve intentional publication/signing configuration and artifacts; preparation does not authorize running publication or changing keys. No key contents were exposed or changed. |

## Relevant omissions and decisions

- **Personal scope:** In this adoption, the user chose shared project scope for
  both the additional personal Git rules and personal writing preferences.
  Source audiences remain personal. Reuse these explicit choices for unchanged
  rules on refresh; ask about newly applicable rules or changed scope. No user
  profiles, ancestor instructions, global settings, or other repositories were
  changed. No personal-only filename or unsupported automatic loader was invented.
- **Local style over generalized preferences:** The configured rules and nearby
  code govern style, including allowed unbraced statements and metadata names.
  Do not introduce modern C# syntax or formatter defaults. `dcc66a0` deliberately
  selected C# 8; `5478a05` deliberately selected SDK 3.1.400. Installed SDKs do not
  supersede those decisions.
- **Nullable history versus current state:** `09cdd6e` enabled nullable support
  with temporary file opt-outs; `b0f7bf6` migrated ImmutableTreeList, and `fa6f986`
  migrated TreeList. Current C# sources have no `#nullable disable` directives.
  Preserve today's enabled context and annotations; do not describe the old
  opt-outs as current policy. `9c62764` introduced nullable API baselines and the
  retained RS0041 suppression. Adoption does not reopen diagnostic policy.
- **Required documentation and inherited contracts:** On 2026-11-15, the user
  clarified that relaxed documentation warnings accommodate the compiler's lack
  of understanding of `inheritdoc`; documentation is required. The initial
  adoption incorrectly inferred optional coverage from the suppressions and
  sparse comments. Corrected active guidance requires documentation for public
  and protected APIs and meaningful shared members, directly or through accurate
  inheritance/includes, with complete new/changed contracts. Keep diagnostic
  configuration unchanged and verify inherited contracts beyond compiler
  warnings. This clarification governs interpretation of the existing build
  comments; it does not expand this adoption into a repository-wide API rewrite.
- **Public behavior versus tree invariants:** Public-boundary tests are the
  default, but current `Validate(ValidationRules.RequirePacked)` and related
  internal assertions deliberately protect packing/structural-sharing behavior.
  BCL comparisons and internal validation are complementary. The immutable-test
  history (`bc9c25f`, `d854076`) supports retaining these tests, not replacing them
  with public sequence equality alone.
- **Reproducibility versus legacy helpers:** CI and current manifests govern
  documented restore/build/test shapes. `build/keys.ps1` still lists
  `netstandard1.0`/`netstandard1.3`, unlike the current project targets;
  `build/build.ps1` assumes an older registry/MSBuild layout and downloads a
  moving NuGet executable. Coverage helper requests `ReportGenerator` and
  `xunit.runner.console` absent from `.nuget/packages.config`. Their history
  still traces to `c57f306`; the VS2019 update `e22216b` did not repair all these
  assumptions. Record limitations rather than recommending bypasses, silently
  upgrading tools, or fixing scripts outside this guidance task.
- **Signing versus external-write safety:** Strong-name signing with configured
  development/test keys is already an ordinary build step. Treating every
  such signature as a newly gated external action would break existing practice.
  Preserve local signing and separately require authorization for release/key
  changes and publication. Existing tracked keys are deliberate repository
  assets, not a reason for blanket secret removal.
- **GitHub planning versus local conventions:** CONTRIBUTING.md establishes
  GitHub planning and labels. New native-type/relationship guidance is
  conditional on authorized issue work and actual server/tool support; no live
  issue types were assumed or changed. `d41d020` records the current `main`
  branch-reference decision. No issue, PR, comment, or remote state was written.
- **Other omissions:** No TypeScript/JavaScript, C/ESP-IDF, Home Assistant,
  Solid/UI styling, media, or manufactured-model modules match this repository.
  Windows test-recovery was not selected: no Application Control rejection of
  a newly built test executable occurred. No pre-MVP framing, hosted/live test
  infrastructure, modern async platform, or repository-wide formatter was added.
- No unresolved material conflict remains after the shared-scope decisions.
  The adoption is an editable local snapshot; no synchronization or requirement
  to check the source library during ordinary work was introduced.

## Verification and limitations

- Inspected tracked/hidden instruction candidates, both existing Markdown
  guides, all projects, shared build configuration, analyzers, package files,
  scripts, CI, public API manifests, representative implementation/tests, and
  relevant Git history. No checked-in agent guide or earlier adoption record
  existed; this is an initial adoption, not a three-way refresh.
- Verified local instruction destinations, required relative links, project
  paths/frameworks, command working directories, CI runner shape, template
  sections, and absence of template placeholders or source-checkout dependencies
  in active guidance. Root guidance does not require reading this record.
- The existing agent configuration has no project-document fallback override
  or repository-local instruction configuration; `AGENTS.md` and an explicit
  read of its local C# reference are sufficient. Supported instruction discovery
  was checked against [official OpenAI documentation](https://learn.chatgpt.com/docs/agent-configuration/agents-md).
  No profile or configuration was modified, and personal-only installation was
  unnecessary after the user selected shared scope.
- Tool discovery found `dotnet` but no `nuget` or `msbuild` on PATH. Installed
  SDKs are 6.0.136, 9.0.315, and 10.0.301. `dotnet --version` from this repository
  fails because no installed SDK satisfies 3.1.400/latestPatch. The local
  `xunit20` runner variable and restored `packages/` directory are absent.
  Commands were verified against configuration; restore/build/test execution
  remains unverified. No tools or SDKs were installed and no pins were changed.
- At initial delivery, changes were guidance-only. Reviewed Markdown, relative
  links, paths, whitespace, source-module mappings, and instruction boundaries;
  no runtime tests were added or run for prose changes. Original tracked files
  were unchanged, the staged diff was empty, and the Git index SHA-256 was
  `7FC29BB5A915B64ACFC6E04A885712A7F9DC612F972BAAD283A3C5C51281DA1E`.
  Only the three destination guidance/record files were added, all unstaged.
- Before the documentation-policy correction, the three guidance files had
  been staged outside the agent's work. Preserve that staged snapshot; leave
  the corrections in `docs/agent-guidance/csharp.md` and this record unstaged.
  The correction's starting Git index SHA-256 is
  `4EB89E15B649A7F016234CBC0347211A91EDA50BE0A9DDC38D6936A34AFF6989`.
  Verified Markdown links, whitespace, required-documentation/inheritance
  wording, and unchanged staging after this prose-only correction. No runtime
  tests or toolchain/configuration changes were needed.

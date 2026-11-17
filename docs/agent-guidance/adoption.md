# Guidance adoption record

Read this maintenance record when asked to adopt or refresh guidance,
including guidance for a new language or technology. It is not required
reading during routine development and is not active agent guidance.

- Source library: `C:\dev\agent-guidance`, remote
  `https://github.com/tunnelvisionlabs/agent-guidance.git`.
- Source revision: `7e057ff583ff07e7117ea3b81e8591dc65ef5175`.
  The source working tree was clean when inspected.
- Refreshed on: 2026-11-17. Initial adoption: 2026-11-15.
- Previous adopted source: `5835d510bc499ceb51a0a6af378c888009cf8b74`,
  available locally for the three-way comparison.
- Destination baseline: `e4f4a0927bd2bcfa155714fba08d9b856db99ce6`;
  initially clean working tree and empty staging area.
- Workflow: current source `skills/adopt-guidance/SKILL.md` and
  `docs/adopting.md`; record structure follows `templates/adoption-record.md`.
- Active destinations: `AGENTS.md`, `docs/agent-guidance/csharp.md`, and
  `docs/agent-guidance/documentation.md`. The root explicitly requires the
  supporting guides for their relevant tasks. This record is separate.

## Refresh comparison

Compared the previous source, current library, and current destination text,
including destination commits `2a6ae34` (initial adoption) and `e4f4a09`
(documentation-policy correction). No repository languages, target frameworks,
CI platform, or planning system changed between adoption and this refresh.

The source changed four files: the adoption procedure, adoption skill, record
template, and XML documentation module. The first three now explicitly require
reconsidering old omissions and simplifications, including unchanged modules,
and preserving decision-relevant requirements, conditions, and exceptions.
They distinguish policy from automated enforcement and agent inference from
an explicit choice or supported local adaptation. The XML module now states
that authoring conventions apply whenever comments are written, independently
of coverage policy. All other modules and the `docpass` skill are unchanged;
the catalog adds no modules or skills in this revision range.

The current preservation checks were applied to all fourteen selected modules
and to earlier omissions. The documentation correction remains authoritative:
disabled diagnostics do not make documentation optional. No new personal rules
or changed personal applicability were found, and no unresolved material
conflict required a new scope decision.

## Selected modules

Source paths below are relative to the current library revision. Team modules
have shared project scope. Both personal modules retain their personal source
audience despite the user's previously chosen shared project adoption.

| Module ID | Source path | Agreed scope and final destination | Adaptations and evidence |
| --- | --- | --- | --- |
| shared.defaults | `guidance/shared/defaults.md` | Shared; `AGENTS.md`, Working conventions and Tooling and verification | Uses existing configuration, actual commands, scoped changes, and risk-appropriate checks. Restores explicit preparation/check ordering without introducing a formatter. |
| shared.documentation | `guidance/shared/documentation.md` | Shared; `AGENTS.md`; `docs/agent-guidance/documentation.md`, Reader needs and structure; C# summary rules | Restores whole-document organization, independent entry points, accurate breadth, dependable standalone statements, proportional detail, and preservation of facts when condensing. |
| shared.documentation-lifecycle | `guidance/shared/documentation-lifecycle.md` | Shared; root Working conventions/GitHub work; documentation guide, Authority and lifecycle | Existing released library: lead with available use. Restores status/evidence distinctions, useful repeated contracts, current-guide handoff, and version-specific retirement. No duplicate roadmap/archive system. |
| shared.api-contracts | `guidance/shared/api-contracts.md` | Shared; documentation guide, Reusable contracts and scripts; `docs/agent-guidance/csharp.md`, Language and library contracts/API documentation | Restores predictable designs during authorized implementation, meaningful fields/results/enums, partial effects, evidenced workarounds, minimal stable repairs, and native PowerShell help. C# contracts retain collection/comparer/builder/enumerator semantics. |
| shared.sensitive-data | `guidance/shared/sensitive-data.md` | Shared; `AGENTS.md`, GitHub work and external actions | Restores repository-local ignored evidence storage, private-reference attribution limits, inspection of the actual sharing package, and retention by purpose. Preserve deliberately tracked development/test keys and intentional outputs. |
| shared.live-system-access | `guidance/shared/live-system-access.md` | Shared; `AGENTS.md`, GitHub work and external actions | Applies to NuGet/GitHub/services. Restores effects-based read-only assessment, no mutation probing, identity/certificate/protocol checks, no silent target/transport/recovery switches, and exact remote evidence. Existing configured local signing remains ordinary build work. |
| strategies.behavior-testing | `guidance/strategies/behavior-testing.md` | Shared; root Tooling and verification; C# guide, Tests and performance evidence | Retains xUnit/BCL comparisons, randomized coverage, throwing enumerables, and deliberate internal tree invariants. Restores faithful boundary fakes, production-path coverage, evidence-based isolation, bounded timing fixtures, useful scenario failures, and no weakened assertions. |
| strategies.incremental-delivery | `guidance/strategies/incremental-delivery.md` | Shared; root Working conventions and GitHub work | Restores independence of unordered work, checks/buildability per step, failure coverage with its consumer, and first-consumer requirements beyond infrastructure alone. Windows validation preserves all library targets; no deployment platform or commit action is authorized. |
| strategies.github-planning | `guidance/strategies/github-planning.md` | Shared; root GitHub work; retained `CONTRIBUTING.md` | Restores appropriate native type selection and exposed-field verification, deliverable-specific titles, investigation evidence, complete metadata preservation, logical children, minimal dependency relations, and readback of changed relationships. Local labels/review conditions remain authoritative. |
| strategies.reproducible-verification | `guidance/strategies/reproducible-verification.md` | Shared; root Tooling and verification | Preserve SDK/C#/NuGet pins, actual commands, all affected targets, Debug/Release, and coverage. Restores preparation/check sequencing, invalidation after edits, format boundaries, integrity/lockfile preservation, and tool/platform reporting. No toolchain migration or new tool installation. |
| languages.csharp | `guidance/languages/csharp.md` | Shared; C# tasks in all four projects; C# guide, Language and library contracts, Resource lifetime and conditional asynchronous work | C# 8.0/framework matrix and configured idioms govern syntax/BCL availability. Restores type/API, failure, text/comparer, disposal, synchronization, and conditional async distinctions; no async infrastructure or host/ORM policy is introduced. |
| languages.dotnet-xml-docs | `guidance/languages/dotnet-xml-docs.md` | Shared; API documentation tasks; C# guide, API documentation | Required documentation remains direct or accurately inherited/included. Restores authoring/tag details, caller-visible access, default/Boolean/output semantics, enums/deprecation, exception timing, and distributed-XML verification beyond inherited IntelliSense. Preserve diagnostic settings and generated-code boundaries. |
| personal.git | `guidance/personal/git.md` | Shared project adoption; root Personal-origin rules shared by this project | Reuses explicit user choice; unchanged module and matching active text. Separate staging/commit authorization, explicit staged paths/diff review, draft-only message requests, issue-closure constraints, PowerShell message handling, and message conventions remain intact. User-level rules and other repositories are untouched. |
| personal.writing | `guidance/personal/writing.md` | Shared project adoption; root Writing and review presentation | Reuses explicit user choice; unchanged module and matching active text. Retains Oxford commas, material tradeoffs/checks/limits, concrete final-diff PR titles/descriptions, complete review drafts, stable alternatives, and the agent's presentation format. |

## Material restorations

The old record's word "condensed" was not treated as evidence that an omitted
requirement was optional. These are rule-level restorations from unchanged
modules as well as the XML clarification from the current source.

| Earlier omission or weakening | Final treatment |
| --- | --- |
| Documentation reduced to leading with the answer, local qualifications, and proportional length | Require reader/task organization of the whole piece, useful reference entry points, accurate applicability, predictable local context, and review of standalone claims as well as the whole document. |
| One primary home could be read as forbidding useful repeated contracts; lifecycle transitions were largely omitted | Permit repetition for distinct reader needs while preserving primary authority; distinguish outcomes/design/status/acceptance, update evidence and versions, and hand current explanations to maintained guides without synchronizing historical records. |
| API rules focused on C# collections and omitted scripts, meaningful data members, workarounds, and repair discipline | Apply caller contracts to reusable PowerShell scripts/functions too, with paths/prerequisites/exits/effects, meaningful options/results/enums, evidenced workaround explanations, and minimal repairs of deficient precedents. |
| C# types and failures lost important choices | Restore immutable value preference, minimal mutation/accessibility, properties versus substantial operations, serialization/default compatibility, static capability information, distinct failure categories, and exception context preservation. |
| Resource and async rules collapsed to disposal, cancellation forwarding, and no blocking | Restore repeated-disposal safety, ownership/shutdown, locks/gates, bounded concurrency, lifetime owners, context semantics, cooperative cancellation/completion, supported disposal patterns, and single-consumption `ValueTask` rules. These remain conditional on real supported work. |
| Text/query guidance omitted successful empty results, comparer/culture distinctions, and case normalization | Restore those decisions while retaining current collection/view/deferred-enumeration contracts; provider-specific ORM guidance remains inapplicable. |
| Tests lacked constraints on new isolation, overrides, timing, and assertion quality | Restore evidence-based isolation, small faithful boundary fakes and real temporary files where appropriate, production-path preservation, bounded controlled waits, useful scenario names/failures, and no weakened checks. Existing tree-invariant exceptions remain deliberate. |
| Incremental delivery omitted independence, per-step buildability/checks, and failure-test sequencing | Restore them explicitly; first-consumer guidance also covers dependencies, runtime choices, modules, and abstractions. Suggested order alone creates no dependency. |
| GitHub guidance mentioned types/relationships without fully retaining selection, verification, and editing obligations | Require appropriate supported native types, a route exposing saved values, specific limitation reporting, preservation/readback of metadata and relationships, and current issue scope with minimal hierarchy/dependency duplication. |
| Verification omitted preparation ordering and some output/tool boundaries | Restore checks after preparation, repetition when invalidated, explicit path scoping, generated/private/cache/excluded-format boundaries, integrity checks, and tool/platform identities. |
| External-action rules omitted effect-based inspection and uncertain-write recovery constraints | Restore no live mutation probing, service identity/certificate/protocol integrity, no silent recovery/target changes, and distinction between accepted requests and durable results. |
| Privacy condensed to secrets, fixtures, ignored evidence, and redaction | Restore local private evidence storage, private-reference identity limits, actual sharing-package inspection, and purpose-based retention without deleting deliberate keys or deliverables. |
| XML authoring conventions were abbreviated independently of the earlier coverage correction | Restore property-access voice, Boolean punctuation, parameter kinds/roles and required-versus-overload defaults, generic semantics, appropriate returns/value tags, callbacks, enums/public fields, deprecation, exception coverage/timing, async-result semantics, and minimal tag ordering/links/examples. |
| Inheritance validation said to inspect distributed XML only "when relevant" | Require checking the distributed XML/generated documentation path whenever relying on inheritance; automatic IntelliSense and warning-free compilation do not establish documentation for external consumers. |

## Selected skills

| Skill | Source path and revision | Destination/use | Decision |
| --- | --- | --- | --- |
| adopt-guidance | `skills/adopt-guidance/SKILL.md` at `7e057ff583ff07e7117ea3b81e8591dc65ef5175` | Invoked from the source for this maintenance task only | Apply current preservation checks and record restored requirements. No copy, installation, or routine source dependency. |

`docpass` was reconsidered independently and is unchanged from the prior
source. Its trigger is a requested documentation-only review of API paths or
members, rather than maintenance of agent instructions. No such recurring
workflow was selected by the user or required by repository policy. Leave it
uninstalled; future selection can add that task workflow without changing the
standing documentation requirements restored here. The earlier "keep the
initial adoption small" rationale is not used to exclude applicable rules.
No skills were copied or installed, and no profile/global configuration changed.

## Retained adaptations and exclusions

| Decision | Supporting choice or repository evidence |
| --- | --- |
| Shared project scope for both personal modules | Explicit user decision recorded in the initial adoption. Reuse it for the unchanged rules; do not infer scope from ownership or apply it to new personal rules. No new personal rule/scope decision arose. |
| Required documentation despite suppressed coverage diagnostics | The user's 2026-11-15 clarification, preserved by `e4f4a09`, says suppressions accommodate compiler limitations around `inheritdoc`. Requirements are not fully enforced automatically. Keep diagnostics unchanged, verify contracts directly/inherited, and report unrelated gaps without a wholesale API rewrite. |
| Configured style and compatibility over generic syntax/style suggestions | `.editorconfig`, `stylecop.json`, project-selected rulesets, C# 8.0 in `Directory.Build.props`, SDK 3.1.400/latestPatch in `global.json`, and all four project manifests. Historical selections `dcc66a0` and `5478a05` remain applicable. No new formatter, modern syntax, SDK, framework, source, or package upgrade. |
| Current nullable context and public API baselines | `Directory.Build.props`, RS0041 suppression, and both libraries' Shipped/Unshipped files. History `09cdd6e`, `b0f7bf6`, `fa6f986`, and `9c62764` explains the migration; current sources have no `#nullable disable`. Preserve enabled annotations and released baselines; no diagnostic-policy change or baseline promotion. |
| Deliberate internal tree assertions alongside public behavior tests | Existing `Validate(ValidationRules.RequirePacked)` and structural-sharing assertions, plus immutable-test history `bc9c25f`/`d854076`. They protect real packing/resource behavior, not incidental snapshots. Preserve shared `Generator` and `EverythingThrowsEnumerable*` helpers. |
| Actual CI/manifests rather than treating legacy helpers as verified commands | `appveyor.yml` selects Windows/VS2019, Debug/Release, x86 xUnit/OpenCover, and coverage settings. Legacy `build/keys.ps1` lists obsolete netstandard targets; `build/build.ps1` has old MSBuild discovery and moving NuGet download; coverage helper expects absent runner/report packages. History `c57f306`/`e22216b` does not establish repairs. Keep limitations and do not bypass checks or repair scripts during this prose task. |
| Configured local signing versus release signing/publication | Library project signing properties, `build/keys/`, `build/build.ps1`, and `build/push.ps1`. Deliberate development/test keys and local signing are existing build assets/behavior; release signing, key changes, and publication retain explicit authorization. No blanket key/output removal. |
| Local GitHub labels and review conditions | `CONTRIBUTING.md` remains the detailed authority for open discussion, labels, and question/problem/suggestion semantics. Native issue types and relationships are separate and conditional on authorized issue work and server support. No live GitHub state was read or written for this refresh. |
| No pre-MVP overview, duplicate roadmap, or new archive system | README release links, existing packages/public surface, `version.json`, GitHub planning, and Git history describe an existing library. Apply post-MVP/current-use lifecycle rules; pre-MVP gap/vision framing does not fit. |
| Async rules retained conditionally; no host/provider infrastructure | No async API or `IQueryable` provider usage in current libraries. Restored async rules govern a future real consumer on supported targets; ASP.NET/UI/Unity/ORM specifics and unsupported APIs are excluded by actual project scope. |
| No unrelated platform/manufacturing modules or test-launch recovery | Catalog conditions for TypeScript, C/ESP-IDF, Home Assistant, feature-organized UI, Solid/styling, media, and manufactured models do not match this collection library. Windows recovery requires an actual Application Control rejection of a test executable built in current work; no such event occurred. Recognition training/evaluation and random key/token tests likewise have no matching behavior here. |

## Verification and limitations

- Reviewed the current adoption skill, procedure, catalog, templates, all selected
  modules, both candidate skills, XML examples, and potentially relevant strategy
  conditions. Compared source revisions and destination guidance/history; the
  previous source was available, so no two-way fallback was needed.
- Rechecked repository instructions, contribution policy, all project targets,
  shared build configuration, analyzer settings, CI/NuGet configuration, scripts,
  ignore rules, API baselines, test helpers/invariant coverage, and release
  overview. Existing authorities remain unchanged, including mechanical style,
  public API manifests, labels, and review/acceptance conditions.
- Reviewed the final rule mappings and restored conditions/exceptions against the
  source. Verified local Markdown links, paths, command prerequisites/working
  directories and runner shape, whitespace, and absence of template placeholders.
  Active guidance needs neither the source checkout nor this maintenance record.
- No builds, runtime tests, benchmarks, packaging, publication, or live API checks
  were run for these prose-only changes. Build/test execution remains unverified;
  command review against checked-in configuration does not establish execution.
  Historical toolchain limitations from the initial adoption were not treated as
  a current machine inventory. No tools were installed or pins/settings changed.
- Modified `AGENTS.md`, `docs/agent-guidance/csharp.md`, and this record; added
  `docs/agent-guidance/documentation.md`. All changes remain unstaged. The staged
  diff remains empty and the Git index SHA-256 remains
  `F53075C6F18C5AFFEC6F2230FEC0FDE4E8DD840F94F0186ED1400F5B212F01C4`.
  Edits are limited to this repository; the source library was read only.

# Documentation and script contracts

Read this file when changing reusable PowerShell scripts/functions or writing
or reviewing documentation, API explanations, script help, or review material.
It supplements the root instructions; C# XML comments also follow
[the C# and API guidance](csharp.md).

## Reader needs and structure

- Identify readers and the decisions or tasks bringing them to the material.
  Supply necessary context without assuming access to the original discussion.
  Organize the whole piece around those needs; individually relevant paragraphs
  can still make it wander. Give distinct reference tasks useful entry points.
- Lead with purpose, scope, and the useful answer before mechanics and rationale.
  Describe applicability without promising unsupported uses or excluding
  supported ones through an overly narrow introduction.
- Keep opening statements dependable when read independently. Put material
  qualifications beside the claims they change and operation-specific
  constraints beside the operation. Review the whole piece and independently
  encountered statements for the conclusions a reasonable reader will draw.
- Expect readers to enter, leave, or skip at different points. Use predictable
  organization and enough local context instead of recurring skip instructions.
  Scale detail to the audience, importance, and complexity; accuracy alone does
  not justify disproportionate detail. Label comparisons, units, and
  relationships directly, using tables or examples when they save effort.
  Preserve necessary facts and limits when shortening or restructuring.

## Authority and lifecycle

- Keep code/public contracts, current usage guides, future GitHub scope, and
  historical evidence in their primary homes as described in the root guide.
  Identify branch/release and temporal context separately from container state:
  an open issue can report a current defect, and a closed PR can record a
  rejected proposal.
- Permit summaries, links, and repeated contracts for independent reader needs.
  Identify the primary source and weigh reader benefit against upkeep cost;
  avoid a second full account of scope or progress needing synchronization.
- Lead adoption of this existing library with available capabilities and use.
  Keep future ambitions accessible without making plans dominate current use.
  Distinguish required outcomes, preferred representations, proposed/selected
  designs, observations, and accepted readiness. A local check or implemented
  component does not establish packaging, publication, or broader acceptance.
- Preserve accurate purpose and semantics as work progresses. Update status,
  applicable versions, evidence, references, and actual contract changes;
  status edits cannot substitute for implementation or acceptance evidence.
  Let current public contracts/guides become authoritative for callers while
  completed work retains historical requirements and acceptance evidence.
  Historical records need not track subsequent changes to the current guide.
- Remove obsolete instructions from the affected version's active guide.
  Retain history there only for current migration needs, breaking changes,
  operative rationale, or limitations. Git history preserves earlier accounts
  without a new branch-tip archive or broad past-tense rewrite. At transitions,
  identify the sources for intended scope, current use, and historical rationale,
  then review what remains, changes, or leaves active documentation.

## Reusable contracts and scripts

- Document reusable APIs and meaningful shared members within new/changed or
  requested work so callers need not read implementation. Favor predictable
  conventions during authorized design work; documentation work does not
  authorize redesign. Use sound local precedents and idiomatic documentation
  for new kinds of items, preserve accurate wording, and repair deficiencies
  with stable, minimal edits rather than reflowing accurate neighbors.
- Keep related descriptions recognizable and corresponding parts comparable.
  Repeated shared wording is useful when contracts match; unnecessary
  paraphrases can imply differences. Put consequential differences where
  readers form expectations, including when skimming. Keep authoritative caller
  contracts on public declarations and rationale by the implementation.
- Explain meaningful inputs, units, formats, ranges, preconditions, defaults,
  null/empty/sentinel cases, output on success and failure, partial effects,
  exceptions, fallback, and best-effort behavior. Name the parameter, field,
  option, or callback argument when it avoids guesswork. Document meaningful
  fields, enum values, options, and result members by how they affect behavior.
- Explain side effects, environmental dependence, ownership, lifetime,
  initialization order, execution context, blocking, and cancellation where
  material. Separate accepting a request from confirmed output. State actual
  preconditions without inventing validation, recovery, or thread safety. Use
  a short example when it prevents misuse. For workarounds, state the affected
  version, failure avoided, and supporting evidence. Comments do not enforce
  behavior or replace tests.
- Apply these rules to PowerShell scripts/functions using comment-based help
  where appropriate. Document script paths, working directories, prerequisites,
  exit/exception behavior, and file, subprocess, and network effects needed for
  correct use. Preserve language-native conventions without adding a new
  documentation tool or transplanting another language's tags.

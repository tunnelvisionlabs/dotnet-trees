# C# and API guidance

Read this file when changing C# code or reviewing XML API documentation in any
of the four projects. It supplements the root repository instructions. For
documentation work, also read [the documentation guidance](documentation.md).

## Language and library contracts

- Use the C# version set in `Directory.Build.props` and APIs supported on every
  affected target. Follow `.editorconfig`, `stylecop.json`, and the project
  ruleset for style. Preserve namespace/partial-file organization, metadata
  filenames such as ``TreeList`1.cs``, license headers, and configured encoding.
  Do not introduce records, `init`, file-scoped namespaces, collection
  expressions, newer guard APIs, or framework upgrades as incidental cleanup.
  Use supported features when they clarify intent without rewriting working
  neighbors merely to use newer syntax. Where configuration is silent, follow
  nearby idiomatic C# and recognizable .NET naming; do not select `latest` or
  preview language versions.
- Nullable reference types are enabled in `Directory.Build.props`. Keep
  annotations accurate and use initialization, flow checks, and supported
  attributes to resolve warnings. Preserve intentional analyzer settings,
  including RS0041's suppression. Use narrow suppressions or `!` only for an
  invariant the compiler cannot establish, explaining nonobvious reasons.
  An annotation does not validate a runtime argument.
- Check source, binary, and behavioral compatibility before exposing or
  changing an API, including overload resolution, parameter names, defaults,
  equality, serialization where applicable, and exception behavior. Optional
  defaults can be embedded in compiled callers. Keep the affected project's
  `PublicAPI.Unshipped.txt` consistent with intentional API/annotation changes.
  Preserve `PublicAPI.Shipped.txt` as the released baseline; do not move entries
  into it as part of ordinary development.
- Choose reference types for identity/shared lifetime and small value types
  for appropriate copying semantics; prefer immutable values and
  `readonly struct` where appropriate. Account for copying, boxing, and
  zero-initialized `default` values, which bypass constructor invariants.
  Equal values must have equal hash codes; equality-relevant state used in keys
  must remain stable.
  Limit mutation and accessibility to the contract. `readonly` and get-only
  properties do not establish deep immutability of referenced objects. Prefer
  properties for state-like access and methods for substantial work, I/O, or
  observable actions while preserving established API conventions.
- Preserve corresponding BCL and immutable-collection semantics where this
  library follows them. Check comparers, duplicate handling, range/empty cases,
  mutation, builder/snapshot ownership, structural sharing, and enumerator
  invalidation. Match actual exceptions and parameter names; do not invent
  validation, ordering, thread safety, or recovery.
- Use generic constraints for known capabilities, `Try*` patterns for ordinary
  unsuccessful lookups, and standard exceptions for actual contract violations.
  Use `object`, casts, reflection, or `dynamic` for actual runtime discovery or
  interop needs instead of discarding useful static information. Validate
  public/untrusted inputs according to the contract before avoidable side
  effects. Keep absence, invalid input, cancellation, and operational failure
  distinct instead of mapping all failures to null, false, or an empty result.
  Catch where recovery or meaningful boundary translation is possible; avoid
  broad catches that continue in invalid state. Preserve exception stacks with
  `throw;` and retain the original as the inner exception when adding context.
- Choose collection interfaces for the required capabilities. Read-only access
  does not imply an immutable snapshot. Account for deferred execution,
  repeated enumeration, exceptions during enumeration, and source lifetimes.
  Materialize deliberately. Use LINQ or loops according to clarity and measured
  costs. Return empty collections for successful empty results unless the
  contract distinguishes absence with null. Use intended comparers explicitly:
  normally ordinal for symbolic values and linguistic for human text, with
  case sensitivity set by contract. Do not normalize case merely to compare.
  Use the specified format/culture for exchanged or persisted data, commonly
  invariant culture, and the intended culture for user-facing parsing and
  formatting. Invariant comparison does not substitute for ordinal comparison.

## Resource lifetime and conditional asynchronous work

- Dispose owned resources, including enumerators, deterministically with
  `using` or supported asynchronous disposal, scoped to actual use. Do not
  dispose borrowed or container-owned resources without ownership transfer.
  Implement `IDisposable` or supported `IAsyncDisposable` with the appropriate
  sealed/inheritable pattern when owning resources requiring cleanup, make
  repeated disposal harmless, and prefer `SafeHandle` for unmanaged handles.
  Do not add finalizers for managed cleanup.
  Release owned subscriptions, registrations, timers, and background work with
  their owner; prevent callbacks from using disposed dependencies.
- Coordinate shared mutable invariants explicitly. Use dedicated private lock
  objects for synchronous critical sections and appropriate asynchronous gates
  when waits cross `await`. Keep critical sections short and release gates in
  `finally`. Concurrent collections do not make compound operations or element
  mutations atomic. Require evidence and lifetime reasoning for pooling, spans,
  unsafe code, or custom synchronization; use benchmarks for performance claims.
- The following async rules apply only if such work is introduced within the
  requested scope and supported targets. Add infrastructure with a real
  consumer. Await asynchronous I/O without manufacturing it with `Task.Run`;
  offload CPU work only for an actual responsiveness/parallelism need with
  scheduling and throughput considered. Prefer `Task`/`Task<T>` and `Async`
  names unless a framework/interface contract dictates otherwise. Use
  `async void` only for event handlers requiring void; keep their other work
  task-returning.
- Keep asynchronous call paths asynchronous. Avoid `.Result`, `.Wait()`, and
  `.GetAwaiter().GetResult()` on incomplete work. A required synchronous bridge
  needs understood blocking/reentrancy behavior; `Task.Run` is no general
  deadlock fix. Await tasks or assign a lifetime owner observing failures and
  coordinating shutdown; discarding a task is not ownership. Bound concurrency
  by resource limits rather than starting a task for every input.
- Preserve required callback/application context and follow `UseConfigureAwait`
  for context-independent library code. `ConfigureAwait(false)` does not promise
  a thread switch or thread safety. Support and forward `CancellationToken`
  where cancellation is meaningful, including long loops; replacing it with
  `None` needs a deliberate lifetime/consistency reason. Report cooperative
  cancellation with the appropriate token, normally through
  `OperationCanceledException`, separately from success and operational failure.
- Cancellation requests do not prove completion or rollback. Complete cleanup
  and coordinate outstanding work before disposing its resources; await work
  using a locally owned resource before leaving its `using` scope. Use
  `ValueTask` only for a contract or measured performance need. Consume each
  instance once, converting once to `Task` for repeated use or task composition.

## Tests and performance evidence

- Add regression coverage with behavior changes in the existing xUnit 2.4.1
  project. Exercise public collections and implemented interfaces, comparing
  with `List<T>`, sets, dictionaries, or immutable BCL counterparts where their
  contracts match. Derive expected results independently of production code.
- Cover meaningful empty/range boundaries, invalid arguments, comparer/hash
  collisions, mutation/enumerator invalidation, and immutable builder/snapshot
  behavior as applicable. Preserve shared test helpers and faithful throwing
  enumerables rather than duplicating infrastructure or bypassing production.
  Keep production logic in the path. Use small shared fakes at true external
  boundaries, preserving relevant failures, ordering, ownership, cancellation,
  and completion; use real temporary files for file behavior when practical.
  Scenario-specific overrides need an essential case unavailable through normal
  inputs or a shared fake; focused mocks may guard operations that must not occur.
- Retain deliberate internal `Validate(ValidationRules...)`, packing, and
  structural-sharing assertions. They protect tree invariants and resource
  behavior beyond public sequence equality; explain new internal assertions
  by the invariant or performance guarantee they protect. Avoid incidental
  implementation details, incidental ordering, whole-output snapshots, or
  arbitrary object counts unless they protect an explicit contract or invariant.
- Keep randomized boundary coverage useful and failures reproducible, using
  the existing `Generator`/seed conventions where applicable. Do not replace
  it with timing sleeps or unverified hand-picked results. Preserve test-owned
  resource cleanup and keep tests independent of private configuration/services.
  Use explicit clocks, events, and controlled fixtures for timing; bound waits
  while preserving production timing relationships. Add isolation for observed
  failures, measured cost, uncontrolled state, or concrete predicted risk,
  rather than convenience or a generic fear of integrated tests. Name new
  scenarios by condition and expected outcome, explain subtle caller risks,
  and make assertion failures useful. Do not weaken assertions or security
  checks to obtain a pass.
- A BenchmarkDotNet result establishes performance only for the measured
  target/configuration/scenario. It does not replace functional regression
  coverage or establish improvements on all supported targets.

## API documentation

- XML documentation is required for public and protected APIs and meaningful
  shared members. Supply it directly with `///` comments or through accurate
  `<inheritdoc/>` or existing include mechanisms. Ensure new and changed
  contracts have complete documentation; keep documentation repairs within the
  requested scope and report other gaps without an unrelated repository-wide
  rewrite.
  Include requested internal members and respect generated-code boundaries.
  Authoring conventions apply whenever XML comments are written, independently
  of automated coverage checks.
- Suppressed missing-documentation and parameter diagnostics accommodate the
  compiler's limited understanding of inherited documentation. They do not make
  documentation optional. Preserve the diagnostic configuration and review both
  direct and inherited contracts; a warning-free build does not prove coverage.
- Inspect declarations, implementation, tests, and analogous overloads. Use
  sound local/BCL terminology for equivalent contracts; make consequential
  differences easy to compare. Put caller contracts on public declarations or
  interfaces, and implementation rationale beside the implementation.
- Use `///` XML comments. Give `<summary>` a short, independently useful,
  present-tense, third-person description: "Represents...", "Initializes a new
  instance of...", "Copies...", "Asynchronously...", "Gets...", "Gets or sets...",
  "Gets a value indicating whether...", or "Occurs when..." as appropriate.
  Describe property access available to callers, not a less accessible setter.
  Avoid "This method/property" openings. Keep material limitations with the
  claim; IntelliSense may omit remarks. Use remarks for additional caller or
  implementer context, keeping implementation rationale beside implementation.
  End prose sentences and conventional noun phrases with a period. Describe
  Boolean cases explicitly, normally `<see langword="true"/> if ...; otherwise,
  <see langword="false"/>.`
- Explain meaningful accepted inputs, ranges, null/empty/sentinel values,
  return and failure behavior, comparer semantics, side effects, ownership,
  lifetime, mutation, enumeration timing, and thread-safety limits. Document
  actual behavior, not an assumed or preferred design. A documentation pass
  does not authorize changing signatures or runtime behavior.
  Describe meaningful enum values, public fields, option/result members, and
  value semantics beyond repeating their types. Align deprecation/migration
  guidance with `[Obsolete]` and supported tooling; do not invent a standard
  XML `<deprecated>` tag. State evidenced workarounds with affected versions,
  the failure avoided, and a supporting reference.
- Cover declared parameters with `<param>` in declaration order and generics
  with `<typeparam>`, directly or through accurate inheritance. Include extension
  receivers, constructor/delegate parameters, and indexer arguments even if
  names seem obvious. Explain roles, semantic requirements beyond generic
  constraints, valid values, units, defaults, and sentinel cases. A required
  parameter has no omitted default merely because an overload supplies one.
  Name individual callback arguments and explain invocation timing. Explain
  `ref` inputs/changes and `Try*`/`out` assignments on success and ordinary
  failure, relating outputs to the Boolean result. Use `<returns>` for
  value-returning methods/delegates, omitting it for constructors and void.
  Use `<value>`, rather than `<returns>`, for property/indexer semantics when
  useful; do not add redundant tags to fill a template.
- Use `<exception cref="...">` for intentional caller-visible failure conditions,
  including relevant argument, state, disposal, unsupported-operation, and
  stable dependency failures callers need to understand. State actual
  conditions, grouping alternatives clearly with paragraphs or lists. Do not
  enumerate every transitive runtime failure or internal defect. Verify and
  distinguish invocation from enumeration or await-time failures; iterator and
  async argument checks can be deferred.
- If documenting asynchronous work, describe the represented operation and
  what successful completion establishes, plus meaningful result alternatives
  for generic awaitables. Name the actual awaitable without implying synchronous
  `Result` access. State what the token cancels, how cancellation is observed,
  and material partial effects or cleanup obligations. Keep cancellation,
  timeout results, and operational failures distinct; promise no rollback,
  immediate completion, thread switch, or continuation context without a contract.
  Explain material callback/event context, synchronous invocation, concurrency,
  ordering, and reentrancy. Scope thread safety to supported operations and
  disposal interactions. Deferred sequences/live views are not snapshots;
  explain resource ownership, enumeration timing, and repeatability.
- Use `<paramref>`, `<typeparamref>`, `<see cref="..."/>`, `<see langword="..."/>`,
  `<c>`, `<para>`, `<list>`, and focused `<example><code>` blocks appropriately.
  Escape XML-sensitive text and disambiguate symbol references; Markdown
  backticks/links are not XML formatting. Preserve sound local tag order; absent
  a precedent, use summary, remarks, type parameters, parameters, returns/value,
  exceptions, example, and see-also, omitting inapplicable tags.
  Use supported external-link syntax, commonly `<see href="...">text</see>`,
  and generic braces in `cref` references where needed. Do not reorder sound
  comments solely for the fallback order. Examples should prevent misuse with
  clear prerequisites/ownership and supported APIs; add see-also links for useful
  entry points rather than filling empty sections.
- Use `<inheritdoc/>`, an explicit `cref`, or existing includes for matching
  base/interface contracts when the documentation toolchain resolves them.
  Add member-specific behavior and changed conditions locally; do not carry
  synchronous timing/return descriptions onto different asynchronous contracts.
  Verify the distributed XML and generated documentation
  path when relying on inheritance. Automatic inherited IntelliSense does not
  prove external consumers receive expanded documentation; compiler warnings
  cannot establish completeness either. Custom tags such as `<threadsafety>`
  or `<note>` need renderer support; ordinary remarks can carry the same contract.
  Check links, custom tags, or layout-dependent changes with the relevant renderer.
  Existing XML compilation/analyzers check syntax and references, not semantic
  accuracy.
  Report contract mismatches separately instead of fixing behavior during a
  documentation-only pass.
  Verify parameter/type-parameter names, conditions, references, optional
  defaults, and target-specific behavior against the declarations and tests.

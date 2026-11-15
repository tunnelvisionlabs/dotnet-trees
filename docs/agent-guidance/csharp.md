# C# and API guidance

Read this file when changing C# code or reviewing XML API documentation in any
of the four projects. It supplements the root repository instructions.

## Language and library contracts

- Use C# 8.0 and APIs supported on every affected target. Follow the actual
  `.editorconfig`, `stylecop.json`, and project ruleset instead of importing
  style preferences. Preserve namespace/partial-file organization, metadata
  filenames such as ``TreeList`1.cs``, license headers, and configured encoding.
  Do not introduce records, `init`, file-scoped namespaces, collection
  expressions, newer guard APIs, or framework upgrades as incidental cleanup.
- Nullable reference types are enabled in `Directory.Build.props`. Keep
  annotations accurate and use initialization, flow checks, and supported
  attributes to resolve warnings. Preserve intentional analyzer settings,
  including RS0041's suppression. Use narrow suppressions or `!` only for an
  invariant the compiler cannot establish, explaining nonobvious reasons.
  An annotation does not validate a runtime argument.
- Check source, binary, and behavioral compatibility before exposing or
  changing an API, including overload resolution, parameter names, defaults,
  equality, and exception behavior. Keep the affected project's
  `PublicAPI.Unshipped.txt` consistent with intentional API/annotation changes.
  Preserve `PublicAPI.Shipped.txt` as the released baseline; do not move entries
  into it as part of ordinary development.
- Choose reference types for identity/shared lifetime and small value types
  for appropriate copying semantics. Account for boxing and zero-initialized
  `default` values. Keep equality and hashing consistent; state used in keys
  must remain stable. `readonly` does not establish deep immutability.
- Preserve corresponding BCL and immutable-collection semantics where this
  library follows them. Check comparers, duplicate handling, range/empty cases,
  mutation, builder/snapshot ownership, structural sharing, and enumerator
  invalidation. Match actual exceptions and parameter names; do not invent
  validation, ordering, thread safety, or recovery.
- Use generic constraints for known capabilities, `Try*` patterns for ordinary
  unsuccessful lookups, and standard exceptions for actual contract violations.
  Validate before avoidable side effects. Catch where recovery or meaningful
  boundary translation is possible; preserve exception stacks with `throw;`.
- Choose collection interfaces for the required capabilities. Read-only access
  does not imply an immutable snapshot. Account for deferred execution,
  repeated enumeration, exceptions during enumeration, and source lifetimes.
  Materialize deliberately. Use LINQ or loops according to clarity and measured
  costs; use the intended comparer, string comparison, and culture explicitly.
- Dispose owned resources, including enumerators, deterministically; do not
  dispose borrowed resources. Coordinate shared mutable invariants explicitly;
  concurrent collections do not make compound operations atomic. Require
  evidence and lifetime reasoning for pooling, spans, unsafe code, or custom
  synchronization, and use existing benchmarks for performance claims.
- If asynchronous work is introduced within the requested scope and supported
  targets, await I/O, use `Task`/`Task<T>` and conventional `Async` names, and
  avoid blocking waits, manufactured `Task.Run` I/O, or unowned tasks. Forward
  cancellation and distinguish it from failure/success; cleanup must outlive
  outstanding work. Follow the existing `UseConfigureAwait` analyzer policy
  for context-independent library code. Add no async infrastructure without
  a real consumer.

## Tests and performance evidence

- Add regression coverage with behavior changes in the existing xUnit 2.4.1
  project. Exercise public collections and implemented interfaces, comparing
  with `List<T>`, sets, dictionaries, or immutable BCL counterparts where their
  contracts match. Derive expected results independently of production code.
- Cover meaningful empty/range boundaries, invalid arguments, comparer/hash
  collisions, mutation/enumerator invalidation, and immutable builder/snapshot
  behavior as applicable. Preserve shared test helpers and faithful throwing
  enumerables rather than duplicating infrastructure or bypassing production.
- Retain deliberate internal `Validate(ValidationRules...)`, packing, and
  structural-sharing assertions. They protect tree invariants and resource
  behavior beyond public sequence equality; explain new internal assertions
  by the invariant or performance guarantee they protect. Avoid incidental
  implementation snapshots or arbitrary object counts without that reason.
- Keep randomized boundary coverage useful and failures reproducible, using
  the existing `Generator`/seed conventions where applicable. Do not replace
  it with timing sleeps or unverified hand-picked results. Preserve test-owned
  resource cleanup and keep tests independent of private configuration/services.
- A BenchmarkDotNet result establishes performance only for the measured
  target/configuration/scenario. It does not replace functional regression
  coverage or establish improvements on all supported targets.

## API documentation

- Apply documentation improvements to new/touched contracts and requested
  documentation work. Missing-comment diagnostics CS1573/CS1591 and StyleCop
  coverage rules are deliberately relaxed; do not require blanket coverage,
  enable stricter diagnostics, or rewrite undocumented neighbors incidentally.
- Inspect declarations, implementation, tests, and analogous overloads. Use
  sound local/BCL terminology for equivalent contracts; make consequential
  differences easy to compare. Put caller contracts on public declarations or
  interfaces, and implementation rationale beside the implementation.
- Use `///` XML comments. Give `<summary>` a short, independently useful,
  present-tense description: "Represents...", "Initializes...", "Copies...",
  "Gets...", or "Gets a value indicating whether..." as appropriate. Keep
  material limitations with the claim; IntelliSense may omit remarks.
- Explain meaningful accepted inputs, ranges, null/empty/sentinel values,
  return and failure behavior, comparer semantics, side effects, ownership,
  lifetime, mutation, enumeration timing, and thread-safety limits. Document
  actual behavior, not an assumed or preferred design. A documentation pass
  does not authorize changing signatures or runtime behavior.
- For a documented contract, cover declared parameters with `<param>` in
  declaration order and generics with `<typeparam>`. Explain callback arguments
  and `ref` effects; for `Try*`/`out`, describe output on both success and ordinary
  failure. Use `<returns>` for value-returning methods/delegates, and `<value>`
  for property/indexer semantics when useful. Omit boilerplate and empty tags.
- Use `<exception cref="...">` for intentional caller-visible failure conditions,
  grouping alternatives clearly. Distinguish invocation from enumeration or
  await-time failures where relevant. Do not imply cancellation guarantees
  rollback, immediate completion, or a particular thread/context.
- Use `<paramref>`, `<typeparamref>`, `<see cref="..."/>`, `<see langword="..."/>`,
  `<c>`, `<para>`, `<list>`, and focused `<example><code>` blocks appropriately.
  Escape XML-sensitive text and disambiguate symbol references; Markdown
  backticks/links are not XML formatting. Preserve sound local tag order; absent
  a precedent, use summary, remarks, type parameters, parameters, returns/value,
  exceptions, example, and see-also, omitting inapplicable tags.
- Use `<inheritdoc/>` or includes only when contracts match and the distributed
  XML/toolchain actually resolves them. Check rendered/distributed output for
  inheritance, links, custom tags, or layout-dependent changes. Existing XML
  compilation/analyzers check syntax and references, not semantic accuracy.
  Report contract mismatches separately instead of fixing behavior during a
  documentation-only pass.

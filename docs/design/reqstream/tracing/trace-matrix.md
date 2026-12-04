### TraceMatrix

![Tracing Structure](TracingView.svg)

#### Purpose

`TraceMatrix` maps test execution results to requirements and calculates requirement-coverage
metrics. It consumes an already-validated `Requirements` tree and a list of test-result file
paths, then provides lookup and satisfaction-analysis methods used by `Program` to generate
reports and enforce coverage.

#### Data Model

**`TestMetrics`**: Immutable record aggregating pass/fail counts for a single named test.

- `Passes` (`int`) — total passing executions.
- `Fails` (`int`) — total failing executions.
- `Executed` (`int`) — computed: `Passes + Fails`.
- `AllPassed` (`bool`) — computed: `Fails == 0 && Executed > 0`.

**`TestExecution`**: Immutable record holding results for one qualified test name from one result file.

- `FileBaseName` (`string`) — base name (no extension) of the result file; used for
  source-specific matching.
- `Name` (`string`) — the test name as recorded in the result (the public contract is unchanged;
  the qualified name used for matching is held separately, see `_testExecutions` below).
- `Metrics` (`TestMetrics`) — aggregated pass/fail counts for this test in this file.

**`_testExecutions`**: `Dictionary<string, List<QualifiedExecution>>` — maps the last segment of
each qualified test name to the executions ending with it. `QualifiedExecution` is a private
record pairing the qualified name's segments (`string[]`, built from the result's class name and
test name) with its `TestExecution`; the segments are never stored on the public `TestExecution`.

**`_requirements`**: `Requirements` — the validated requirement tree; held for iteration in
analysis methods.

#### Key Methods

**TraceMatrix(requirements, testResultFiles)**: Constructor that stores the `Requirements` tree
and calls `ProcessTestResultFile` for each path to populate `_testExecutions`.

- *Parameters*: `Requirements requirements`; `params string[] testResultFiles` — using `params`
  allows callers to pass zero or more file paths directly without constructing a collection,
  improving usability at call sites.
- *Preconditions*: `requirements` is a validated, acyclic tree.
- *Postconditions*: `_testExecutions` is fully populated and read-only after construction.

**GetAllTestResults()**: Returns a filtered dictionary of test metrics for all tests referenced
by requirements in the `Requirements` tree that have been executed at least once.

- *Parameters*: None.
- *Returns*: `IReadOnlyDictionary<string, TestMetrics>` — keys are test names (plain or
  `filepart@testname` form) as they appear in requirements; values are aggregated
  `TestMetrics`. Only tests with `Executed > 0` are included; tests referenced in
  requirements but absent from all loaded TRX/JUnit files are silently omitted.
- *Preconditions*: None.
- *Postconditions*: None (read-only).

**GetTestResult(testName)**: Returns aggregated `TestMetrics` for a named test.

- *Parameters*: `string testName` — a test name at any specificity (see *Test name matching*
  below), optionally prefixed by `filepart@`.
- *Returns*: `TestMetrics` — metrics aggregated over every matching execution in every class and
  file (returns `TestMetrics(0, 0)` if nothing matches).
- *Preconditions*: None.
- *Postconditions*: None (read-only).

When `testName` contains `'@'` (not at position 0 or end), the part before the **first** `'@'` is
matched case-insensitively against each `TestExecution.FileBaseName` for source-specific
filtering, and the rest is the test name. The split is at the first `'@'` even when a later one sits
inside an argument list: `Method("a@b")` is read as source `Method("a` and name `b")`. A leading
`'@'` is not a separator, so `@Method("a@b")` is read as a plain name that matches nothing. No form
selects all sources for a name containing `'@'`; such a link needs a `source@` prefix whose text is
contained in every result file name. The source filter is applied
after, and independently of, the name match.

**Test name matching** (used by `GetTestResult`): A requirement may name a test at any
specificity: `Method`, `Class.Method`, `Class::Method`,
`Namespace.Class.Method`, `Namespace::Class::Method`, or any depth with mixed separators. The
rules are:

1. **Segments.** A class or test name is split into segments on `.` and `::`, which are one
   separator. Only the part before the first `(` or `[` is split; the rest (a parameter list such
   as `Name(1,"a.b")`, or a label such as pytest `name[a.b]`) is appended unchanged to the final
   segment, so dots inside arguments never create segments. Empty segments are kept, so a name
   splits identically as a link and as a result name.
2. **Qualified name.** The qualified name of a result is its `ClassName` segments followed by its
   `Name` segments, where the leading `Name` segments that repeat the trailing `ClassName` segments
   are counted once. `Name` keeps at least one segment of its own, so a `Name` equal to the class
   path overlaps nothing. This covers native C++ (class `MyNs.MyClass`, name
   `MyNs::MyClass::MyMethod`), JUnit producers that write a fully qualified name, and producers that
   write only part of the class path (class `Ns.Class`, name `Class.Method`, giving `Ns.Class.Method`,
   so the fully qualified link matches; a link that repeats the segments, `Ns.Class.Class.Method`,
   does not). An empty class name (TRX without `className`, JUnit `DefaultSuite`) gives just the
   name. Class names with other characters (for example GoogleTest `Inst/CartTest`) are one segment.
3. **Suffix rule.** A link matches a result when its segments equal the *last* segments of the
   qualified name: contiguous, whole segments, compared with an ordinal (case-sensitive) comparison. `Class.Method`
   does not match `MyClass.Method`, and `Namespace.Method` does not match a test whose class sits
   between them.
4. **Aggregation.** Passing and failing executions are counted per qualified name and file
   (non-executed outcomes are skipped, as before). A link that matches several qualified names, in
   several classes or files, aggregates all of them; every executed match must pass for the link
   to pass. No ambiguity warning is raised.
5. **Parameterized results.** The result's own `Name` is the only source of arguments. xUnit TRX
   files report the bare method name for every theory row, so the bare name aggregates all rows.
   NUnit and MSTest TRX files and the .NET JUnit logger put the arguments into the name, so only a
   link that spells the arguments (for example `Cart_Param_Works(1)`) matches, and the bare name
   does not; prefix matching of arguments is not supported. A class and namespace may be added in
   front in all cases.
6. **Recorded names.** Because the qualified name always ends with the segments of the result's
   `Name`, a link identical to the `Name` matches that result. A link can additionally match
   more-qualified results (a bare `MyMethod` also matches `MyNs::MyClass::MyMethod`), so it
   aggregates every execution it matches, and a failing execution among them fails the link.
7. **Lookup.** At load, executions are indexed by the last segment of the qualified name; a lookup
   splits the link, reads the candidates for its last segment and keeps those whose segments end
   with the link's segments.

`GetAllTestResults`, `Export` and the satisfaction logic keep using the link text as written in the
requirement.

**CalculateSatisfiedRequirements(filterTags)**: Iterates every requirement and returns a
`(satisfied, total)` tuple.

- *Parameters*: `HashSet<string>? filterTags` — optional tag filter.
- *Returns*: `(int satisfied, int total)`.
- *Preconditions*: None.
- *Postconditions*: None (read-only).

**GetUnsatisfiedRequirements(filterTags)**: Returns a list of requirement IDs not satisfied.

- *Parameters*: `HashSet<string>? filterTags` — optional tag filter.
- *Returns*: `List<string>` — unsatisfied requirement IDs.
- *Preconditions*: None.
- *Postconditions*: None (read-only).

**Export(filePath, depth, filterTags)** / **Export(filePath, depth, filterTags, includeTitles)**:
Writes the trace matrix to a Markdown file with three sections: Summary, Requirements, and
Testing. Exposed as two public overloads:

- `Export(string filePath, int depth = 1, HashSet<string>? filterTags = null)` — the original,
  binary-compatibility-preserving overload. Delegates directly to the four-parameter overload
  with `includeTitles: false`, reproducing the exact original behavior (no "Title" column).
- `Export(string filePath, int depth, HashSet<string>? filterTags, bool includeTitles)` — the
  implementation overload. `depth` and `filterTags` are required (no defaults) on this overload
  specifically to avoid overload-resolution ambiguity with the three-parameter overload; callers
  needing the `includeTitles` behavior must supply all four arguments, exactly as `Program` does.

- *Parameters*: `string filePath`; `int depth` (minimum value: 1); `HashSet<string>? filterTags`;
  `bool includeTitles` (four-parameter overload only).
- *Returns*: `void`.
- *Preconditions*: `filePath` must not be null or empty; `depth` must be at least 1.
- *Postconditions*: Markdown file written.
- *Note — Title column*: When `includeTitles` is `true`, the Requirements table gains an
  additional "Title" column (between ID and Tests Linked) showing each requirement's
  `Title` value. When `false` (the default), the table is emitted with its original column
  structure unchanged.
- *Note — soft-break insertion is unconditional*: `Export` applies the private
  `InsertSoftBreaks` helper, which inserts a zero-width space (`'\u200B'`) immediately after
  every `-` and `_` character, to `requirement.Id` in the Requirements table and to
  `testName`/`reqId` in the Testing table **unconditionally** — regardless of the
  `includeTitles` value — and to `requirement.Title` only when `includeTitles` is `true`. This
  is a deliberate, permanent design decision, not a defect: long underscore-joined test names
  and hyphenated requirement IDs can overflow the rendered table width in generated PDFs even
  when no Title column is present at all, so the soft-break insertion on IDs/test names must
  not be gated behind `includeTitles`. The zero-width space gives PDF renderers a valid
  line-break opportunity for long identifier-like values without altering the visible text.
- *Note — `EscapeTableCell` contract*: Requirement titles are passed through the private
  `EscapeTableCell` helper before being written into the Title column. It (1) escapes a literal
  backslash (`\`) as `\\` **before** escaping a literal pipe (`|`) as `\|` — this order is
  mandatory so that a pre-existing literal `\|` sequence round-trips correctly as `\\\|` instead
  of being corrupted — and (2) normalizes embedded line breaks (`\r\n`, `\r`, `\n`) to a single
  space each, so a multi-line title (for example from a YAML block-scalar) cannot split a
  Markdown table row across multiple lines.
- *Note — Summary vs. Requirements asymmetry*: The **Summary** section counts satisfied
  requirements by calling `CalculateSatisfiedRequirements`, which delegates to
  `IsRequirementSatisfied`. That method recurses through the full descendant subtree via
  `CollectAllTests` to include tests from child requirements. The **Requirements** table rows,
  by contrast, show only *direct* test counts for each requirement (tests listed directly on
  that requirement, not its descendants). Reviewers must be aware of this asymmetry when
  interpreting a compliance verdict: a requirement can show zero direct tests in the table yet
  still be counted as satisfied in the Summary if its child requirements provide the necessary
  test evidence.

**CollectAllTests(requirement, rootSection, allTests)**: Returns the union of all test names for
a requirement and its entire descendant subtree. Recurses without a cycle guard because
`ValidateCycles` has already confirmed the graph is acyclic.

**IsRequirementSatisfied(requirement, rootSection)**: Returns `true` if the requirement has at
least one test mapped and every test has `AllPassed == true`.

#### Error Handling

- **`FileNotFoundException`** — thrown by `ProcessTestResultFile` when a path does not exist.
- **`InvalidOperationException`** — thrown by `ProcessTestResultFile` when a file cannot be
  parsed. The message includes the file path; the original parse exception is the inner
  exception.

All query methods are read-only and do not throw for missing test names or empty trees. `Export`
throws `ArgumentException` for null/empty path, creates the folder of the path with
`PathHelpers.CreateParentDirectory` when it does not exist, and propagates `IOException` from
folder creation and file-write operations.

#### Interactions

##### Dependencies

- **Requirements** — provides the validated requirement tree iterated during analysis.
- **DemaConsulting.TestResults** — provides `TestResults`, `TestResult`, and `TestOutcome` model
  types used for deserialization.
- **DemaConsulting.TestResults.IO.Serializer** — auto-detects and deserializes TRX and JUnit XML
  test result files.
- **PathHelpers** — `CreateParentDirectory` creates the folder of the exported matrix.

##### Callers

- **Program** — constructs `TraceMatrix` and calls `CalculateSatisfiedRequirements`,
  `GetUnsatisfiedRequirements`, and `Export`.
- **Validation** — exercises `TraceMatrix` construction with fixture test-result files in
  self-validation tests.

# ReqStream

![ReqStream System Structure](ReqStreamView.svg)

## Architecture

The ReqStream system is a single executable (.NET tool package) organized into the following
software items:

```mermaid
flowchart TD
    subgraph Cli
        Context
        HelpCommand
    end
    subgraph Utilities
        GlobMatcher
        PathHelpers
        TemporaryDirectory
    end
    subgraph Modeling
        LintIssue
        LoadResult
        Requirement
        Requirements
        RequirementsLoader
        Section
    end
    subgraph Tracing
        TraceMatrix
    end
    subgraph SelfTest
        Validation
    end
    Program --> Context
    Program --> HelpCommand
    Program --> Validation
    Program --> Requirements
    Program --> TraceMatrix
    Context --> GlobMatcher
    RequirementsLoader --> PathHelpers
    TraceMatrix --> Requirements
    Validation --> Program
    Validation --> TemporaryDirectory
```

The collaboration model is strictly hierarchical: `Program` is the only unit that calls into
multiple subsystems; subsystems do not call other subsystems directly. The one intentional
exception is the `SelfTest/Validation` unit, which calls `Program.Run` to re-invoke the tool
pipeline as part of self-testing; this is the only feedback cycle in the architecture. The
`Context` object is the single shared state carrier passed from `Program` to the units that need
to produce output.

| Item | Type | Responsibility |
| ---- | ---- | -------------- |
| `Program` | Unit | Entry point and top-level dispatch orchestrator |
| `Cli` | Subsystem | Command-line argument parsing and I/O ownership |
| `Context` | Unit | Argument parser, output channels, and exit code |
| `HelpCommand` | Unit | Built-in help command served from embedded help cards |
| `Utilities` | Subsystem | Shared low-level file-system helpers |
| `GlobMatcher` | Unit | Glob pattern expansion to file paths |
| `PathHelpers` | Unit | Path combination with traversal protection |
| `TemporaryDirectory` | Unit | Disposable isolated temporary directory workspace |
| `Modeling` | Subsystem | YAML requirements data model and parsing |
| `LintIssue` | Unit | Lint issue severity and data model |
| `LoadResult` | Unit | Combined load outcome (tree and issues) |
| `Requirement` | Unit | Single requirement data-transfer object |
| `Requirements` | Unit | Requirements tree root and export entry point |
| `RequirementsLoader` | Unit | YAML deserializer and lint validator |
| `Section` | Unit | Named requirements group and tree node |
| `Tracing` | Subsystem | Test result loading and requirement traceability |
| `TraceMatrix` | Unit | Test result loader, mapper, and coverage enforcer |
| `SelfTest` | Subsystem | Built-in self-validation framework |
| `Validation` | Unit | Self-validation test runner |

## External Interfaces

**Command-line arguments**: Space-separated flag/value pairs parsed by `Context.Create`.

- *Type*: CLI.
- *Role*: Consumer (the user provides arguments to the system).
- *Contract*: Defined flag set (`--version`/`-v`, `--help`/`-h`/`-?`, `--silent`, `--validate`,
  `--lint`, `--enforce`, `--requirements`, `--tests`, `--report`, `--matrix`, `--justifications`,
  `--filter`, `--root-tags`, `--depth`, `--report-depth`, `--matrix-depth`, `--matrix-titles`,
  `--justifications-depth`, `--results`/`--result`, `--log`); unknown flags cause
  `ArgumentException`. One of the tool's own option names is never taken as the value of an
  option (`--log --silent` is a missing value); other values that start with `-` are accepted.
- *Constraints*: No interactive prompts; all information must be on the command line.
  *Error reporting and `--silent`/`--log`*: argument errors, and a log file that cannot be
  opened, are found while the `Context` is being created, before `--silent` and `--log` take
  effect, so they are always printed to stderr and never logged. Every error found after that
  is reported through `Context.WriteError`: `--silent` hides it from the console, `--log`
  records it, and the exit code is 1 either way. An expected failure that escapes to
  `Program.Main` is printed to stderr like an argument error.

**Help command**: `reqstream help [topic] [--search <words>] [--json]`, answered by `HelpCommand`
before option parsing.

- *Type*: CLI.
- *Role*: Provider (the user receives help text, search results, or a JSON document).
- *Contract*: Offered the arguments before `Context.Create`; answers only when the first argument
  is `help`, writing topics, a card with its worked examples, ranked search results, or a versioned
  JSON document to stdout. Exit code `0` for success, `2` for a wrong help argument or an unknown
  topic, and `70` for a defective card catalog. It is the only part of the command line outside
  `Context`, so `--silent` and `--log` do not apply to it.
- *Constraints*: The help cards are embedded in the tool assembly; no file access is needed.

**Standard output (stdout)**: Plain text lines via `Context.WriteLine`.

- *Type*: Console stream.
- *Role*: Provider.
- *Contract*: Human-readable output lines; suppressed when `--silent` is active.
- *Constraints*: None.

**Standard error (stderr)**: Plain text error lines via `Context.WriteError`.

- *Type*: Console stream.
- *Role*: Provider.
- *Contract*: Error messages; written by `Context.WriteError`, which also sets the process exit
  code to `1`; suppressed when `--silent` is active. Argument errors and expected failures that
  escape to `Program.Main` are always written (see *Error reporting* under Command-line arguments).
- *Constraints*: None.

**YAML requirements files**: Input files conforming to the ReqStream requirements schema.

- *Type*: File (YAML).
- *Role*: Consumer.
- *Contract*: YAML mapping nodes validated by `RequirementsLoader`; parse errors returned as
  `LintIssue` objects.
- *Constraints*: Files must be accessible on the local file system.

**Test result files**: TRX (MSTest) or JUnit XML files.

- *Type*: File (XML).
- *Role*: Consumer.
- *Contract*: Auto-detected by `DemaConsulting.TestResults.IO.Serializer`; fatal error reported
  if a file is missing or cannot be parsed.
- *Constraints*: Files must be accessible on the local file system.

**Report files**: Requirements report, justifications report, and trace matrix report.

- *Type*: File (Markdown).
- *Role*: Provider.
- *Contract*: Paths from `--report`, `--justifications`, and `--matrix` respectively. The folder
  of each file is created when it does not exist.
- *Constraints*: The folder must be creatable and writable; a failure is reported as
  `Error: {message}` with exit code 1.

**Log file**: Optional plain text log mirroring stdout.

- *Type*: File (plain text).
- *Role*: Provider.
- *Contract*: Path from `--log`; written by Context log writer. The folder of the file is created
  when it does not exist.
- *Constraints*: The folder must be creatable and writable; a failure is an argument error with
  exit code 1.

**Validation results file**: Structured test output in TRX or JUnit XML format.

- *Type*: File (XML).
- *Role*: Provider.
- *Contract*: Path from `--results`/`--result`; written by `Validation.WriteResultsFile`. The
  folder of the file is created when it does not exist.
- *Constraints*: Extension must be `.trx` or `.xml`. A folder that cannot be created, or a file
  that cannot be written, is reported through `Context.WriteError` and causes exit code 1.

**Process exit code**: Integer signal to the calling process.

- *Type*: Process exit code.
- *Role*: Provider.
- *Contract*: `0` = success; `1` = any error reported via `Context.WriteError`.
- *Constraints*: None.

## Dependencies

- **YamlDotNet** — used for YAML parsing via the RepresentationModel DOM API in
  `RequirementsLoader`; see *YamlDotNet Integration Design*
- **Microsoft.Extensions.FileSystemGlobbing** — used for glob pattern matching in
  `GlobMatcher.FindMatchingFiles`; see *Microsoft.Extensions.FileSystemGlobbing Integration Design*
- **DemaConsulting.TestResults** — used for test result deserialization (TRX, JUnit) in
  `TraceMatrix` and `Validation`; see *DemaConsulting.TestResults Integration Design*
- **DemaConsulting.HelpCards** — used for the built-in help command and its embedded help cards
  in `HelpCommand`; see *DemaConsulting.HelpCards Integration Design*

## Risk Control Measures

N/A — not a safety-classified software item. ReqStream is a development tooling component with no
direct safety implications. The following defensive measures are implemented as engineering best
practices rather than safety controls:

- **Error isolation at process boundary** — `Program.Main` reports every expected failure
  (`Program.IsExpectedError`: argument, operation, file-system, bad-data, YAML, and XML
  exceptions) as `Error: {message}` with exit code 1, preventing unhandled exceptions from
  reaching the operating system in normal error conditions.
- **Output folders** — every output file path (log, results, reports) is passed to
  `PathHelpers.CreateParentDirectory` before the file is written, so a missing folder is created
  the same way for every output.
- **No shared mutable state across subsystems** — each subsystem receives only the data it needs.
  `Context` is the sole shared state carrier.
- **Output channel separation** — normal output uses `Context.WriteLine` (stdout); errors use
  `Context.WriteError` (stderr).
- **Path traversal prevention** — `PathHelpers.SafePathCombine` validates all relative path
  combinations against the base directory before use.
- **Include loop guard** — `RequirementsLoader` tracks visited file paths in a `HashSet`,
  preventing infinite recursion on circular `includes` graphs.
- **Acyclic child-requirement graph** — `RequirementsLoader.ValidateCycles` confirms the
  child-requirement graph is acyclic before downstream analysis.

## Data Flow

```mermaid
flowchart LR
    A[CLI arguments] --> B[Context]
    B --> C[Requirements.Load]
    C --> D[Requirement Tree]
    D --> E[TraceMatrix]
    B --> E
    D --> F[Report Export]
    E --> G[Coverage Enforcement]
    E --> H[Matrix Export]
```

1. **Argument parsing** — `Context.Create(args)` parses all CLI flags and expands glob patterns
   in `--requirements` and `--tests` arguments.
2. **Requirements loading** — `Requirements.Load(context.RequirementsFiles)` reads and merges all
   YAML requirements files into a single requirement tree, following `includes` recursively.
   Sections are merged by matching their full title hierarchy path: when two loaded files define
   sections with identical title paths, their child requirements are combined into a single section
   node.
3. **Report generation** — if `--report` is set, the requirements report is exported. If
   `--justifications` is set, the justifications report is exported.
4. **Test result loading** — if `--tests` is set, a `TraceMatrix` is constructed from the test
   result files and the requirement tree.
5. **Trace matrix export** — if `--matrix` is set and a `TraceMatrix` was constructed, the trace
   matrix report is exported. If `--matrix` is set but no `--tests` were provided (so no
   `TraceMatrix` was constructed), an error is reported via `Context.WriteError` and the tool exits
   with a non-zero exit code.
6. **Enforcement** — if `--enforce` is set, `EnforceRequirementsCoverage` performs two
   independent checks: (a) test-coverage enforcement, unchanged, applies if a `TraceMatrix` was
   constructed (i.e. `--tests` was provided); (b) orphan-freedom enforcement, new, applies if the
   merged root-tag set (YAML `root-tags:` combined with CLI `--root-tags`) is non-empty. Either
   check independently reports failures via `Context.WriteError`. Only when **neither** check
   applies (no `--tests` and no root tags configured) is the existing "nothing to enforce" error
   reported.
7. **Orphan checking** — whenever the merged root-tag set is non-empty, `Requirements.FindOrphans`
   is run against the fully-loaded, unfiltered requirement tree (independent of `--filter`). If
   orphans are found and `--enforce` is not set, a warning is printed via the new
   `Context.WriteWarning` channel (visible, but does not affect the exit code). If `--enforce` is
   set, the same condition is reported as an error instead (see step 6b).
8. **Tag filtering** — if `--filter` is set, `Context.FilterTags` restricts which requirements
   appear in reports and test-coverage enforcement. Filtering is applied transparently at each
   operation rather than as a separate pipeline stage, and never narrows the set of requirements
   considered by orphan checking.
9. **Report depth** — the `--depth` flag sets a default heading level for all reports.
   Per-report overrides (`--report-depth`, `--matrix-depth`, `--justifications-depth`) take
   precedence.

Alternative flows:

- `help` as the first argument is answered by `HelpCommand` before `Context.Create` and exits
  immediately; every other first argument returns from `HelpCommand` at once without building the
  help catalog.
- `--version` prints the version string and exits immediately before any pipeline steps.
- `--help` prints usage information and exits immediately.
- `--validate` delegates entirely to `Validation.Run(context)` for self-validation.
- `--lint` loads requirements files, reports lint issues, and exits without further processing.

## Design Constraints

- **Platform portability** — no platform-specific APIs are used. All runtime dependencies ship as
  portable NuGet packages. The tool functions identically on Windows, Linux, and macOS.
- **Multi-framework targeting** — the project targets `net10.0` and `net11.0`.
  All language and library features must be available on both target frameworks.
- **Nullable reference types enabled** — the compiler is configured with
  `<Nullable>enable</Nullable>`. All APIs handle null inputs explicitly.
- **Zero compiler warnings** — the project uses `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`.
- **No interactive prompts** — ReqStream is designed for CI/CD use. The tool never blocks waiting
  for user input.
- **Stateless between invocations** — the tool holds no persistent state between runs. Each
  invocation is independent and idempotent given the same inputs and file system state.

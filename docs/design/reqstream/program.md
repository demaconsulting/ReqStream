## Program

![ReqStream System Structure](ReqStreamView.svg)

### Purpose

`Program` is the entry point of the ReqStream executable. It owns the top-level execution flow,
dispatches to the appropriate subsystem based on the parsed command-line options, and establishes
the error-handling boundary for the entire process. All meaningful work is delegated to `Context`,
`Validation`, `Requirements`, and `TraceMatrix`; `Program` itself contains no domain logic.

There is no subsystem containing `Program`; it sits directly under the ReqStream system as a
top-level unit.

### Data Model

N/A — `Program` is a static entry-point class with no instance fields. The private static field
`_version` is an implementation detail that caches the assembly version string; it is documented
in Key Methods.

### Key Methods

**Program.Main**: Process entry point.

- *Type*: CLI entry point.
- *Role*: Provider (host environment calls this).
- *Contract*: Accepts `string[] args`; first offers the arguments to `HelpCommand.TryRun` and, when
  the first argument is the `help` verb, returns the exit code of the help command (`0`, `2`, or
  `70`) without creating a `Context`; otherwise creates the `Context`, calls `Run`, and returns
  process exit code `0` or `1`.
- *Constraints*: Must never block waiting for interactive input.

**Program.IsExpectedError**: Classifies an exception that reached `Main`.

- *Type*: In-process .NET internal method.
- *Role*: Provider (called by `Main`; visible to tests).
- *Contract*: Accepts a non-null `Exception`; returns `true` for `ArgumentException`,
  `InvalidOperationException`, `IOException` (and its subclasses, such as
  `DirectoryNotFoundException`), `UnauthorizedAccessException`, `FormatException`,
  `InvalidDataException`, `YamlException` (YamlDotNet parser), and `XmlException` (test result
  files); `false` otherwise. These failures are caused by what the user supplied (arguments,
  files, or data), so they are reported as a plain error rather than as a defect. ReqStream has
  no network code, so no HTTP exception is listed.
- *Constraints*: No side effects; stateless and thread-safe.

**Program.Run**: Internal dispatch method.

- *Type*: In-process .NET internal method.
- *Role*: Provider (called by `Main` and `Validation`).
- *Contract*: Accepts a `Context`; dispatches to the appropriate workflow based on flags using a
  priority-ordered sequence:
  1. `--version` — print version string and return.
  2. If not lint mode — print banner (falls through to next step).
  3. `--help` — print usage, ending with the `HelpCommand.Footer` pointer to `reqstream help`, and
     return.
  4. `--validate` — call `Validation.Run(context)` and return.
  5. `--lint` with no files — print "No requirements files specified" and return.
  6. `--lint` — load requirements, report lint issues, and return.
  7. Default — call `ProcessRequirements(context)`.
- *Constraints*: None.

**Program.Version**: Static read-only property.

- *Type*: In-process .NET public API.
- *Role*: Provider.
- *Contract*: Returns the assembly informational version string. Backed by the private `_version`
  field, which is initialized once at class load by reading
  `AssemblyInformationalVersionAttribute`, falling back to `AssemblyName.Version`, then
  `"Unknown"`. This avoids repeated reflection on every access.
- *Constraints*: Never throws; never returns `null`.

**ProcessRequirements** (private): Orchestrates the normal (non-version, non-help, non-validate,
non-lint) run.

- If `context.RequirementsFiles.Count == 0`, writes an informational "No requirements files
  specified." message via `context.WriteLine` and returns early without performing any further
  processing.
- Loads requirements via `Requirements.Load`.
- Reports any lint issues found; aborts if loading failed.
- Exports the requirements report if `context.RequirementsReport` is set.
- If `context.JustificationsFile` is set, `requirements.ExportJustifications` is called to
  produce the justifications report before the trace matrix is constructed.
- Constructs a `TraceMatrix` if `context.TestFiles` is non-empty; exports the matrix if
  `context.Matrix` is set, passing `context.MatrixTitles` through to `TraceMatrix.Export` so the
  requirement-title column is included when `--matrix-titles` was specified.
- If `context.Matrix` is set and `context.TestFiles` is empty, writes an error via
  `context.WriteError` and returns without constructing a `TraceMatrix`.
- Computes the merged root-tag set (`requirements.RootTags` combined with `context.RootTags`).
  When non-empty, calls `requirements.FindOrphans` against the fully-loaded, unfiltered tree
  (independent of `context.FilterTags` and of whether a `TraceMatrix` was constructed). When
  orphans are found and `--enforce` is not set, prints a warning via the new `ReportOrphans`
  helper (which calls `context.WriteWarning`); the warning has no effect on `context.ExitCode`.
- Enforces coverage if `--enforce` is set, via `EnforceRequirementsCoverage`, passing both the
  `TraceMatrix` (if any) and the orphan-detection result/root-tag set.

**EnforceRequirementsCoverage** (private): Evaluates two independent compliance checks and
never throws; all failure signaling goes through `context.WriteError`.

- *Phase 1 — test coverage*: unchanged from prior behavior. Applies only when a `TraceMatrix`
  was constructed (i.e. `context.TestFiles` is non-empty); reports each unsatisfied requirement.
- *Phase 2 — orphan-freedom*: new. Applies only when the merged root-tag set is non-empty;
  reports each orphaned requirement via `ReportOrphans` at `Error` severity (instead of the
  `Warning` severity used outside `--enforce`).
- *Phase 0 — nothing-to-enforce guard*: the existing "Nothing to enforce" error is reported only
  when **neither** Phase 1 nor Phase 2 applies (no `--tests` and no root tags configured
  anywhere). If either applies, the corresponding phase(s) run instead, and both sets of failures
  are reported together when both apply.

### Error Handling

`Main` is the sole error boundary for the process:

- **Expected failures** (`IsExpectedError` returns `true`): Caught; the exception message is
  written to `Console.Error` prefixed with `"Error: "` and exit code `1` is returned. This covers
  invalid or missing argument values detected during `Context.Create`, operational failures
  raised by domain logic, report files or folders that cannot be written, and malformed input
  data.
- **Unexpected exceptions**: Not caught; the exception message is first written to `Console.Error`
  (prefixed with `"Unexpected error: "`) so the error is visible even when the runtime's
  unhandled-exception handler suppresses the stack trace, then the exception is re-thrown to
  preserve the full stack trace and generate event logs.

Errors that occur within `Run` and its callees propagate unhandled through `Run` to `Main`,
which reports them as expected failures or as unexpected errors according to `IsExpectedError`.

### Interactions

**Dependencies** (units and subsystems this unit calls):

- `Cli.Context` — created by `Main` via `Context.Create(args)`; all output and program state flow
  through it.
- `Cli.HelpCommand` — offered the arguments by `Main` before the `Context` is created
  (`TryRun`), and read by `PrintHelp` for the usage footer (`Footer`).
- `Modeling.Requirements` — loaded via `Requirements.Load` in both the lint and default dispatch
  paths.
- `SelfTest.Validation` — invoked via `Validation.Run(context)` in the `--validate` dispatch
  path.
- `Tracing.TraceMatrix` — constructed directly in `ProcessRequirements` when test files are
  present.
- **YamlDotNet** (OTS) — `IsExpectedError` classifies its `YamlException` as an expected error.

**Callers** (who calls this unit):

- The host operating system calls `Main` as the process entry point.
- `SelfTest.Validation` calls `Program.Run` during self-validation to exercise the full dispatch
  path without spawning a child process.
- Test code calls `Program.Run` directly, supplying a pre-constructed `Context`, to exercise all
  dispatch branches without spawning a child process.

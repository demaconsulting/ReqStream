### PathHelpers

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`PathHelpers` is a static utility class that provides safe path combination guarded against
path-traversal attacks. It wraps `Path.Combine` with a validation step that ensures the
resolved combined path remains within the intended base directory. This prevents situations
where user-supplied path components (for example, `include` entries in requirements YAML files)
could escape to unintended locations. It also creates the missing folder of an output file
before the file is written. `PathHelpers` has no mutable state; all methods are
`internal static`.

#### Data Model

N/A — `PathHelpers` is a static class with no mutable instance or class-level state. All state
is local to individual method calls.

#### Key Methods

**SafePathCombine(basePath, relativePath)**: Combines two path strings and validates the result.

- *Parameters*: `string basePath` — the base directory; `string relativePath` — the relative
  path to combine.
- *Returns*: `string` — the combined path (non-resolved form, preserving the caller's style).
- *Preconditions*: Neither argument is `null`.
- *Postconditions*: The resolved combined path is within `basePath`.

The algorithm:

1. Combine the paths using `Path.Combine(basePath, relativePath)`.
2. Resolve both `basePath` and the combined path to absolute form using `Path.GetFullPath`.
3. Compute relative path from the absolute base to the absolute combined path.
4. If the relative path starts with `..` or is itself rooted, throw `ArgumentException`.
5. Otherwise return the combined path.

The method never permits traversal outside `basePath`. The CodeQL `cs/path-combine` rule is
suppressed via the repository-level CodeQL configuration in `.github/codeql-config.yml` because
this is the one location where the raw `Path.Combine` call is validated and therefore safe to use.

**CreateParentDirectory(filePath)**: Creates the folder that will hold an output file.

- *Parameters*: `string filePath` — path of the output file, absolute or relative to the current
  directory.
- *Returns*: `void`.
- *Preconditions*: `filePath` is not `null`, empty, or white space.
- *Postconditions*: The folder of `filePath` exists; an existing folder and its contents are
  unchanged.

Resolves `filePath` with `Path.GetFullPath`, takes its folder with `Path.GetDirectoryName`, and
calls `Directory.CreateDirectory`, which creates every missing folder on the path and does
nothing when the folder exists. A root path has no folder, so nothing is created. Every output
file the tool writes (log, results, reports) goes through this method first.

#### Error Handling

- **`ArgumentNullException`** — thrown when `basePath` or `relativePath` is `null`.
- **`ArgumentException`** — thrown when the resolved combined path escapes `basePath` (path
  traversal attempt detected), or when either argument contains invalid path characters.

- **`NotSupportedException`** — propagated from `Path.Combine` or `Path.GetFullPath` when a
  supplied path contains an unsupported format (e.g. a path with an unrecognized prefix on
  Windows). This exception originates in the .NET runtime; `SafePathCombine` does not throw it
  explicitly.
- **`PathTooLongException`** — propagated from `Path.Combine` or `Path.GetFullPath` when the
  combined or resolved path exceeds the system-defined maximum path length. This exception
  originates in the .NET runtime; `SafePathCombine` does not throw it explicitly.
- **`CreateParentDirectory`** throws `ArgumentNullException` for a `null` path and
  `ArgumentException` for an empty, blank, or invalid path, and propagates `IOException` (for
  example when a file has the folder's name) and `UnauthorizedAccessException` from
  `Directory.CreateDirectory`.

#### Interactions

##### Dependencies

N/A — `PathHelpers` depends only on .NET base class library path APIs (`System.IO.Path`). It
has no dependencies on other ReqStream units, OTS packages, or shared packages.

##### Callers

- **RequirementsLoader** — calls `PathHelpers.SafePathCombine` to combine include-file directory
  paths with relative `includes` entries before recursing.
- **Context**, **Validation**, **Requirements**, and **TraceMatrix** — call
  `PathHelpers.CreateParentDirectory` before writing the log, results, and report files.

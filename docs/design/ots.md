# OTS Dependencies

This chapter covers the design integration of Off-The-Shelf (OTS) software items used by
ReqStream. OTS items fall into two categories: runtime OTS items, which are linked into the tool
and ship with it, and OTS tools, which build, test, and document the tool but never ship.

## Runtime OTS Items

Runtime OTS items are parts of the system in `docs/sysml2/model/ots.sysml`, and each unit that
uses one declares a dependency on it. Each is accessed through a single dedicated wrapper or
utility class within the system, ensuring minimal coupling and straightforward replacement:

- SharpYaml (*sharpyaml.md*) — YAML parsing library, used by `RequirementsLoader`
- Microsoft.Extensions.FileSystemGlobbing (*microsoft-extensions-file-system-globbing.md*) — glob
  pattern matching library, used by `GlobMatcher`
- DemaConsulting.TestResults (*dema-consulting-test-results.md*) — test result file library, used by
  `TraceMatrix` and `Validation`
- DemaConsulting.HelpCards (*dema-consulting-help-cards.md*) — built-in help library, used by
  `HelpCommand`

## OTS Tools

OTS tools are parts of the `Toolchain` in `docs/sysml2/model/tools.sysml`. They are not accessed
through source code APIs; their integration is through the CI configuration and the project
scripts, so they have no integration design documents. SysML2Tools, SbomMark, and PrintMark are the exceptions:
SysML2Tools validates and renders the SysML2 architecture model that this document describes, SbomMark embeds the
SBOMs in the package that ships, and PrintMark compiles this document, so their integration patterns are in
*SysML2Tools OTS Design*, *SbomMark OTS Design*, and *PrintMark OTS Design* under `ots/tools/`.

![OTS Tools](ToolchainView.svg)

- BuildMark — build-notes documentation tool
- CanvasNet — diagram rendering tool that draws the README banner
- FileAssert — document assertion tool
- LintMark — Markdown lint and auto-fix tool
- PrintMark (*printmark.md*) — Markdown-to-PDF document compilation tool
- ReviewMark — file review enforcement tool
- SarifMark — SARIF report conversion tool
- SbomMark (*sbommark.md*) — package SBOM generation and checking tool
- SonarMark — SonarCloud quality report tool
- SonarScanner — SonarCloud static analysis submission tool
- SysML2Tools (*sysml2tools.md*) — architecture model validation and diagram rendering tool
- TextLint — spell-checking tool
- VersionMark — tool-version documentation tool
- xUnit — unit-testing framework
- YamlLint — YAML lint and auto-fix tool

ReqStream itself is not an OTS tool of this repository. The pipeline lints, self-validates, and enforces the
requirements of this repository with the ReqStream it has just built (self-hosting): `lint.ps1` runs the tool from the
local build output, and the CI `build-docs` job installs the package built by the same run, after its unit tests and the
integration-test `--validate` runs have passed. No earlier release of ReqStream is pinned in
`.config/dotnet-tools.json`.

## Selection Criteria

OTS items for ReqStream are selected based on the following criteria:

- **License compatibility** — only packages with MIT, Apache-2.0, or BSD-style licenses are used,
  consistent with the MIT license of ReqStream itself.
- **Community support and maturity** — packages must have active maintenance, stable versioning,
  and a history of production use within the .NET ecosystem.
- **Security track record** — packages must not carry known critical vulnerabilities; advisory
  notices are reviewed before any version is adopted.
- **Minimal API surface** — preference is given to packages with a focused API that closely
  matches the specific local need, reducing the risk of unintentional coupling to package
  internals.
- **NuGet availability** — all OTS items must be available as NuGet packages and support
  deterministic builds to ensure reproducibility.

## Version Management Policy

OTS package versions are tracked in the project file (`DemaConsulting.ReqStream.csproj`) and kept
current through automated Dependabot pull requests. The following policies apply:

- Minor and patch version upgrades are applied when Dependabot raises them and all CI checks pass.
- Major version upgrades require a design review to assess API changes; integration documentation
  is updated before the upgrade is merged.
- Version numbers are not recorded in design documentation; authoritative version information is
  maintained in the project file and in published Software Bill of Materials (SBOM) artifacts.
- Package versions are explicit plain (minimum) versions in the project file; an exact pin or range is allowed
  only with a comment that gives the specific reason.

## General Integration Approach

OTS items are integrated directly via their NuGet-published APIs. Each OTS item is accessed
through a single dedicated wrapper or utility class within ReqStream:

- **SharpYaml** is accessed exclusively through `RequirementsLoader`, which isolates all YAML
  parsing logic and converts library-specific exceptions to `LintIssue` objects before they
  propagate to callers.
- **Microsoft.Extensions.FileSystemGlobbing** is accessed exclusively through `GlobMatcher`,
  which encapsulates all glob-pattern matching and exposes a simple `FindMatchingFiles` API to
  the rest of the system.
- **DemaConsulting.TestResults** is accessed through `TraceMatrix` and `Validation`, which are
  the only units that call the package's deserialization and serialization APIs directly.
- **DemaConsulting.HelpCards** is accessed through `HelpCommand`, which is the only unit that
  references the package in the shipped tool; test code uses the package's validation helpers.

This single-use-site pattern means that replacing an OTS package requires changes to only one
unit in the codebase, minimizing the impact of future upgrades or substitutions.

## Qualification Strategy

Runtime OTS items are qualified through integration tests in the main test project
(`DemaConsulting.ReqStream.Tests`). Each OTS item has dedicated integration tests that exercise
the specific features consumed by ReqStream and confirm that they behave as expected in the
local execution environment. These tests also serve as regression evidence when OTS package
versions are upgraded via Dependabot.

OTS tools are qualified by the evidence they produce in CI: their own self-validation results,
FileAssert assertions on their outputs, or, for xUnit, the test run itself.

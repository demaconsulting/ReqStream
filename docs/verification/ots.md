# OTS Software Verification

## Verification Strategy

OTS items used by ReqStream are verified using one or more of the following evidence types:
self-validation (invoking the tool with `--validate` where supported), CI pipeline step
evidence (successful execution as a named pipeline step), and integration test evidence
(xUnit tests that depend on the item's correct operation). The evidence type for each item is
selected based on the capabilities the tool exposes and the depth of qualification required.

Per-item verification files are in `docs/verification/ots/` for runtime OTS items and in
`docs/verification/ots/tools/` for OTS tools.

## Qualification Evidence

Qualification evidence for each OTS item is one or more of the following artifact types:

- **Self-validation report**: The OTS tool is invoked with a `--validate` flag where supported. A
  zero exit code and expected console output confirm the tool is operational on the target platform.
- **CI pipeline step evidence**: The OTS tool runs as a named step in the GitHub Actions workflow. A
  successful run on the release commit is the evidence artifact.
- **Integration test results**: The OTS tool is exercised indirectly through unit and integration
  tests that depend on its correct operation. The TRX and JUnit XML result files published by the CI
  pipeline are the evidence artifacts.

The specific evidence type for each OTS item is documented in its individual verification file under
`docs/verification/ots/` (runtime OTS items) or `docs/verification/ots/tools/` (OTS tools).

The following table lists all OTS items and their primary evidence type.

| OTS Item | Category | Primary Evidence Type |
| --- | --- | --- |
| YamlDotNet | Runtime | Integration test evidence |
| Microsoft.Extensions.FileSystemGlobbing | Runtime | Integration test evidence |
| DemaConsulting.TestResults | Runtime | Integration test evidence |
| DemaConsulting.HelpCards | Runtime | Integration test evidence |
| BuildMark | Tool | Self-validation report and CI integration evidence |
| CanvasNet | Tool | Self-validation report |
| FileAssert | Tool | Self-validation and CI acceptance test |
| LintMark | Tool | Self-validation report and CI lint gate |
| Pandoc | Tool | CI pipeline step evidence combined with FileAssert document validation |
| ReviewMark | Tool | Self-validation report |
| SarifMark | Tool | CI pipeline step evidence |
| SbomMark | Tool | Self-validation report, CI verify and check gate, and FileAssert check of the package SBOMs |
| SonarMark | Tool | CI pipeline step evidence |
| SonarScanner | Tool | FileAssert check of the submitted analysis task |
| SysML2Tools | Tool | Self-validation report and CI pipeline step evidence |
| TextLint | Tool | Self-validation report and CI lint gate |
| VersionMark | Tool | Self-validation report and CI integration evidence |
| WeasyPrint | Tool | CI pipeline step evidence combined with FileAssert document validation |
| xUnit | Tool | Integration test evidence |
| YamlLint | Tool | Self-validation report and CI lint gate |

## Regression Approach

When an OTS item version is updated:

1. Review the vendor release notes and changelog for breaking changes or known issues.
2. Re-run the full test suite via `build.ps1 -All` to confirm all integration tests still pass.
3. Re-run any self-validation commands for tools that support `--validate`.
4. Confirm that CI pipeline steps that depend on the updated tool still succeed.
5. Update the version entry in `.versionmark.yaml` and the OTS requirements file.

Patch-level updates with no breaking changes and no relevant bug fixes do not require
re-qualification beyond confirming the CI pipeline passes. Minor and major version updates
require the full regression procedure above.

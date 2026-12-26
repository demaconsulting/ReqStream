## SysML2Tools OTS Design

DemaConsulting.SysML2Tools is a .NET dotnet local tool that lints a SysML2 architecture model
and renders its declared views to SVG diagrams consumed by the design documentation.

### Purpose

SysML2Tools provides the toolchain that keeps ReqStream's architecture model
(`docs/sysml2/model/**/*.sysml`, plus the shared metadata definitions in
`docs/sysml2/common/**/*.sysml`) and its declared views (`docs/sysml2/views/design-views.sysml`)
consistent with the design documentation. It validates the model for syntax and reference errors,
and renders each declared view to an SVG diagram embedded directly in the corresponding design
document (for example `docs/design/introduction.md` embeds `SoftwareStructureView.svg`). AI agents
also query the model directly via the `sysml2tools-query` skill rather than parsing the rendered
diagrams or hand-maintained prose.

SysML2Tools is chosen because it is the reference implementation for the SysML v2 subset used by
this project's Continuous Compliance methodology, and it integrates directly with the same
dotnet-tool restore and CI pipeline used by the other pipeline tools.

### Features Used

- Model validation via `dotnet sysml2tools lint --strict-unresolved 'docs/sysml2/**/*.sysml'`, which reports syntax
  errors and unresolved references without producing output files.
- View rendering via `dotnet sysml2tools render` with the `common`, `model` and `views` globs
  (`docs/sysml2/common/**/*.sysml`, `docs/sysml2/model/**/*.sysml` and
  `docs/sysml2/views/design-views.sysml`) and `--output docs/design/generated --format svg`,
  which renders every `view` declared in `design-views.sysml` to an SVG file named after the view
  (for example `SoftwareStructureView.svg`).
- Model querying via the `sysml2tools-query` skill, used by AI agents to answer structural and
  traceability questions about the model without parsing the raw SysML2 source or the rendered
  diagrams.

### Integration Pattern

SysML2Tools is installed as a .NET local tool defined in `.config/dotnet-tools.json` under the
package name `demaconsulting.sysml2tools.tool` and restored with `dotnet tool restore`. It operates
directly on the SysML2 source files under `docs/sysml2/`; no separate configuration file is
required.

It is used in three places in the pipeline:

- **Lint** (`lint.ps1`, run from the `build.yaml` `quality-checks` job and available for local
  pre-PR checks): `dotnet sysml2tools lint --strict-unresolved 'docs/sysml2/**/*.sysml'` fails the build if the model
  contains syntax errors or unresolved references.
- **Self-validation** (`build.yaml` `build-docs` job, "Run SysML2Tools self-validation" step):
  `dotnet sysml2tools --validate` runs the tool's own self-test suite and captures the results to
  `artifacts/sysml2tools-self-validation.trx`, satisfying the OTS self-validation requirement.
- **Render** (`build.yaml` `build-docs` job, "Render Software Structure diagrams with SysML2Tools"
  step): `dotnet sysml2tools render` renders each declared view to an SVG file in
  `docs/design/generated/`, immediately before PrintMark compiles the Design document. PrintMark draws the rendered
  SVGs itself: the `design` project lists `generated` as a resource path, so the design Markdown sources embed bare
  filenames (for example `![Software Structure](SoftwareStructureView.svg)`) that PrintMark resolves relative to that
  directory, and a view that failed to render would be a missing picture, which `--strict` turns into an error.

SysML2Tools reads only the local SysML2 model files and writes only local SVG output files; it
requires no external service or network access, and it has no transitive NuGet dependencies that
propagate to the main source project. It is a build-time tool only.

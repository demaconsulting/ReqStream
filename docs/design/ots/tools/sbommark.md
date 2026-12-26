## SbomMark OTS Design

DemaConsulting.SbomMark generates the software bill of materials (SBOM) of the ReqStream tool package and
checks it in the CI pipeline.

### Purpose

SbomMark (`DemaConsulting.SbomMark.MSBuild` and `DemaConsulting.SbomMark.Tool`) is chosen to give the
ReqStream tool package its SBOM: a CycloneDX 1.6 and an SPDX 2.3 document that describe the package, the
components it contains, and the files it ships. Consumers of the package can use them to inventory its
dependencies and match them against vulnerability data.

### Features Used

- Generation of the SBOMs during `dotnet pack`, embedded in the package at
  `_manifest/cyclonedx_1.6/manifest.cdx.json` and `_manifest/spdx_2.3/manifest.spdx.json`
- Package verification (`sbommark verify`), which compares every file of the package with the files
  that the SBOM lists
- Conformance checking (`sbommark check --profile ntia-2021`), which evaluates the SBOM against the
  NTIA 2021 minimum elements
- Extraction (`sbommark extract`), which writes the embedded SBOMs as standalone files that carry the
  SHA-512 of the package, for the release assets
- The dependency report (`sbommark report`), which lists the shipped and the build-time components for
  the Build Notes
- Built-in self-validation suite (`--validate`)

### Integration Pattern

The MSBuild extension is a build-time package reference of the tool project
(`PrivateAssets="all"`), so it never becomes a dependency of the tool package. The tool project sets
no SBOM identity or supplier properties: the identity of the SBOM comes from the nuspec of the package,
and its supplier defaults to the package authors. It sets `SbomMarkConformance` to `ntia-2021`, so
that `dotnet pack` evaluates the same conformance profile as the CI gate. It also sets
`SbomMarkRandomIdentity` to `true` and `SbomMarkNamespaceBaseUri` to
`https://github.com/demaconsulting/ReqStream/sbom`, so that every pack gives its SBOMs a random SPDX document
namespace and CycloneDX serial number under a namespace base that the project owns: the default identity,
derived from the package name and version, would be shared by the different packages of the three CI operating
systems and by every rebuild of a version. A resolved dependency version outside
the reviewed range (the next major version, or the next minor version for 0.x packages), or a changed declared
license, makes a review stale and gives a warning (`SBM3046` or `SBM3049`). The project lists both codes in
`WarningsNotAsErrors`, so that the stale review stays a visible warning instead of failing the build. The shipped
third-party packages carry reviewed concluded licenses, stated with `SbomMarkConclude` items in the project. The
tool is multi-targeted, so the package ships one runtime folder per target framework, and every shipped binary is
recorded under the component that brought it. The project references no sibling projects, so it needs neither
bundled assets nor a list of published projects.

The `sbommark` command is also consumed as a dotnet tool restored from the tool manifest
(`demaconsulting.sbommark.tool` in `.config/dotnet-tools.json`). The CI `build` job runs
`dotnet sbommark --validate --results artifacts/sbommark-self-validation-{os}.trx` before the build.
After `dotnet pack` it loops over the packages in `src/DemaConsulting.ReqStream/bin/Release/*.nupkg` and,
for each one, runs `dotnet sbommark verify <package>` and
`dotnet sbommark check <package> --profile ntia-2021`, which fail the build on any finding. A further
informational step runs `dotnet sbommark check <package> --profile bsi-tr-03183-2` for each package and
never fails the job. The `build` job then runs
`dotnet sbommark extract <package> --output src/DemaConsulting.ReqStream/bin/Release` for each package, and
`dotnet fileassert --results artifacts/fileassert-sbommark-{os}.trx sbommark`, which asserts that the
package contains both SBOMs and that the extraction wrote one `DemaConsulting.ReqStream.<version>.cdx.json`
and one `.spdx.json`, and stores the results as OTS evidence. The job uploads the two files with the
package, so that the release attaches them as assets. The documentation job runs
`dotnet sbommark report <package> --depth 1 --dependencies all --group license --build-dependencies` on
the package of the Windows build, which is the package that the documentation job installs, and includes the
result in the Build Notes; its FileAssert `build-notes` assertions check that the report lists the build-time
components. Each invocation is a single process call with no persistent state.

The tool project sets `SbomMarkDecorationFile` to `sbom-decoration.yaml`, which credits Simon Cropp as the
supplier and manufacturer of the source-only Polyfill package, whose nuspec names only the package as its author,
and records the upstream source repository and a description of the package.

SbomMark reads only the local restore graph, package files and build output, and writes only the SBOMs
inside the package; it requires no external service. It is a build-time tool only: neither the extension
nor the tool is shipped in the ReqStream package.

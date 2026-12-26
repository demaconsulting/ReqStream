## SbomMark

### Required Functionality

SbomMark (`ReqStream-OTS-SbomMark`) shall embed CycloneDX and SPDX SBOMs in the tool package and verify
them against the package. SbomMark embeds a CycloneDX 1.6 and an SPDX 2.3 SBOM in the tool package during
`dotnet pack`, and its `sbommark` command verifies that the SBOMs describe the files of the package and
checks them against a conformance profile. It also extracts the SBOMs as standalone files for the release
assets, and writes the dependency report, including the build-time components, for the Build Notes.

### Verification Approach

SbomMark is verified by three complementary layers of evidence. First, the CI `build` job runs
`dotnet sbommark --validate --results artifacts/sbommark-self-validation-{os}.trx`, exercising
SbomMark's built-in self-validation suite and recording the results for ReqStream.

Second, after `dotnet pack` the CI `build` job loops over the packages in
`src/DemaConsulting.ReqStream/bin/Release/*.nupkg` and, for each package it just built, runs
`dotnet sbommark verify <package>` and `dotnet sbommark check <package> --profile ntia-2021`. Either
command exits with an error on any finding, so a package whose SBOMs do not match its files, or that
lacks an NTIA 2021 minimum element, fails the build. An informational step also runs
`dotnet sbommark check <package> --profile bsi-tr-03183-2` for each package; it reports the BSI
TR-03183-2 status and never fails the job. The job then runs
`dotnet sbommark extract <package> --output src/DemaConsulting.ReqStream/bin/Release`, which fails the
build if the package embeds no SBOM.

Third, FileAssert checks the outputs. The CI `build` job runs
`dotnet fileassert --results artifacts/fileassert-sbommark-{os}.trx sbommark` after the extraction, which
asserts that the package contains exactly one CycloneDX 1.6 and one SPDX 2.3 SBOM at their standard paths and
that the extraction wrote exactly one standalone SBOM of each format, named after the package, before the job
uploads them for the release. The documentation job runs
`dotnet fileassert --results artifacts/fileassert-build-notes.trx build-notes`, which asserts that the
dependency report generated with `--build-dependencies` lists the build-time components.

### Test Scenarios

**Generate Both Formats**: SbomMark self-validation generates the SBOMs of a package and writes both a
CycloneDX and an SPDX document. This scenario is tested by `SbomMarkTool_GenerateBothFormats`.

**Verify Package**: SbomMark self-validation verifies a package against its embedded SBOMs and reports
that the package matches them. This scenario is tested by `SbomMarkTool_VerifyPackage`.

**Extract Sidecars**: SbomMark self-validation extracts the embedded SBOMs of a package as standalone files
and writes the standalone CycloneDX and SPDX SBOMs of the package. This scenario is tested by
`SbomMarkTool_ExtractSidecars`.

**Report Dependencies**: SbomMark self-validation writes the dependency report of a package as Markdown. This
scenario is tested by `SbomMarkTool_ReportDependencies`.

**Package SBOMs**: After `dotnet pack`, FileAssert checks the entries of the tool package: it contains one
`_manifest/cyclonedx_1.6/manifest.cdx.json` entry that names CycloneDX and one
`_manifest/spdx_2.3/manifest.spdx.json` entry that names SPDX-2.3. This scenario is tested by
`SbomMark_PackageSboms`.

**Extracted SBOMs**: After `sbommark extract`, FileAssert checks the standalone SBOMs that the release attaches as
assets: exactly one `DemaConsulting.ReqStream.*.cdx.json` file that names CycloneDX and the package URL of the
package, and exactly one `DemaConsulting.ReqStream.*.spdx.json` file that names SPDX-2.3 and the package. This
scenario is tested by `SbomMark_ExtractedSboms`.

**Build Dependencies Report**: After `sbommark report --build-dependencies`, FileAssert checks the dependency report
that the Build Notes include: it contains the Dependency Report title, the Shipped Components section, the
Build-Time and Development Dependencies section, and the build-time component `Microsoft.SourceLink.GitHub`. This
scenario is tested by `SbomMark_ReportBuildDependencies`.

### Requirements Coverage

| Requirement | Scenario | Test Method(s) |
| --- | --- | --- |
| ReqStream-OTS-SbomMark | Generate Both Formats | `SbomMarkTool_GenerateBothFormats` |
| ReqStream-OTS-SbomMark | Verify Package | `SbomMarkTool_VerifyPackage` |
| ReqStream-OTS-SbomMark | Extract Sidecars | `SbomMarkTool_ExtractSidecars` |
| ReqStream-OTS-SbomMark | Report Dependencies | `SbomMarkTool_ReportDependencies` |
| ReqStream-OTS-SbomMark | Package SBOMs | `SbomMark_PackageSboms` |
| ReqStream-OTS-SbomMark | Extracted SBOMs | `SbomMark_ExtractedSboms` |
| ReqStream-OTS-SbomMark | Build Dependencies Report | `SbomMark_ReportBuildDependencies` |

### TraceMatrix

#### Verification Approach

The TraceMatrix unit is verified using xUnit unit tests across `TraceMatrixTests.cs`,
`TraceMatrixReadTests.cs`, `TraceMatrixExportTests.cs`, and `TraceMatrixNameMatchingTests.cs`. Tests
create temporary TRX and JUnit XML test result files, construct `TraceMatrix` instances, and assert on
test result retrieval, coverage queries, and Markdown export output. The test-name matching tests
(`TraceMatrixNameMatchingTests.cs`) are data driven over the embedded fixtures of
`TraceMatrixNameMatchingFixtures.cs`: every fixture is combined with every link specificity, with and
without a source filter, and with links that must not match (see Test Fixtures below).

#### Test Environment

The TraceMatrix unit tests require no setup beyond the standard xUnit test runner and .NET runtime.
Temporary TRX and JUnit XML test result files and YAML requirements files are created in per-test
temporary directories and deleted on test completion. The name-matching fixtures are string constants
compiled into the test assembly; no test reads a file from the repository.

#### Acceptance Criteria

The TraceMatrix unit verification is complete when all xUnit tests across `TraceMatrixTests.cs`,
`TraceMatrixReadTests.cs`, `TraceMatrixExportTests.cs`, and `TraceMatrixNameMatchingTests.cs` pass
without uncaught exceptions and all assertions succeed. The unit is considered verified when every
requirement in the Requirements Coverage table is mapped to at least one passing test method.

#### Test Fixtures

The name-matching tests use the following result files, each embedded as a string. Real fixtures
are output of the named producer, run against a small demo project (classes `Demo.Shop.CartTests` and
`Demo.Shop.OrderTests`, with a method of the same name in both, a failing method, and theories with
and without a dot in the argument), then trimmed by hand: machine names, paths, timings, stack traces,
console output and summaries were removed and GUIDs shortened, with every class name, test name and
outcome left unchanged. Hand-written fixtures were written from the producer's documented format
because the producer was not available; each is marked `HAND-WRITTEN` in the fixtures file.

| Fixture | Producer | Provenance |
| :--- | :--- | :--- |
| `cpp-unittest` | Microsoft CppUnitTest TRX (native C++, vstest 18.6) | Real |
| `xunit-v3` | xUnit v3 TRX (Microsoft.Testing.Platform) | Real |
| `xunit-v2` | xUnit v2 TRX (VSTest adapter) | Real |
| `mstest` | MSTest.Sdk TRX (Microsoft.Testing.Platform) | Real |
| `nunit` | NUnit TRX (VSTest adapter) | Real |
| `xunit-v2-junit` | JUnit XML from JunitXml.TestLogger on xUnit v2 | Real |
| `nunit-junit` | JUnit XML from JunitXml.TestLogger on NUnit | Real |
| `pytest` | pytest 9.1.1 JUnit XML report | Real |
| `qualified-junit` | JUnit XML whose `name` starts with the class path | Hand-written variant |
| `surefire` | Maven Surefire JUnit XML | Hand-written |
| `googletest` | GoogleTest XML | Hand-written |

Every fixture holds one primary test that passes once, plus (except `cpp-unittest`) one method in two
classes, a failing method and parameterized tests. The primary tests are `MyNs::MyClass::MyMethod`,
`Demo.Shop.CartTests.Cart_Total_SumsItems`, `tests.test_cart.TestCart.test_total_sums_items`,
`com.example.CartTest.testTotal` and `CartTest.Total` in the global namespace.

The error-case files `no-class.trx` (a TRX test method without `className`), `default-suite.xml` (a JUnit
`DefaultSuite` classname), `shared-failure.xml` (the same method failing in one class only), and
`partial.xml` (JUnit names that repeat part of the class path) are hand-written.

#### Test Scenarios

**Constructor**: Tests verify that TraceMatrix handles various file conditions correctly,
including no files, missing files, multiple files, TRX parsing, failed test tracking, JUnit
parsing, JUnit failure tracking, and mixed format processing. This scenario is tested by
`TraceMatrix_Constructor_WithNoFiles_CreatesEmptyMatrix`,
`TraceMatrix_Constructor_MissingFile_ThrowsFileNotFoundException`,
`TraceMatrix_Constructor_WithMultipleFiles_AggregatesResults`,
`TraceMatrix_Constructor_WithTrxFile_ParsesCorrectly`,
`TraceMatrix_Constructor_WithFailedTests_TracksFailures`,
`TraceMatrix_Constructor_WithJUnitFile_ParsesCorrectly`,
`TraceMatrix_Constructor_WithJUnitFailedTests_TracksFailures`, and
`TraceMatrix_Constructor_WithMixedFormats_ProcessesBoth`.

**Test Result Retrieval**: Tests verify the `GetTestResult` method with various test name formats,
including source-specific matching, cross-source isolation, multiple source specifiers,
case-insensitive matching, partial filename matching, plain test names, mixed test names, and
mixed filter and plain references. This scenario is tested by
`TraceMatrix_GetTestResult_WithSourceSpecificTests_MatchesCorrectly`,
`TraceMatrix_GetTestResult_WithSourceSpecificTests_DoesNotMatchOtherSources`,
`TraceMatrix_GetTestResult_WithMultipleSourceSpecifiers_MatchesAllRequirements`,
`TraceMatrix_GetTestResult_WithSourceSpecificTests_IsCaseInsensitive`,
`TraceMatrix_GetTestResult_WithSourceSpecificTests_MatchesPartialFilename`,
`TraceMatrix_GetTestResult_WithPlainTestNames_MatchesAllSources`,
`TraceMatrix_GetTestResult_WithMixedTestNames_MatchesAppropriately`, and
`TraceMatrix_GetTestResult_WithMixedFilterAndPlainReferences_MatchesBoth`.

**Test Name Matching**: Tests verify that a test link may name a test at any specificity with either
separator, with and without a source filter, for every fixture (Test Fixtures above). Positive links are
`Method`, `Class.Method`, `Class::Method`, `Namespace.Class.Method`, `Namespace::Class::Method`, and
the two mixed-separator forms; each must find exactly one passing execution and satisfy a requirement.
Non-matching links (a partial class segment, another class, another namespace, an extra leading
segment, a different case, a skipped class, an empty leading or middle segment) must find nothing. A
method that exists in two classes is aggregated by the bare link and isolated by a qualified link, a
failure in one class fails the bare link, and the same test in two files aggregates unless a source
selects one. Native C++ names (global, nested, and one-level namespaces), module-level pytest tests,
results without a class name, results whose name repeats part of the class path (class
`Demo.Shop.CartTests` with name `CartTests.Cart_Total_SumsItems`: the repeated segments are counted
once, so the fully qualified link matches, and a link that repeats them does not), and link text as the
key of `GetAllTestResults` are covered separately.
Parameterized results are verified per producer: bare method names aggregate theory rows for xUnit,
argument lists must be spelled for NUnit, MSTest and the JUnit logger, dots inside arguments and
pytest labels are never split, and the namespace and class may be added in front. A table of links
identical to the name a producer records (with or without a source) pins their counts. This scenario
is tested by
`TraceMatrix_GetTestResult_LinkAtAnySpecificity_MatchesAllProducers`,
`TraceMatrix_GetTestResult_LinkWithSourceFilter_MatchesAllProducers`,
`TraceMatrix_GetTestResult_LinkWithOtherSource_NotExecuted`,
`TraceMatrix_GetTestResult_QualifiedLinkWithSource_SelectsNamedFileOnly`,
`TraceMatrix_GetTestResult_NonMatchingLink_NotExecuted`,
`TraceMatrix_GetTestResult_MethodInTwoClasses_BareAggregatesQualifiedIsolates`,
`TraceMatrix_GetTestResult_MethodFailingInOneClass_BareLinkUnsatisfied`,
`TraceMatrix_GetTestResult_SameTestInTwoFiles_AggregatesAndSourceSelects`,
`TraceMatrix_GetAllTestResults_QualifiedLinks_UseLinkTextAsKey`,
`TraceMatrix_GetTestResult_ResultWithoutClassName_MatchesByNameOnly`,
`TraceMatrix_GetTestResult_CppNamespaces_MatchesTrailingSegments`,
`TraceMatrix_GetTestResult_PytestModuleLevelTest_MatchesModulePath`,
`TraceMatrix_GetTestResult_NamePartlyRepeatsClassPath_MatchesFullyQualifiedLink`,
`TraceMatrix_GetTestResult_ParameterizedNames_ArgumentsStayInLastSegment`, and
`TraceMatrix_GetTestResult_LinkIdenticalToRecordedName_ReturnsRecordedCounts`.

**Export**: Tests verify Markdown trace matrix export for simple matrices, matrices with failed
tests, matrices with no tests, matrices with not-executed tests, custom heading depth, tag
filtering, child requirements, tag-filtered counts and unsatisfied requirement retrieval, the
optional Title column, and zero-width-space soft-break insertion for identifier-like values.
This scenario is tested by `TraceMatrix_Export_SimpleTraceMatrix_CreatesMarkdownFile`,
`TraceMatrix_Export_WithFailedTests_ShowsFailures`,
`TraceMatrix_Export_WithNoTests_ShowsNotSatisfied`,
`TraceMatrix_Export_WithNotExecutedTests_ShowsNotExecuted`,
`TraceMatrix_Export_WithCustomDepth_UsesCorrectHeaderLevel`,
`TraceMatrix_Export_WithFilterTags_ExportsOnlyMatchingRequirements`,
`TraceMatrix_Export_WithChildRequirements_ConsidersChildTests`,
`TraceMatrix_CalculateSatisfiedRequirements_WithFilterTags_CountsOnlyMatchingRequirements`,
`TraceMatrix_GetUnsatisfiedRequirements_WithFilterTags_ReturnsOnlyMatchingRequirements`,
`TraceMatrix_Export_WithIncludeTitlesFalse_OmitsTitleColumn`,
`TraceMatrix_Export_WithIncludeTitlesTrue_AddsTitleColumn`,
`TraceMatrix_Export_IdentifierWithHyphensAndUnderscores_InsertsSoftBreaks`,
`TraceMatrix_Export_TitleWithHyphensAndUnderscores_InsertsSoftBreaksInTitleColumn`,
`TraceMatrix_Export_TitleWithPipeCharacter_EscapesPipeInTitleColumn`, which asserts a literal
pipe character in a requirement title is escaped so it does not corrupt the Title column;
`TraceMatrix_Export_TitleWithEmbeddedLineBreaks_NormalizesToSingleLineCell`, which asserts an
embedded line break in a requirement title is normalized to a single space so the Markdown
table row is not split across multiple lines; and
`TraceMatrix_Export_TitleWithLiteralBackslashPipe_EscapesBackslashBeforePipe`, which asserts a
literal backslash-then-pipe sequence in a requirement title is escaped with the backslash
doubled before the pipe is escaped, so the original sequence round-trips correctly.

**Matrix Output Folder**: Tests verify that `Export` writes the trace matrix into a folder that
does not exist yet, creating it. This scenario is tested by
`TraceMatrix_Export_MissingFolder_CreatesFolderAndFile`.

#### Requirements Coverage

Each entry gives the requirement, its scenario in parentheses, and the test methods that verify it.

- `ReqStream-Test-ResultFiles` (Constructor Scenario): `TraceMatrix_Constructor_WithNoFiles_CreatesEmptyMatrix`
- `ReqStream-Test-ResultFiles` (Constructor Scenario): `TraceMatrix_Constructor_MissingFile_ThrowsFileNotFoundException`
- `ReqStream-Test-ResultFiles` (Constructor Scenario): `TraceMatrix_Constructor_WithMultipleFiles_AggregatesResults`
- `ReqStream-Test-ChildRequirements` (Export Scenario): `TraceMatrix_Export_WithChildRequirements_ConsidersChildTests`
- `ReqStream-Test-TrxFormat` (Constructor Scenario): `TraceMatrix_Constructor_WithTrxFile_ParsesCorrectly`
- `ReqStream-Test-TrxFormat` (Constructor Scenario): `TraceMatrix_Constructor_WithFailedTests_TracksFailures`
- `ReqStream-Test-JUnitFormat` (Constructor Scenario): `TraceMatrix_Constructor_WithJUnitFile_ParsesCorrectly`
- `ReqStream-Test-JUnitFormat` (Constructor Scenario): `TraceMatrix_Constructor_WithJUnitFailedTests_TracksFailures`
- `ReqStream-Test-MixedFormats` (Constructor Scenario): `TraceMatrix_Constructor_WithMixedFormats_ProcessesBoth`
- `ReqStream-Test-SourceFiltering` (Test Result Retrieval Scenario):
  `TraceMatrix_GetTestResult_WithSourceSpecificTests_MatchesCorrectly`
- `ReqStream-Test-SourceFiltering` (Test Result Retrieval Scenario):
  `TraceMatrix_GetTestResult_WithSourceSpecificTests_DoesNotMatchOtherSources`
- `ReqStream-Test-SourceFiltering` (Test Result Retrieval Scenario):
  `TraceMatrix_GetTestResult_WithMultipleSourceSpecifiers_MatchesAllRequirements`
- `ReqStream-Test-CaseInsensitive` (Test Result Retrieval Scenario):
  `TraceMatrix_GetTestResult_WithSourceSpecificTests_IsCaseInsensitive`
- `ReqStream-Test-PartialFilenames` (Test Result Retrieval Scenario):
  `TraceMatrix_GetTestResult_WithSourceSpecificTests_MatchesPartialFilename`
- `ReqStream-Test-PlainTestNames` (Test Result Retrieval Scenario):
  `TraceMatrix_GetTestResult_WithPlainTestNames_MatchesAllSources`
- `ReqStream-Test-MixedTestNames` (Test Result Retrieval Scenario):
  `TraceMatrix_GetTestResult_WithMixedTestNames_MatchesAppropriately`
- `ReqStream-Test-MultipleRequirements` (Test Result Retrieval Scenario):
  `TraceMatrix_GetTestResult_WithMixedFilterAndPlainReferences_MatchesBoth`
- `ReqStream-Test-QualifiedNames` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_LinkAtAnySpecificity_MatchesAllProducers`
- `ReqStream-Test-QualifiedNames` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_CppNamespaces_MatchesTrailingSegments`
- `ReqStream-Test-QualifiedNames` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_PytestModuleLevelTest_MatchesModulePath`
- `ReqStream-Test-QualifiedNames` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_ResultWithoutClassName_MatchesByNameOnly`
- `ReqStream-Test-EquivalentSeparators` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_LinkAtAnySpecificity_MatchesAllProducers`
- `ReqStream-Test-EquivalentSeparators` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_CppNamespaces_MatchesTrailingSegments`
- `ReqStream-Test-OverlappingClassPath` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_NamePartlyRepeatsClassPath_MatchesFullyQualifiedLink`
- `ReqStream-Test-RecordedNameMatching` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_LinkIdenticalToRecordedName_ReturnsRecordedCounts`
- `ReqStream-Test-LinkTextResultKeys` (Test Name Matching Scenario):
  `TraceMatrix_GetAllTestResults_QualifiedLinks_UseLinkTextAsKey`
- `ReqStream-Test-QualifiedSourceFilter` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_LinkWithSourceFilter_MatchesAllProducers`
- `ReqStream-Test-QualifiedSourceFilter` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_LinkWithOtherSource_NotExecuted`
- `ReqStream-Test-QualifiedSourceFilter` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_QualifiedLinkWithSource_SelectsNamedFileOnly`
- `ReqStream-Test-WholeSegmentMatching` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_NonMatchingLink_NotExecuted`
- `ReqStream-Test-QualifiedNameAggregation` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_MethodInTwoClasses_BareAggregatesQualifiedIsolates`
- `ReqStream-Test-QualifiedNameAggregation` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_SameTestInTwoFiles_AggregatesAndSourceSelects`
- `ReqStream-Test-AggregatedFailure` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_MethodFailingInOneClass_BareLinkUnsatisfied`
- `ReqStream-Test-ParameterizedNames` (Test Name Matching Scenario):
  `TraceMatrix_GetTestResult_ParameterizedNames_ArgumentsStayInLastSegment`
- `ReqStream-Report-TraceMatrix` (Export Scenario): `TraceMatrix_Export_SimpleTraceMatrix_CreatesMarkdownFile`
- `ReqStream-Report-TraceMatrix` (Export Scenario): `TraceMatrix_Export_WithFailedTests_ShowsFailures`
- `ReqStream-Report-TraceMatrix` (Export Scenario): `TraceMatrix_Export_WithNoTests_ShowsNotSatisfied`
- `ReqStream-Report-TraceMatrix` (Export Scenario): `TraceMatrix_Export_WithNotExecutedTests_ShowsNotExecuted`
- `ReqStream-Report-TraceMatrixDepth` (Export Scenario): `TraceMatrix_Export_WithCustomDepth_UsesCorrectHeaderLevel`
- `ReqStream-Report-TagFiltering` (Export Scenario): `TraceMatrix_Export_WithFilterTags_ExportsOnlyMatchingRequirements`
- `ReqStream-Report-TagFiltering` (Export Scenario):
  `TraceMatrix_CalculateSatisfiedRequirements_WithFilterTags_CountsOnlyMatchingRequirements`
- `ReqStream-Report-TagFiltering` (Export Scenario):
  `TraceMatrix_GetUnsatisfiedRequirements_WithFilterTags_ReturnsOnlyMatchingRequirements`
- `ReqStream-Report-TraceMatrixTitles` (Export Scenario): `TraceMatrix_Export_WithIncludeTitlesTrue_AddsTitleColumn`
- `ReqStream-Report-TraceMatrixTitles` (Export Scenario): `TraceMatrix_Export_WithIncludeTitlesFalse_OmitsTitleColumn`
- `ReqStream-Report-TraceMatrixOutputFolder` (Matrix Output Folder Scenario):
  `TraceMatrix_Export_MissingFolder_CreatesFolderAndFile`

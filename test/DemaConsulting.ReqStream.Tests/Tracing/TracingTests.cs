// Copyright (c) 2026 DEMA Consulting
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.ReqStream.Modeling;
using DemaConsulting.ReqStream.Tracing;
using DemaConsulting.ReqStream.Utilities;
using DemaConsulting.TestResults;
using DemaConsulting.TestResults.IO;
using TestResult = DemaConsulting.TestResults.TestResult;

namespace DemaConsulting.ReqStream.Tests.Tracing;

/// <summary>
/// Tests for the Tracing subsystem, proving the TraceMatrix class is sufficient to
/// implement the Tracing subsystem requirements.
/// </summary>
public sealed class TracingTests : IDisposable
{
    /// <summary>Temporary directory providing isolated file-system workspace for this test class instance.</summary>
    private readonly TemporaryDirectory _testDirectory = new();

    /// <summary>
    /// Initialize test by creating a temporary test directory.
    /// </summary>
    public TracingTests()
    {

    }

    /// <summary>
    /// Clean up test by deleting the temporary test directory.
    /// </summary>
    public void Dispose()
    {
        _testDirectory.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Test that a TRX results file is loaded and its test results are accessible via the trace matrix.
    /// </summary>
    [Fact]
    public void Tracing_TestResults_TrxFile_LoadsTestResults()
    {
        // Arrange: create a requirements file with one traceable requirement
        var reqFile = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqFile, """
            sections:
              - title: Tracing Test Requirements
                requirements:
                  - id: Tracing-Test-Req1
                    title: The system shall be traced by tests.
                    justification: Tracing test justification.
                    tests:
                      - TracingTest1
            """);
        var loadResult = Requirements.Load(reqFile);
        Assert.NotNull(loadResult.Requirements);

        // Arrange: create a TRX file with a passing test result
        var testResults = new TestResults.TestResults { Name = "TracingRun" };
        testResults.Results.Add(new TestResult
        {
            Name = "TracingTest1",
            ClassName = "TracingTests",
            CodeBase = "Tests.dll",
            Outcome = TestOutcome.Passed,
            Duration = TimeSpan.FromSeconds(1)
        });
        var trxFile = _testDirectory.GetFilePath("results.trx");
        File.WriteAllText(trxFile, TrxSerializer.Serialize(testResults));

        // Act: create a trace matrix loading the TRX file
        var matrix = new TraceMatrix(loadResult.Requirements, trxFile);

        // Assert: the test result was loaded with one pass and zero fails
        var result = matrix.GetTestResult("TracingTest1");
        Assert.Equal(1, result.Passes);
        Assert.Equal(0, result.Fails);
    }

    /// <summary>
    /// Test that a JUnit XML results file is loaded and its test results are accessible via the trace matrix.
    /// </summary>
    [Fact]
    public void Tracing_TestResults_JUnitFile_LoadsTestResults()
    {
        // Arrange: create a requirements file with one traceable requirement
        var reqFile = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqFile, """
            sections:
              - title: Tracing Test Requirements
                requirements:
                  - id: Tracing-Test-Req2
                    title: The system shall be traced by JUnit tests.
                    justification: Tracing JUnit test justification.
                    tests:
                      - TracingJUnitTest1
            """);
        var loadResult = Requirements.Load(reqFile);
        Assert.NotNull(loadResult.Requirements);

        // Arrange: create a JUnit XML file with a passing test result
        var testResults = new TestResults.TestResults { Name = "TracingJUnitRun" };
        testResults.Results.Add(new TestResult
        {
            Name = "TracingJUnitTest1",
            ClassName = "TracingTests",
            CodeBase = "Tests.dll",
            Outcome = TestOutcome.Passed,
            Duration = TimeSpan.FromSeconds(1)
        });
        var junitFile = _testDirectory.GetFilePath("results.xml");
        File.WriteAllText(junitFile, JUnitSerializer.Serialize(testResults));

        // Act: create a trace matrix loading the JUnit XML file
        var matrix = new TraceMatrix(loadResult.Requirements, junitFile);

        // Assert: the test result was loaded with one pass and zero fails
        var result = matrix.GetTestResult("TracingJUnitTest1");
        Assert.Equal(1, result.Passes);
        Assert.Equal(0, result.Fails);
    }

    /// <summary>
    /// Test that all requirements are satisfied when every required test has a passing result.
    /// </summary>
    [Fact]
    public void Tracing_Coverage_WithPassingTests_AllRequirementsSatisfied()
    {
        // Arrange: create a requirements file with one requirement to be satisfied
        var reqFile = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqFile, """
            sections:
              - title: Enforcement Test Requirements
                requirements:
                  - id: Tracing-Enforce-Req1
                    title: The system shall be verified by a passing test.
                    justification: Enforcement test justification.
                    tests:
                      - EnforcementTest1
            """);
        var loadResult = Requirements.Load(reqFile);
        Assert.NotNull(loadResult.Requirements);

        // Arrange: create a TRX file with a passing test result matching the requirement
        var testResults = new TestResults.TestResults { Name = "EnforcementRun" };
        testResults.Results.Add(new TestResult
        {
            Name = "EnforcementTest1",
            ClassName = "EnforcementTests",
            CodeBase = "Tests.dll",
            Outcome = TestOutcome.Passed,
            Duration = TimeSpan.FromSeconds(1)
        });
        var trxFile = _testDirectory.GetFilePath("results.trx");
        File.WriteAllText(trxFile, TrxSerializer.Serialize(testResults));

        // Act: build the trace matrix and check unsatisfied requirements
        var matrix = new TraceMatrix(loadResult.Requirements, trxFile);
        var unsatisfied = matrix.GetUnsatisfiedRequirements();

        // Assert: no unsatisfied requirements
        Assert.Empty(unsatisfied);
    }

    /// <summary>
    /// Test that a requirement is unsatisfied when its required test has no matching result.
    /// </summary>
    [Fact]
    public void Tracing_Coverage_WithMissingTests_RequirementIsUnsatisfied()
    {
        // Arrange: create a requirements file with one requirement whose test will not be present
        var reqFile = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqFile, """
            sections:
              - title: Enforcement Test Requirements
                requirements:
                  - id: Tracing-Enforce-Unsatisfied
                    title: The system shall have an unverified requirement.
                    justification: Enforcement test justification.
                    tests:
                      - MissingTest1
            """);
        var loadResult = Requirements.Load(reqFile);
        Assert.NotNull(loadResult.Requirements);

        // Arrange: create a TRX file with no test results (empty run)
        var testResults = new TestResults.TestResults { Name = "EmptyRun" };
        var trxFile = _testDirectory.GetFilePath("empty.trx");
        File.WriteAllText(trxFile, TrxSerializer.Serialize(testResults));

        // Act: build the trace matrix and check unsatisfied requirements
        var matrix = new TraceMatrix(loadResult.Requirements, trxFile);
        var unsatisfied = matrix.GetUnsatisfiedRequirements();

        // Assert: the requirement is listed as unsatisfied
        Assert.Single(unsatisfied);
        Assert.Contains("Tracing-Enforce-Unsatisfied", unsatisfied);
    }

    /// <summary>
    /// Test that constructing a TraceMatrix with a non-existent file path throws FileNotFoundException.
    /// </summary>
    [Fact]
    public void Tracing_FileLoading_NonExistentFile_ThrowsFileNotFoundException()
    {
        // Arrange: create a requirements object and a path to a file that does not exist
        var reqFile = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqFile, """
            sections:
              - title: Error Test Requirements
                requirements:
                  - id: Tracing-Error-Req1
                    title: The system shall handle missing result files.
                    justification: Error handling test justification.
                    tests:
                      - ErrorTest1
            """);
        var loadResult = Requirements.Load(reqFile);
        Assert.NotNull(loadResult.Requirements);
        var missingFile = _testDirectory.GetFilePath("does-not-exist.trx");

        // Act and Assert: constructing a TraceMatrix with a missing file throws FileNotFoundException
        Assert.Throws<FileNotFoundException>(() =>
            _ = new TraceMatrix(loadResult.Requirements, missingFile));
    }

    /// <summary>
    /// Test that constructing a TraceMatrix with a malformed result file throws InvalidOperationException
    /// containing the offending file path in the message.
    /// </summary>
    [Fact]
    public void Tracing_FileLoading_MalformedFile_ThrowsInvalidOperationException()
    {
        // Arrange: create a requirements object and a file with invalid (non-XML) content
        var reqFile = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqFile, """
            sections:
              - title: Error Test Requirements
                requirements:
                  - id: Tracing-Error-Req2
                    title: The system shall handle malformed result files.
                    justification: Error handling test justification.
                    tests:
                      - ErrorTest2
            """);
        var loadResult = Requirements.Load(reqFile);
        Assert.NotNull(loadResult.Requirements);
        var malformedFile = _testDirectory.GetFilePath("malformed.trx");
        File.WriteAllText(malformedFile, "this is not valid xml or json content @@##!!");

        // Act and Assert: constructing a TraceMatrix with a malformed file throws InvalidOperationException
        // with the offending path in the message
        var ex = Assert.Throws<InvalidOperationException>(() =>
            _ = new TraceMatrix(loadResult.Requirements, malformedFile));
        Assert.Contains(malformedFile, ex.Message);
    }

    /// <summary>
    /// Test that the Tracing subsystem exports a trace matrix report to a Markdown file.
    /// </summary>
    [Fact]
    public void Tracing_Reporting_SimpleMatrix_CreatesMarkdownFile()
    {
        // Arrange: create a requirements file with one traceable requirement
        var reqFile = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqFile, """
            sections:
              - title: Reporting Test Requirements
                requirements:
                  - id: Tracing-Report-Req1
                    title: The system shall be verified by a passing test.
                    justification: Reporting test justification.
                    tests:
                      - Tracing_Reporting_Test1
            """);
        var loadResult = Requirements.Load(reqFile);
        Assert.NotNull(loadResult.Requirements);

        // Arrange: create a TRX file with a passing test result
        var testResults = new TestResults.TestResults { Name = "ReportingRun" };
        testResults.Results.Add(new TestResult
        {
            Name = "Tracing_Reporting_Test1",
            ClassName = "TracingTests",
            CodeBase = "Tests.dll",
            Outcome = TestOutcome.Passed,
            Duration = TimeSpan.FromSeconds(1)
        });
        var trxFile = _testDirectory.GetFilePath("results.trx");
        File.WriteAllText(trxFile, TrxSerializer.Serialize(testResults));

        // Act: build the trace matrix and export the report
        var matrix = new TraceMatrix(loadResult.Requirements, trxFile);
        var mdFile = _testDirectory.GetFilePath("trace-matrix.md");
        matrix.Export(mdFile);

        // Assert: the Markdown report file exists and contains required sections
        Assert.True(File.Exists(mdFile));
        var content = File.ReadAllText(mdFile);
        Assert.Contains("# Summary", content);
        Assert.Contains("1 of 1 requirements are satisfied with tests.", content);
        Assert.Contains("# Requirements", content);
        Assert.Contains("# Testing", content);
    }

    /// <summary>
    /// Test that the Tracing subsystem satisfies requirements whose test links name a native C++ test
    /// (TRX) and a managed test (JUnit) at every specificity, with either separator.
    /// </summary>
    [Fact]
    public void Tracing_TestNameMatching_QualifiedLinks_SatisfyRequirements()
    {
        // Arrange: create one requirement per link form; the C++ test is reported as Ns::Class::Method
        // under class Ns.Class, the managed test as a bare method under a dotted class name
        var links = new[]
        {
            "MyMethod",
            "MyClass::MyMethod",
            "MyNs::MyClass::MyMethod",
            "MyNs.MyClass.MyMethod",
            "Cart_Total_SumsItems",
            "CartTests.Cart_Total_SumsItems",
            "Demo.Shop.CartTests.Cart_Total_SumsItems",
            "Demo::Shop.CartTests::Cart_Total_SumsItems"
        };
        var requirementLines = links.Select((link, index) => $"""
                  - id: Tracing-Name-Req{index}
                    title: The system shall be verified by {link}.
                    justification: Name matching test justification.
                    tests:
                      - "{link}"
            """);
        var reqFile = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqFile,
            "sections:\n  - title: Name Matching Requirements\n    requirements:\n" +
            string.Join("\n", requirementLines));
        var loadResult = Requirements.Load(reqFile);
        Assert.NotNull(loadResult.Requirements);

        // Arrange: create a TRX file for the C++ result and a JUnit file for the managed result
        var cppResults = new TestResults.TestResults { Name = "CppRun" };
        cppResults.Results.Add(new TestResult
        {
            Name = "MyNs::MyClass::MyMethod",
            ClassName = "MyNs.MyClass",
            CodeBase = "CppTests.dll",
            Outcome = TestOutcome.Passed,
            Duration = TimeSpan.FromSeconds(1)
        });
        var cppFile = _testDirectory.GetFilePath("cpp.trx");
        File.WriteAllText(cppFile, TrxSerializer.Serialize(cppResults));

        var managedResults = new TestResults.TestResults { Name = "ManagedRun" };
        managedResults.Results.Add(new TestResult
        {
            Name = "Cart_Total_SumsItems",
            ClassName = "Demo.Shop.CartTests",
            CodeBase = "Tests.dll",
            Outcome = TestOutcome.Passed,
            Duration = TimeSpan.FromSeconds(1)
        });
        var managedFile = _testDirectory.GetFilePath("managed.xml");
        File.WriteAllText(managedFile, JUnitSerializer.Serialize(managedResults));

        // Act: build the trace matrix over both files
        var matrix = new TraceMatrix(loadResult.Requirements, cppFile, managedFile);
        var (satisfied, total) = matrix.CalculateSatisfiedRequirements();

        // Assert: every requirement is satisfied
        Assert.Equal(links.Length, total);
        Assert.Equal(links.Length, satisfied);
        Assert.Empty(matrix.GetUnsatisfiedRequirements());
    }

    /// <summary>
    /// Test that the Tracing subsystem leaves a requirement unsatisfied when its link names a namespace
    /// or class that does not match the executed test, so that a qualified link cannot match by accident.
    /// </summary>
    [Fact]
    public void Tracing_TestNameMatching_UnmatchedQualification_LeavesRequirementUnsatisfied()
    {
        // Arrange: create requirements naming the right method under a wrong namespace, a wrong class
        // and a partial class name
        var reqFile = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqFile, """
            sections:
              - title: Name Matching Requirements
                requirements:
                  - id: Tracing-Name-WrongNamespace
                    title: The system shall not match another namespace.
                    justification: Name matching test justification.
                    tests:
                      - Other.MyClass.MyMethod
                  - id: Tracing-Name-WrongClass
                    title: The system shall not match another class.
                    justification: Name matching test justification.
                    tests:
                      - MyNs::OtherClass::MyMethod
                  - id: Tracing-Name-PartialClass
                    title: The system shall not match part of a class name.
                    justification: Name matching test justification.
                    tests:
                      - Class.MyMethod
            """);
        var loadResult = Requirements.Load(reqFile);
        Assert.NotNull(loadResult.Requirements);

        // Arrange: create a TRX file with one passing C++ result
        var cppResults = new TestResults.TestResults { Name = "CppRun" };
        cppResults.Results.Add(new TestResult
        {
            Name = "MyNs::MyClass::MyMethod",
            ClassName = "MyNs.MyClass",
            CodeBase = "CppTests.dll",
            Outcome = TestOutcome.Passed,
            Duration = TimeSpan.FromSeconds(1)
        });
        var cppFile = _testDirectory.GetFilePath("cpp.trx");
        File.WriteAllText(cppFile, TrxSerializer.Serialize(cppResults));

        // Act: build the trace matrix
        var matrix = new TraceMatrix(loadResult.Requirements, cppFile);

        // Assert: no requirement is satisfied
        Assert.Equal((0, 3), matrix.CalculateSatisfiedRequirements());
        Assert.Equal(3, matrix.GetUnsatisfiedRequirements().Count);
    }
}

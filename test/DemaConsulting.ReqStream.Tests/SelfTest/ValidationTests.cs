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

using DemaConsulting.ReqStream.Cli;
using DemaConsulting.ReqStream.SelfTest;
using DemaConsulting.ReqStream.Utilities;

namespace DemaConsulting.ReqStream.Tests.SelfTest;

/// <summary>
/// Unit tests for the Validation class.
/// </summary>
/// <remarks>
/// <c>Validation.Run</c> changes the process-wide current directory, so these tests run in the
/// non-parallel <c>Sequential</c> collection with the other tests that change the console or current directory.
/// </remarks>
[Collection("Sequential")]
public sealed class ValidationTests : IDisposable
{
    /// <summary>Temporary directory providing isolated file-system workspace for this test class instance.</summary>
    private readonly TemporaryDirectory _testDirectory = new();

    /// <summary>
    /// Initialize test by creating a temporary test directory.
    /// </summary>
    public ValidationTests()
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
    /// Test that Run throws ArgumentNullException when context is null.
    /// </summary>
    [Fact]
    public void Validation_Run_WithNullContext_ThrowsArgumentNullException()
    {
        // Arrange - nothing to arrange; null is the input

        // Act + Assert - calling Run with null should throw ArgumentNullException
        Assert.Throws<ArgumentNullException>(() => Validation.Run(null!));
    }

    /// <summary>
    /// Test that Run completes successfully with a silent context and log file.
    /// </summary>
    [Fact]
    public void Validation_Run_WithSilentContext_CompletesSuccessfully()
    {
        // Arrange - create a log file path and a silent context
        var logFile = _testDirectory.GetFilePath("validation.log");

        // Act - run validation and dispose context to flush the log file
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            Validation.Run(context);

            // Validation should succeed with exit code 0
            Assert.Equal(0, context.ExitCode);
        }

        // Assert - log file must exist and contain expected validation output
        Assert.True(File.Exists(logFile), "Log file should exist");
        var logContent = File.ReadAllText(logFile);
        Assert.Contains("DEMA Consulting ReqStream", logContent);
        Assert.Contains("ReqStream Version", logContent);
        Assert.Contains("ReqStream_RequirementsProcessing - Passed", logContent);
        Assert.Contains("ReqStream_TraceMatrix - Passed", logContent);
        Assert.Contains("ReqStream_ReportExport - Passed", logContent);
        Assert.Contains("ReqStream_TagsFiltering - Passed", logContent);
        Assert.Contains("ReqStream_EnforcementMode - Passed", logContent);
        Assert.Contains("ReqStream_OrphanDetection - Passed", logContent);
        Assert.Contains("ReqStream_Lint - Passed", logContent);
        Assert.Contains("Failed: 0", logContent);
    }

    /// <summary>
    /// Test that Run writes a TRX results file when the results path has a .trx extension.
    /// </summary>
    [Fact]
    public void Validation_Run_WithTrxResultsFile_WritesTrxFile()
    {
        // Arrange - create a results file path with .trx extension and a silent context
        var resultsFile = _testDirectory.GetFilePath("validation-results.trx");

        // Act - run validation and dispose context to flush output
        using (var context = Context.Create(["--silent", "--results", resultsFile]))
        {
            Validation.Run(context);

            // Validation should succeed with exit code 0
            Assert.Equal(0, context.ExitCode);
        }

        // Assert - TRX file must exist and contain valid TRX XML content
        Assert.True(File.Exists(resultsFile), "TRX results file should exist");
        var trxContent = File.ReadAllText(resultsFile);
        Assert.StartsWith("<?xml", trxContent);
        Assert.Contains("TestRun", trxContent);
    }

    /// <summary>
    /// Test that Run writes a JUnit XML results file when the results path has a .xml extension.
    /// </summary>
    [Fact]
    public void Validation_Run_WithXmlResultsFile_WritesXmlFile()
    {
        // Arrange - create a results file path with .xml extension and a silent context
        var resultsFile = _testDirectory.GetFilePath("validation-results.xml");

        // Act - run validation and dispose context to flush output
        using (var context = Context.Create(["--silent", "--results", resultsFile]))
        {
            Validation.Run(context);

            // Validation should succeed with exit code 0
            Assert.Equal(0, context.ExitCode);
        }

        // Assert - XML file must exist and contain valid JUnit XML content
        Assert.True(File.Exists(resultsFile), "JUnit XML results file should exist");
        var xmlContent = File.ReadAllText(resultsFile);
        Assert.StartsWith("<?xml", xmlContent);
        Assert.Contains("testsuite", xmlContent);
    }

    /// <summary>
    /// Test that Run reports an error and continues when the results file cannot be written.
    /// </summary>
    [Fact]
    public void Validation_Run_WithUnwritableResultsFile_ReportsError()
    {
        // Arrange: create a directory at the results file path to force a write failure
        var resultsFile = _testDirectory.GetFilePath("unwritable-results.trx");
        Directory.CreateDirectory(resultsFile);
        using var context = Context.Create(["--silent", "--results", resultsFile]);

        // Act: run validation
        Validation.Run(context);

        // Assert: exit code must be 1 indicating the write failure was reported
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    /// Test that Run continues and produces a summary when the results file cannot be written.
    /// </summary>
    [Fact]
    public void Validation_Run_WithUnwritableResultsFile_Continues()
    {
        // Arrange: create a log file to capture output, and a directory at the results path to force a write failure
        var logFile = _testDirectory.GetFilePath("validation-continues.log");
        var resultsFile = _testDirectory.GetFilePath("unwritable-results2.trx");
        Directory.CreateDirectory(resultsFile);

        // Act: run validation with the unwritable results file, capturing output to the log
        using (var context = Context.Create(["--silent", "--log", logFile, "--results", resultsFile]))
        {
            Validation.Run(context);
        }

        // Assert: the summary block is still present in the log despite the write failure
        Assert.True(File.Exists(logFile), "Log file should exist");
        var logContent = File.ReadAllText(logFile);
        Assert.Contains("Total Tests:", logContent);
        Assert.Contains("Passed:", logContent);
        Assert.Contains("Failed:", logContent);
    }

    /// <summary>
    /// Test that Run reports an error when the results file has an unsupported extension.
    /// </summary>
    [Fact]
    public void Validation_Run_WithInvalidResultsExtension_ReportsError()
    {
        // Arrange - create a results file path with an unsupported .invalid extension
        var resultsFile = _testDirectory.GetFilePath("validation-results.invalid");

        // Act - run validation and dispose context to flush output
        using var context = Context.Create(["--silent", "--results", resultsFile]);
        Validation.Run(context);

        // Assert - exit code must be 1 indicating an error was reported for the unsupported format
        Assert.Equal(1, context.ExitCode);
    }

    /// <summary>
    /// Test that every line of the information table printed by a validation run has the same width.
    /// </summary>
    [Fact]
    public void Validation_Run_InformationTable_AllLinesHaveSameWidth()
    {
        // Arrange - a silent context that logs the validation output
        var logFile = _testDirectory.GetFilePath("table-width.log");

        // Act - run validation and dispose the context to flush the log file
        using (var context = Context.Create(["--silent", "--log", logFile]))
        {
            Validation.Run(context);
        }

        // Assert - the header, separator, and every row of the information table have one width
        var tableLines = File.ReadAllLines(logFile)
            .SkipWhile(line => !line.StartsWith("| Information", StringComparison.Ordinal))
            .TakeWhile(line => line.StartsWith('|'))
            .ToList();
        Assert.Equal(7, tableLines.Count);
        Assert.All(tableLines, line => Assert.Equal(tableLines[0].Length, line.Length));
    }

    /// <summary>
    /// Test that the information table keeps one width when a name or value is longer than its column minimum.
    /// </summary>
    [Fact]
    public void Validation_FormatInformationTable_LongEntries_AllLinesHaveSameWidth()
    {
        // Arrange - one long name and one value longer than the 50-character minimum
        (string Name, string Value)[] rows =
        [
            ("Short", "value"),
            ("A Name Longer Than The Column", new string('x', 80))
        ];

        // Act - format the table
        var lines = Validation.FormatInformationTable(rows);

        // Assert - header, separator, and both rows share one width, wide enough for the long value
        Assert.Equal(4, lines.Count);
        Assert.All(lines, line => Assert.Equal(lines[0].Length, line.Length));
        Assert.StartsWith("| :", lines[1]);
        Assert.Contains(new string('x', 80), lines[3]);
    }

    /// <summary>
    /// Test that a results file in a folder that does not exist is written, creating the folder.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFileInMissingFolder_WritesFile()
    {
        // Arrange - a results path two folders below the test directory, neither of which exists
        var resultsFile = Path.Combine(_testDirectory.DirectoryPath, "out", "nested", "results.trx");

        // Act - run validation
        using (var context = Context.Create(["--silent", "--results", resultsFile]))
        {
            Validation.Run(context);

            // Validation should succeed with exit code 0
            Assert.Equal(0, context.ExitCode);
        }

        // Assert - the results file was written into the created folder
        Assert.True(File.Exists(resultsFile));
    }

    /// <summary>
    /// Test that a results file whose folder is blocked by an existing file reports an error.
    /// </summary>
    [Fact]
    public void Validation_Run_WithResultsFolderBlockedByFile_ReportsError()
    {
        // Arrange - a results path whose parent folder is an existing file, and a log to capture output
        var blockingFile = _testDirectory.GetFilePath("blocking-file");
        File.WriteAllText(blockingFile, "not a folder");
        var resultsFile = Path.Combine(blockingFile, "results.trx");
        var logFile = _testDirectory.GetFilePath("blocked-results.log");

        // Act - run validation
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", logFile, "--results", resultsFile]))
        {
            Validation.Run(context);
            exitCode = context.ExitCode;
        }

        // Assert - the failure is reported as an error with exit code 1
        Assert.Equal(1, exitCode);
        Assert.Contains("Error: Failed to write results file:", File.ReadAllText(logFile));
    }
}

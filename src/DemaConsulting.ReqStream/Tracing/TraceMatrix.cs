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

using System.Text;
using DemaConsulting.ReqStream.Modeling;
using DemaConsulting.ReqStream.Utilities;
using DemaConsulting.TestResults;
using DemaConsulting.TestResults.IO;

namespace DemaConsulting.ReqStream.Tracing;

/// <summary>
///     Represents test metrics for a single test execution.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="TestMetrics"/> is an immutable record because metrics are computed once
///         from a test result file and never modified afterwards; immutability prevents accidental
///         mutation during aggregation and makes the type safe to share across threads without
///         synchronization.
///     </para>
///     <para>
///         The default instance <c>TestMetrics(0, 0)</c> is the intentional safe-return value for
///         tests that have no recorded executions. Callers receive a valid, non-null object regardless
///         of whether the test name was found, eliminating null-checks at every call site.
///     </para>
/// </remarks>
/// <param name="Passes">Number of passes in the file matching the test name.</param>
/// <param name="Fails">Number of fails in the file matching the test name.</param>
public record TestMetrics(int Passes, int Fails)
{
    /// <summary>
    ///     Gets the total number of executions (passes + fails).
    /// </summary>
    public int Executed => Passes + Fails;

    /// <summary>
    ///     Gets a value indicating whether all executions passed (no failures).
    /// </summary>
    public bool AllPassed => Fails == 0 && Executed > 0;
}

/// <summary>
///     Represents a single test execution from a specific test result file.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="TestExecution"/> is an immutable record because each instance represents a
///         single captured observation from a parsed test result file; the data must not change once
///         created so that aggregation across multiple files remains deterministic and thread-safe
///         without synchronization.
///     </para>
///     <para>
///         <see cref="FileBaseName"/> is stored as a plain <see cref="string"/> (rather than a
///         normalized or lower-cased form) so that the original casing is preserved for display
///         purposes. Case-insensitive substring matching is applied at the point of comparison in
///         <see cref="TraceMatrix.GetTestResult"/> using
///         <see cref="string.Contains(string, StringComparison)"/> with
///         <see cref="StringComparison.OrdinalIgnoreCase"/>, keeping the invariant simple and
///         letting the record remain a pure data carrier.
///     </para>
///     <para>
///         Invariants: <see cref="FileBaseName"/> and <see cref="Name"/> are non-null non-empty
///         strings set at construction; <see cref="Metrics"/> is a non-null <see cref="TestMetrics"/>
///         instance.
///     </para>
/// </remarks>
/// <param name="FileBaseName">The base name of the test file (without extension).</param>
/// <param name="Name">
///     The qualified test name: the result's class name and test name joined with <c>'.'</c>
///     (for example <c>MyNs.MyClass.MyMethod</c>). The test name is not repeated when it already
///     starts with the class path (native C++ results report <c>MyNs::MyClass::MyMethod</c>).
/// </param>
/// <param name="Metrics">The test metrics (passes and fails).</param>
public record TestExecution(string FileBaseName, string Name, TestMetrics Metrics);

/// <summary>
///     Represents a traceability matrix that maps test results to requirements.
///     Supports TRX and JUnit test result formats.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="TraceMatrix"/> follows a construction-then-read two-phase lifecycle.
///         The constructor is the only mutating phase: it parses every supplied test result file
///         and populates <c>_testExecutions</c>. Once the constructor returns, the instance is
///         effectively frozen — all public query methods (<see cref="GetTestResult"/>,
///         <see cref="GetAllTestResults"/>, <see cref="CalculateSatisfiedRequirements(System.Collections.Generic.HashSet{string}?)"/>,
///         <see cref="GetUnsatisfiedRequirements"/>, and <see cref="Export(string,int,HashSet{string}?,bool)"/>) are read-only and
///         do not modify any state.
///     </para>
///     <para>
///         Thread-safety contract: concurrent calls to any combination of the read-only query
///         methods after construction are safe without additional synchronization. The constructor
///         itself is not thread-safe; callers must ensure construction completes on a single thread
///         before sharing the instance across threads.
///     </para>
/// </remarks>
public class TraceMatrix
{
    /// <summary>
    ///     Separator used to join name segments into an aggregation key; a control character that
    ///     cannot occur in a test or class name, so two different segment lists never share a key.
    /// </summary>
    private const char SegmentKeySeparator = '\u001F';

    /// <summary>
    ///     Dictionary mapping the last segment of each qualified test name to the executions that
    ///     end with it, from all classes and files.
    /// </summary>
    /// <remarks>
    ///     Indexing by the last segment keeps a lookup cheap: a link is split into segments, the
    ///     candidates sharing its last segment are fetched, and only those are compared segment by
    ///     segment against the link.
    /// </remarks>
    private readonly Dictionary<string, List<QualifiedExecution>> _testExecutions = [];

    /// <summary>
    ///     A test execution together with the name segments of its qualified name.
    /// </summary>
    /// <param name="Segments">The qualified name split into whole segments (see <c>SplitName</c>).</param>
    /// <param name="Execution">The execution recorded for the qualified name in one file.</param>
    private sealed record QualifiedExecution(string[] Segments, TestExecution Execution);

    /// <summary>
    ///     The requirements object used to build this trace matrix.
    /// </summary>
    private readonly Requirements _requirements;

    /// <summary>
    ///     Initializes a new instance of the TraceMatrix class.
    /// </summary>
    /// <param name="requirements">The requirements containing test mappings.</param>
    /// <param name="testResultFiles">Paths to test result files (TRX or JUnit format).</param>
    /// <exception cref="ArgumentNullException">Thrown when requirements is null.</exception>
    /// <exception cref="FileNotFoundException">Thrown when a test result file does not exist.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a test result file cannot be parsed
    /// (malformed TRX or JUnit XML). The message includes the file path; the inner exception contains
    /// the parse failure.</exception>
    public TraceMatrix(Requirements requirements, params string[] testResultFiles)
    {
        ArgumentNullException.ThrowIfNull(requirements);

        _requirements = requirements;

        // Process each test result file
        foreach (var filePath in testResultFiles)
        {
            ProcessTestResultFile(filePath);
        }
    }

    /// <summary>
    ///     Gets the test metrics for a specific test name.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         When <paramref name="testName"/> contains a <c>'@'</c> separator (not at position 0 or
    ///         end), source-specific filtering is applied: the part before <c>'@'</c> is matched
    ///         case-insensitively using <see cref="string.Contains(string, StringComparison)"/> against
    ///         each <see cref="TestExecution.FileBaseName"/>. <c>Contains</c> is used rather than exact
    ///         equality so that a partial qualifier such as <c>ubuntu</c> matches a file named
    ///         <c>ubuntu-results</c> without requiring the caller to know the full file name.
    ///     </para>
    ///     <para>
    ///         The test name may be given at any specificity: <c>Method</c>, <c>Class.Method</c>,
    ///         <c>Class::Method</c>, <c>Namespace.Class.Method</c>, <c>Namespace::Class::Method</c> or
    ///         any depth and mix of <c>'.'</c> and <c>"::"</c>. It matches a result when its segments
    ///         equal the trailing whole segments of that result's qualified name (class name plus
    ///         test name), compared case-sensitively. A link that matches results in several classes
    ///         or files aggregates all of them, so a single failure makes the link fail; no warning
    ///         is raised.
    ///     </para>
    ///     <para>
    ///         When the test name is not found, the method returns <c>TestMetrics(0, 0)</c>. This
    ///         safe-return contract means callers never need to null-check the result; a 0/0 metric
    ///         correctly propagates as "not executed" through <see cref="TestMetrics.AllPassed"/> and
    ///         <see cref="IsRequirementSatisfied"/>.
    ///     </para>
    /// </remarks>
    /// <param name="testName">The name of the test (may include source filter as "source@testname").</param>
    /// <returns>The TestMetrics for the test (returns 0/0 if the test was not found).</returns>
    public TestMetrics GetTestResult(string testName)
    {
        var executions = FindTestExecutions(testName);
        if (executions.Count == 0)
        {
            return new TestMetrics(0, 0);
        }

        // Aggregate executions into a single metrics
        var totalPasses = executions.Sum(e => e.Metrics.Passes);
        var totalFails = executions.Sum(e => e.Metrics.Fails);
        return new TestMetrics(totalPasses, totalFails);
    }

    /// <summary>
    ///     Gets all test metrics for tests referenced in requirements.
    /// </summary>
    /// <returns>
    ///     A read-only dictionary mapping test names to their aggregated <see cref="TestMetrics"/>.
    ///     Only tests that are directly referenced by at least one requirement in the
    ///     <see cref="Requirements"/> tree are included. Tests referenced by requirements but
    ///     with <see cref="TestMetrics.Executed"/> equal to zero (i.e., not present in any loaded
    ///     test-result file) are excluded.
    /// </returns>
    public IReadOnlyDictionary<string, TestMetrics> GetAllTestResults()
    {
        // Build dictionary of all test results from required tests in the requirements
        var results = new Dictionary<string, TestMetrics>();
        var requiredTests = new HashSet<string>();
        CollectRequiredTestNames(_requirements, requiredTests);

        foreach (var testName in requiredTests)
        {
            var result = GetTestResult(testName);
            // Only include tests that have been executed
            if (result.Executed > 0)
            {
                results[testName] = result;
            }
        }

        return results;
    }

    /// <summary>
    ///     Collects all test names from the requirements tree.
    /// </summary>
    /// <param name="section">The section to search for tests.</param>
    /// <param name="testNames">The set to add test names to.</param>
    private static void CollectRequiredTestNames(Section section, HashSet<string> testNames)
    {
        // Collect tests from requirements in this section
        foreach (var test in section.Requirements.SelectMany(requirement => requirement.Tests))
        {
            testNames.Add(test);
        }

        // Recursively collect tests from child sections
        foreach (var childSection in section.Sections)
        {
            CollectRequiredTestNames(childSection, testNames);
        }
    }

    /// <summary>
    ///     Finds test executions for the given test name, optionally filtered by test source.
    /// </summary>
    /// <remarks>
    ///     The name is matched by whole trailing segments rather than by text so that
    ///     <c>Class.Method</c> never matches <c>MyClass.Method</c>, and so that a link works
    ///     whatever separator style (<c>'.'</c> or <c>"::"</c>) the test framework reports.
    /// </remarks>
    /// <param name="testName">The test name (may include source filter as "source@testname").</param>
    /// <returns>A list of matching test executions.</returns>
    private List<TestExecution> FindTestExecutions(string testName)
    {
        // Parse test name to extract optional source filter
        var (sourceFilter, actualTestName) = ParseTestName(testName);

        // Split the link into segments and fetch the candidates sharing its last segment
        var linkSegments = SplitName(actualTestName);
        if (!_testExecutions.TryGetValue(linkSegments[^1], out var candidates))
        {
            return [];
        }

        // Keep the candidates whose qualified name ends with every segment of the link
        var matches = candidates
            .Where(c => EndsWithSegments(c.Segments, linkSegments))
            .Select(c => c.Execution);

        // Filter executions by source when a source filter was given
        if (sourceFilter != null)
        {
            matches = matches.Where(e => e.FileBaseName.Contains(sourceFilter, StringComparison.OrdinalIgnoreCase));
        }

        return matches.ToList();
    }

    /// <summary>
    ///     Determines whether a qualified name ends with all segments of a link.
    /// </summary>
    /// <param name="qualifiedSegments">The segments of the result's qualified name.</param>
    /// <param name="linkSegments">The segments of the requirement's test link.</param>
    /// <returns>
    ///     <c>true</c> when the link has no more segments than the name and its segments equal the last
    ///     segments of the name, compared case-sensitively; otherwise <c>false</c>.
    /// </returns>
    private static bool EndsWithSegments(string[] qualifiedSegments, string[] linkSegments)
    {
        // A link cannot be more specific than the name it is matched against
        var offset = qualifiedSegments.Length - linkSegments.Length;
        if (offset < 0)
        {
            return false;
        }

        // Compare the trailing segments one for one (contiguous, whole segments)
        for (var i = 0; i < linkSegments.Length; i++)
        {
            if (!string.Equals(qualifiedSegments[offset + i], linkSegments[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Splits a class or test name into whole segments, treating <c>'.'</c> and <c>"::"</c> as
    ///     the same separator.
    /// </summary>
    /// <remarks>
    ///     Only the part before the first <c>'('</c> or <c>'['</c> is split. What follows is a
    ///     parameter list or parameterized-test label (NUnit <c>Name(1,"a.b")</c>, pytest
    ///     <c>name[a.b]</c>), which may legitimately contain dots, so it is appended unchanged to the
    ///     final segment. Empty segments are kept: a name splits identically whether it is a link or a
    ///     result name, so a link equal to a result's <c>Name</c> always matches that result and no link
    ///     that matched before the segment-based matching was introduced stops matching.
    /// </remarks>
    /// <param name="name">The class or test name to split.</param>
    /// <returns>The segments, never empty.</returns>
    private static string[] SplitName(string name)
    {
        // Separate the path, which is split into segments, from the argument suffix, which is not
        var argumentIndex = name.IndexOfAny(['(', '[']);
        var path = argumentIndex < 0 ? name : name[..argumentIndex];
        var suffix = argumentIndex < 0 ? string.Empty : name[argumentIndex..];

        // Split the path on both separators and keep the suffix whole on the last segment
        var segments = path.Split(["::", "."], StringSplitOptions.None);
        segments[^1] += suffix;
        return segments;
    }

    /// <summary>
    ///     Builds the segments of the qualified name of a test result.
    /// </summary>
    /// <remarks>
    ///     The class name and the test name are joined, and where the test name starts with the
    ///     trailing segments of the class name those segments are counted once (native C++ results
    ///     report <c>MyNs::MyClass::MyMethod</c> with class <c>MyNs.MyClass</c>, some JUnit producers
    ///     write a fully qualified <c>name</c>, and others only the class-relative <c>MyClass.MyMethod</c>
    ///     with class <c>MyNs.MyClass</c>). The test name always keeps at least one segment of its own.
    ///     An empty class name (a TRX without <c>className</c>, a JUnit <c>DefaultSuite</c>) yields just
    ///     the test name. The result always ends with the segments of <paramref name="testName"/>.
    /// </remarks>
    /// <param name="className">The class name reported by the test framework (may be empty).</param>
    /// <param name="testName">The test name reported by the test framework.</param>
    /// <returns>The segments of the qualified name.</returns>
    private static string[] BuildQualifiedSegments(string className, string testName)
    {
        var nameSegments = SplitName(testName);
        if (string.IsNullOrEmpty(className))
        {
            return nameSegments;
        }

        // Join the class and test segments, dropping the segments the test name repeats from the class path
        var classSegments = SplitName(className);
        var overlap = FindOverlap(classSegments, nameSegments);
        return [.. classSegments, .. nameSegments.Skip(overlap)];
    }

    /// <summary>
    ///     Finds how many trailing class segments the test name repeats at its start.
    /// </summary>
    /// <remarks>
    ///     The test name must keep at least one segment of its own, so a name equal to the class path
    ///     does not overlap completely.
    /// </remarks>
    /// <param name="classSegments">The segments of the class name.</param>
    /// <param name="nameSegments">The segments of the test name.</param>
    /// <returns>The largest count of trailing class segments equal to the leading test name segments.</returns>
    private static int FindOverlap(string[] classSegments, string[] nameSegments)
    {
        // Try the longest candidate overlap first
        for (var count = Math.Min(classSegments.Length, nameSegments.Length - 1); count > 0; count--)
        {
            if (classSegments.Skip(classSegments.Length - count)
                .SequenceEqual(nameSegments.Take(count), StringComparer.Ordinal))
            {
                return count;
            }
        }

        return 0;
    }

    /// <summary>
    ///     Exports the trace matrix to a Markdown file.
    /// </summary>
    /// <remarks>
    ///     This overload preserves the original three-parameter signature for binary
    ///     compatibility with existing callers compiled against earlier versions of this type.
    ///     It delegates to <see cref="Export(string,int,HashSet{string}?,bool)"/> with
    ///     <c>includeTitles: false</c>, which reproduces the exact behavior of the original
    ///     method (no "Title" column in the Requirements table).
    /// </remarks>
    /// <param name="filePath">The path to the output Markdown file.</param>
    /// <param name="depth">
    ///     The starting depth for Markdown headers (default: 1). Must be at least 1; a value
    ///     less than 1 produces malformed Markdown headers.
    /// </param>
    /// <param name="filterTags">Optional set of tags to filter requirements. If provided, only requirements with matching tags are included.</param>
    /// <exception cref="ArgumentException">Thrown when filePath is null or empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="depth"/> is less than 1.</exception>
    /// <exception cref="System.IO.IOException">Thrown when the output file cannot be written.</exception>
    public void Export(string filePath, int depth = 1, HashSet<string>? filterTags = null) =>
        Export(filePath, depth, filterTags, includeTitles: false);

    /// <summary>
    ///     Exports the trace matrix to a Markdown file, optionally including requirement titles.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The output is structured in three sections written in order by
    ///         <c>ExportSummary</c>, <c>ExportRequirements</c>, and <c>ExportTesting</c>.
    ///         The three-section structure separates the summary sentence (a quick pass/fail signal),
    ///         the per-requirement detail table (direct-test counts for auditors), and the per-test
    ///         detail table (traceability links for engineers) so that each audience can locate the
    ///         information they need without reading the entire document.
    ///     </para>
    ///     <para>
    ///         There is a deliberate asymmetry between the Summary and Requirements sections: the
    ///         Requirements table shows only <em>direct</em> tests listed on each requirement, while
    ///         the Summary satisfied-count is computed by <see cref="CalculateSatisfiedRequirements(HashSet{string})"/>
    ///         using <see cref="IsRequirementSatisfied"/>, which recurses through the entire descendant
    ///         subtree. This gives the Summary an accurate compliance verdict while keeping the
    ///         Requirements table rows concise.
    ///     </para>
    ///     <para>
    ///         <see cref="InsertSoftBreaks"/> is applied <strong>unconditionally</strong> to
    ///         requirement IDs and test names in the Requirements and Testing tables, regardless
    ///         of the <paramref name="includeTitles"/> value. This is intentional, not a bug: long
    ///         underscore-joined test names and hyphenated requirement IDs can overflow the
    ///         rendered table width in generated PDFs even when no Title column is present, and
    ///         the inserted zero-width space gives PDF renderers a valid line-break point without
    ///         altering the visible text. Do not gate this behavior behind
    ///         <paramref name="includeTitles"/>.
    ///     </para>
    ///     <para>
    ///         The folder of <paramref name="filePath"/> is created when it does not exist.
    ///     </para>
    /// </remarks>
    /// <param name="filePath">The path to the output Markdown file.</param>
    /// <param name="depth">
    ///     The starting depth for Markdown headers. Must be at least 1; a value
    ///     less than 1 produces malformed Markdown headers.
    /// </param>
    /// <param name="filterTags">Optional set of tags to filter requirements. If provided, only requirements with matching tags are included.</param>
    /// <param name="includeTitles">
    ///     When <c>true</c>, includes an additional "Title" column in the Requirements table showing
    ///     each requirement's title text (<c>false</c> preserves the original table structure).
    /// </param>
    /// <exception cref="ArgumentException">Thrown when filePath is null or empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="depth"/> is less than 1.</exception>
    /// <exception cref="System.IO.IOException">Thrown when the output file or its folder cannot be written.</exception>
    public void Export(string filePath, int depth, HashSet<string>? filterTags, bool includeTitles)
    {
        // Validate file path
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("File path cannot be null or empty", nameof(filePath));
        }

        // Validate depth - a depth less than 1 would produce invalid Markdown headers
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);

        // Create a string builder to build the markdown content
        using var writer = new StringWriter();

        // Export Summary section
        ExportSummary(writer, depth, filterTags);

        // Export Requirements section
        ExportRequirements(writer, depth, filterTags, includeTitles);

        // Export Testing section
        ExportTesting(writer, depth, filterTags);

        // Create the folder of the file when it does not exist, then write the content to the file
        PathHelpers.CreateParentDirectory(filePath);
        File.WriteAllText(filePath, writer.ToString());
    }

    /// <summary>
    ///     Exports the summary section showing satisfied requirements count.
    /// </summary>
    /// <param name="writer">The text writer to write to.</param>
    /// <param name="depth">The current depth for Markdown headers.</param>
    /// <param name="filterTags">Optional set of tags to filter requirements.</param>
    private void ExportSummary(TextWriter writer, int depth, HashSet<string>? filterTags)
    {
        var headerPrefix = new string('#', depth);
        writer.WriteLine($"{headerPrefix} Summary");
        writer.WriteLine();

        // Calculate satisfied requirements
        var (satisfied, total) = CalculateSatisfiedRequirements(_requirements, filterTags);

        writer.WriteLine($"{satisfied} of {total} requirements are satisfied with tests.");
        writer.WriteLine();
    }

    /// <summary>
    ///     Calculates how many requirements are satisfied.
    ///     A requirement is satisfied if it has at least one test and all tests have passed.
    /// </summary>
    /// <param name="filterTags">Optional set of tags to filter requirements. If provided, only requirements with matching tags are counted.</param>
    /// <returns>A tuple of (satisfied count, total count).</returns>
    public (int satisfied, int total) CalculateSatisfiedRequirements(HashSet<string>? filterTags = null)
    {
        return CalculateSatisfiedRequirements(_requirements, filterTags);
    }

    /// <summary>
    ///     Gets a list of requirement IDs that are not satisfied.
    ///     A requirement is not satisfied if it has no tests or any of its tests have not been executed or have failed.
    /// </summary>
    /// <param name="filterTags">Optional set of tags to filter requirements. If provided, only requirements with matching tags are checked.</param>
    /// <returns>A list of unsatisfied requirement IDs.</returns>
    public List<string> GetUnsatisfiedRequirements(HashSet<string>? filterTags = null)
    {
        var unsatisfied = new List<string>();
        CollectUnsatisfiedRequirements(_requirements, unsatisfied, filterTags);
        return unsatisfied;
    }

    /// <summary>
    ///     Collects unsatisfied requirement IDs from a section and its subsections.
    /// </summary>
    /// <param name="section">The section to analyze.</param>
    /// <param name="unsatisfied">The list to add unsatisfied requirement IDs to.</param>
    /// <param name="filterTags">Optional set of tags to filter requirements.</param>
    private void CollectUnsatisfiedRequirements(Section section, List<string> unsatisfied, HashSet<string>? filterTags)
    {
        // Filter requirements if tags are specified
        var requirementsToCheck = section.Requirements;
        if (filterTags != null && filterTags.Count > 0)
        {
            requirementsToCheck = section.Requirements
                .Where(req => req.Tags.Any(tag => filterTags.Contains(tag)))
                .ToList();
        }

        // Check requirements in this section using LINQ Where
        unsatisfied.AddRange(
            requirementsToCheck
                .Where(requirement => !IsRequirementSatisfied(requirement, _requirements))
                .Select(requirement => requirement.Id));

        // Recursively check child sections
        foreach (var childSection in section.Sections)
        {
            CollectUnsatisfiedRequirements(childSection, unsatisfied, filterTags);
        }
    }

    /// <summary>
    ///     Calculates how many requirements are satisfied.
    ///     A requirement is satisfied if it has at least one test and all tests have passed.
    /// </summary>
    /// <param name="section">The section to analyze.</param>
    /// <param name="filterTags">Optional set of tags to filter requirements.</param>
    /// <returns>A tuple of (satisfied count, total count).</returns>
    private (int satisfied, int total) CalculateSatisfiedRequirements(Section section, HashSet<string>? filterTags)
    {
        var satisfied = 0;
        var total = 0;

        // Filter requirements if tags are specified
        var requirementsToCheck = section.Requirements;
        if (filterTags != null && filterTags.Count > 0)
        {
            requirementsToCheck = section.Requirements
                .Where(req => req.Tags.Any(tag => filterTags.Contains(tag)))
                .ToList();
        }

        // Check requirements in this section
        foreach (var requirement in requirementsToCheck)
        {
            total++;
            if (IsRequirementSatisfied(requirement, _requirements))
            {
                satisfied++;
            }
        }

        // Recursively check child sections
        foreach (var childSection in section.Sections)
        {
            var (childSatisfied, childTotal) = CalculateSatisfiedRequirements(childSection, filterTags);
            satisfied += childSatisfied;
            total += childTotal;
        }

        return (satisfied, total);
    }

    /// <summary>
    ///     Determines if a requirement is satisfied.
    ///     A requirement is satisfied if analyzing its tests and all child-requirement tests
    ///     recursively shows at least one test, and all tests have passed.
    /// </summary>
    /// <remarks>
    ///     A requirement with no tests returns <see langword="false"/>. This is a deliberate
    ///     design decision: every requirement must be traceable to at least one passing test,
    ///     so a requirement that has never been linked to a test is treated as not satisfied
    ///     rather than vacuously satisfied. This ensures that untested requirements are always
    ///     surfaced as coverage gaps during enforcement.
    /// </remarks>
    /// <param name="requirement">The requirement to check.</param>
    /// <param name="rootSection">The root section for looking up child requirements.</param>
    /// <returns>True if the requirement is satisfied, false otherwise.</returns>
    private bool IsRequirementSatisfied(Requirement requirement, Section rootSection)
    {
        var allTests = new HashSet<string>();
        CollectAllTests(requirement, rootSection, allTests);

        // Must have at least one test
        if (allTests.Count == 0)
        {
            return false;
        }

        // All tests must have been executed and passed
        return allTests
            .Select(testName => GetTestResult(testName))
            .All(result => result.AllPassed);
    }

    /// <summary>
    ///     Collects all tests from a requirement and its children recursively.
    /// </summary>
    /// <remarks>
    ///     This method recurses through the descendant requirement tree without a cycle guard
    ///     because <c>ValidateCycles</c> has already confirmed the requirement graph is acyclic
    ///     before this method is called. Adding a visited-set guard would be redundant overhead.
    /// </remarks>
    /// <param name="requirement">The requirement to collect tests from.</param>
    /// <param name="rootSection">The root section for looking up child requirements.</param>
    /// <param name="allTests">The set to add tests to.</param>
    private static void CollectAllTests(Requirement requirement, Section rootSection, HashSet<string> allTests)
    {
        // Add direct tests
        foreach (var test in requirement.Tests)
        {
            allTests.Add(test);
        }

        // Recursively add tests from children
        foreach (var childReq in requirement.Children.Select(childId => FindRequirement(rootSection, childId)).Where(childReq => childReq != null))
        {
            CollectAllTests(childReq!, rootSection, allTests);
        }
    }

    /// <summary>
    ///     Finds a requirement by ID in the section tree.
    /// </summary>
    /// <param name="section">The section to search.</param>
    /// <param name="requirementId">The requirement ID to find.</param>
    /// <returns>The requirement if found, null otherwise.</returns>
    private static Requirement? FindRequirement(Section section, string requirementId)
    {
        // Search in current section
        var requirement = section.Requirements.FirstOrDefault(req => req.Id == requirementId);
        if (requirement != null)
        {
            return requirement;
        }

        // Search in child sections
        return section.Sections
            .Select(childSection => FindRequirement(childSection, requirementId))
            .FirstOrDefault(found => found != null);
    }

    /// <summary>
    ///     Exports the requirements section with test statistics.
    /// </summary>
    /// <param name="writer">The text writer to write to.</param>
    /// <param name="depth">The current depth for Markdown headers.</param>
    /// <param name="filterTags">Optional set of tags to filter requirements.</param>
    /// <param name="includeTitles">When <c>true</c>, includes a "Title" column in the Requirements table.</param>
    private void ExportRequirements(TextWriter writer, int depth, HashSet<string>? filterTags, bool includeTitles = false)
    {
        var headerPrefix = new string('#', depth);
        writer.WriteLine($"{headerPrefix} Requirements");
        writer.WriteLine();

        // Export all sections
        foreach (var section in _requirements.Sections)
        {
            ExportRequirementSection(writer, section, depth + 1, filterTags, includeTitles);
        }
    }

    /// <summary>
    ///     Exports a requirements section with test statistics.
    /// </summary>
    /// <param name="writer">The text writer to write to.</param>
    /// <param name="section">The section to export.</param>
    /// <param name="depth">The current depth for Markdown headers.</param>
    /// <param name="filterTags">Optional set of tags to filter requirements.</param>
    /// <param name="includeTitles">When <c>true</c>, includes a "Title" column in the Requirements table.</param>
    private void ExportRequirementSection(TextWriter writer, Section section, int depth, HashSet<string>? filterTags, bool includeTitles = false)
    {
        // Filter requirements if tags are specified
        var requirementsToExport = section.Requirements;
        if (filterTags != null && filterTags.Count > 0)
        {
            requirementsToExport = section.Requirements
                .Where(req => req.Tags.Any(tag => filterTags.Contains(tag)))
                .ToList();
        }

        // Check if section has any content to export
        var hasContent = requirementsToExport.Count > 0;
        if (!hasContent)
        {
            // Check if any child sections have content
            hasContent = section.Sections.Any(childSection => SectionHasFilteredContent(childSection, filterTags));
        }

        // Skip section if no content
        if (!hasContent)
        {
            return;
        }

        // Write section header
        var headerPrefix = new string('#', depth);
        writer.WriteLine($"{headerPrefix} {section.Title}");
        writer.WriteLine();

        // If there are requirements, write them as a table
        if (requirementsToExport.Count > 0)
        {
            if (includeTitles)
            {
                // Write table header with Title column
                writer.WriteLine("| ID | Title | Tests Linked | Passed | Failed | Not Executed |");
                writer.WriteLine("| :------- | :--------------------------------------- | -----------: | :-: | :-: | :-: |");
            }
            else
            {
                // Write table header
                writer.WriteLine("| ID | Tests Linked | Passed | Failed | Not Executed |");
                writer.WriteLine("| :- | -----------: | :-: | :-: | :-: |");
            }

            // Write each requirement
            foreach (var requirement in requirementsToExport)
            {
                var (testsLinked, passed, failed, notExecuted) = GetRequirementTestStats(requirement);
                var id = InsertSoftBreaks(requirement.Id);
                var titleCell = includeTitles ? $"{InsertSoftBreaks(EscapeTableCell(requirement.Title))} | " : string.Empty;
                writer.WriteLine($"| {id} | {titleCell}{testsLinked} | {passed} | {failed} | {notExecuted} |");
            }

            writer.WriteLine();
        }

        // Recursively export child sections
        foreach (var childSection in section.Sections)
        {
            ExportRequirementSection(writer, childSection, depth + 1, filterTags, includeTitles);
        }
    }

    /// <summary>
    ///     Inserts a zero-width-space (U+200B) immediately after every hyphen (<c>-</c>) and
    ///     underscore (<c>_</c>) character in the given text.
    /// </summary>
    /// <remarks>
    ///     Markdown table cells do not wrap long identifier-like values (requirement IDs, test
    ///     names) that lack natural break points, which can cause the rendered table to overflow
    ///     the page width. Inserting a zero-width space after each hyphen/underscore gives the
    ///     renderer a valid line-break opportunity without altering the visible text.
    /// </remarks>
    /// <param name="text">The text to process. May be <c>null</c> or empty.</param>
    /// <returns>The text with zero-width spaces inserted, or <see cref="string.Empty"/> if <paramref name="text"/> is <c>null</c> or empty.</returns>
    private static string InsertSoftBreaks(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            builder.Append(c);
            if (c is '-' or '_')
            {
                builder.Append('\u200B');
            }
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Escapes literal backslash (<c>\</c>) and pipe (<c>|</c>) characters, and normalizes
    ///     embedded line breaks, in free-form text so it can be safely embedded in a single-line
    ///     Markdown pipe-table cell.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Unlike requirement IDs and test names (which are identifier-like and never contain
    ///         pipes), requirement titles are free-form human-authored text and may legitimately
    ///         contain a <c>|</c> character, a literal <c>\</c> character, or embedded line breaks
    ///         (for example from a YAML block-scalar title). An unescaped pipe would be
    ///         interpreted as a column separator by Pandoc/Markdown renderers, and an unescaped
    ///         line break would split the cell across multiple lines, both corrupting the table.
    ///     </para>
    ///     <para>
    ///         Backslashes are escaped (<c>\</c> &#8594; <c>\\</c>) <strong>before</strong> pipes
    ///         are escaped (<c>|</c> &#8594; <c>\|</c>). This order is mandatory: escaping pipes
    ///         first would cause a pre-existing literal <c>\|</c> sequence in the source text to be
    ///         corrupted, because the backslash introduced by the pipe-escaping step would then
    ///         itself be doubled by the backslash-escaping step, producing an incorrect result. By
    ///         escaping backslashes first, a literal <c>\|</c> correctly round-trips as <c>\\\|</c>.
    ///     </para>
    ///     <para>
    ///         Embedded <c>\r\n</c>, <c>\r</c>, and <c>\n</c> sequences are each normalized to a
    ///         single space so that multi-line titles cannot break a Markdown table row.
    ///     </para>
    /// </remarks>
    /// <param name="text">The text to process. May be <c>null</c> or empty.</param>
    /// <returns>
    ///     The text with backslash and pipe characters escaped (backslash before pipe) and
    ///     embedded line breaks normalized to single spaces.
    /// </returns>
    private static string EscapeTableCell(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return text
            .Replace("\\", "\\\\")
            .Replace("|", "\\|")
            .Replace("\r\n", " ")
            .Replace("\r", " ")
            .Replace("\n", " ");
    }

    /// <summary>
    ///     Checks if a section has any filtered content (requirements or child sections with content).
    /// </summary>
    /// <param name="section">The section to check.</param>
    /// <param name="filterTags">The set of filter tags.</param>
    /// <returns>True if the section has filtered content, false otherwise.</returns>
    private static bool SectionHasFilteredContent(Section section, HashSet<string>? filterTags)
    {
        // Check if section has any matching requirements
        if (filterTags == null || filterTags.Count == 0)
        {
            if (section.Requirements.Count > 0)
            {
                return true;
            }
        }
        else
        {
            if (section.Requirements.Any(req => req.Tags.Any(tag => filterTags.Contains(tag))))
            {
                return true;
            }
        }

        // Check if any child section has filtered content
        return section.Sections.Any(childSection => SectionHasFilteredContent(childSection, filterTags));
    }

    /// <summary>
    ///     Gets test statistics for a requirement.
    /// </summary>
    /// <param name="requirement">The requirement to analyze.</param>
    /// <returns>A tuple of (tests linked, passed, failed, not executed).</returns>
    private (int testsLinked, int passed, int failed, int notExecuted) GetRequirementTestStats(Requirement requirement)
    {
        var testsLinked = requirement.Tests.Count;
        var passed = 0;
        var failed = 0;
        var notExecuted = 0;

        foreach (var result in requirement.Tests.Select(testName => GetTestResult(testName)))
        {
            if (result.Executed == 0)
            {
                notExecuted++;
            }
            else if (result.Fails > 0)
            {
                failed++;
            }
            else
            {
                passed++;
            }
        }

        return (testsLinked, passed, failed, notExecuted);
    }

    /// <summary>
    ///     Exports the testing section showing test-to-requirement mappings.
    /// </summary>
    /// <param name="writer">The text writer to write to.</param>
    /// <param name="depth">The current depth for Markdown headers.</param>
    /// <param name="filterTags">Optional set of tags to filter requirements.</param>
    private void ExportTesting(TextWriter writer, int depth, HashSet<string>? filterTags)
    {
        var headerPrefix = new string('#', depth);
        writer.WriteLine($"{headerPrefix} Testing");
        writer.WriteLine();

        // Build a mapping of test names to requirements
        var testToRequirements = new Dictionary<string, List<string>>();
        BuildTestToRequirementsMap(_requirements, testToRequirements, filterTags);

        // Write table header
        writer.WriteLine("| Test | Requirement | Passed | Failed |");
        writer.WriteLine("|------|-------------|--------|--------|");

        // Write each test-to-requirement mapping
        foreach (var (testName, requirementIds) in testToRequirements.OrderBy(kvp => kvp.Key))
        {
            var result = GetTestResult(testName);
            var passed = result.Passes;
            var failed = result.Fails;

            var softBrokenTestName = InsertSoftBreaks(testName);
            foreach (var reqId in requirementIds.OrderBy(id => id))
            {
                writer.WriteLine($"| {softBrokenTestName} | {InsertSoftBreaks(reqId)} | {passed} | {failed} |");
            }
        }

        writer.WriteLine();
    }

    /// <summary>
    ///     Builds a mapping from test names to requirement IDs.
    /// </summary>
    /// <param name="section">The section to scan.</param>
    /// <param name="testToRequirements">The dictionary to populate.</param>
    /// <param name="filterTags">Optional set of tags to filter requirements.</param>
    private static void BuildTestToRequirementsMap(Section section, Dictionary<string, List<string>> testToRequirements, HashSet<string>? filterTags)
    {
        // Filter requirements if tags are specified
        var requirementsToProcess = section.Requirements;
        if (filterTags != null && filterTags.Count > 0)
        {
            requirementsToProcess = section.Requirements
                .Where(req => req.Tags.Any(tag => filterTags.Contains(tag)))
                .ToList();
        }

        // Process requirements in this section
        foreach (var requirement in requirementsToProcess)
        {
            foreach (var testName in requirement.Tests)
            {
                if (!testToRequirements.TryGetValue(testName, out var requirementIds))
                {
                    requirementIds = [];
                    testToRequirements[testName] = requirementIds;
                }
                requirementIds.Add(requirement.Id);
            }
        }

        // Recursively process child sections
        foreach (var childSection in section.Sections)
        {
            BuildTestToRequirementsMap(childSection, testToRequirements, filterTags);
        }
    }

    /// <summary>
    ///     Processes a test result file and updates test execution counts.
    /// </summary>
    /// <remarks>
    ///     When the underlying <see cref="DemaConsulting.TestResults.IO.Serializer.Deserialize"/> call
    ///     throws, the exception is caught and re-thrown as an
    ///     <see cref="InvalidOperationException"/> that includes <paramref name="filePath"/> in its
    ///     message. This wrapping ensures that the caller (the constructor) can identify the offending
    ///     file by message text alone, without needing to inspect nested exception detail. The original
    ///     parse exception is preserved as the inner exception for diagnostics.
    /// </remarks>
    /// <param name="filePath">Path to the test result file.</param>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the file cannot be parsed (malformed
    /// TRX or JUnit XML). The message includes the file path; the inner exception contains the parse
    /// failure.</exception>
    private void ProcessTestResultFile(string filePath)
    {
        // Verify file exists
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException($"Test result file not found: {filePath}", filePath);
        }

        // Extract the base filename (without extension) for source matching
        var fileBaseName = Path.GetFileNameWithoutExtension(filePath);

        // Read the file content
        var content = File.ReadAllText(filePath);

        // Deserialize test results (automatically detects TRX or JUnit format)
        DemaConsulting.TestResults.TestResults testResults;
        try
        {
            testResults = Serializer.Deserialize(content);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Failed to parse test result file: {filePath}", ex);
        }

        // Aggregate test results by qualified name (collapse repeated results of the same test, such as
        // the rows of a theory, but keep same-named tests in different classes apart)
        var testAggregates = new Dictionary<string, (string[] segments, int passes, int fails)>();
        foreach (var result in testResults.Results)
        {
            // Skip non-executed tests (e.g., filtered by OS/Runtime conditions)
            if (!result.Outcome.IsExecuted())
            {
                continue;
            }

            // Aggregate by qualified name
            var segments = BuildQualifiedSegments(result.ClassName, result.Name);
            var key = string.Join(SegmentKeySeparator, segments);
            if (!testAggregates.TryGetValue(key, out var aggregate))
            {
                aggregate = (segments, 0, 0);
            }

            if (result.Outcome.IsPassed())
            {
                aggregate.passes++;
            }
            else
            {
                aggregate.fails++;
            }

            testAggregates[key] = aggregate;
        }

        // Create TestExecution records and index them by the last segment of the qualified name
        foreach (var (segments, passes, fails) in testAggregates.Values)
        {
            var execution = new TestExecution(fileBaseName, string.Join('.', segments), new TestMetrics(passes, fails));

            // Add to the executions dictionary
            var lastSegment = segments[^1];
            if (!_testExecutions.TryGetValue(lastSegment, out var executions))
            {
                executions = [];
                _testExecutions[lastSegment] = executions;
            }
            executions.Add(new QualifiedExecution(segments, execution));
        }
    }

    /// <summary>
    ///     Parses a test name to extract the optional file part and the actual test name.
    ///     Format: [filepart@]testname
    /// </summary>
    /// <param name="testName">The test name from requirements.</param>
    /// <returns>A tuple of (filePart, testName). filePart is null if not specified.</returns>
    private static (string? filePart, string testName) ParseTestName(string testName)
    {
        var atIndex = testName.IndexOf('@');
        if (atIndex > 0 && atIndex < testName.Length - 1)
        {
            var filePart = testName[..atIndex];
            var actualTestName = testName[(atIndex + 1)..];
            return (filePart, actualTestName);
        }

        return (null, testName);
    }
}

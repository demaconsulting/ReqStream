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
using System.Text.Json;
using DemaConsulting.ReqStream.Modeling;
using DemaConsulting.ReqStream.Tracing;
using DemaConsulting.ReqStream.Utilities;

namespace DemaConsulting.ReqStream.Tests.Tracing;

/// <summary>
///     Unit tests for how <see cref="TraceMatrix"/> matches a requirement's test link against the
///     qualified (namespace, class and method) names found in test result files.
/// </summary>
/// <remarks>
///     The tests are data driven over the embedded fixtures in
///     <see cref="TraceMatrixNameMatchingFixtures"/>: every fixture is exercised with every link
///     specificity, with and without a source filter, and against a set of links that must not match.
/// </remarks>
public sealed class TraceMatrixNameMatchingTests : IDisposable
{
    /// <summary>The requirement identifier used by every requirement written by these tests.</summary>
    private const string RequirementId = "Match-Req-001";

    /// <summary>Temporary directory providing isolated file-system workspace for this test class instance.</summary>
    private readonly TemporaryDirectory _testDirectory = new();

    /// <summary>
    ///     Clean up test by deleting the temporary test directory.
    /// </summary>
    public void Dispose()
    {
        _testDirectory.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>
    ///     The ways a link can name the primary test of a fixture, from least to most specific.
    /// </summary>
    public enum LinkForm
    {
        /// <summary><c>Method</c></summary>
        Method,

        /// <summary><c>Class.Method</c></summary>
        ClassDot,

        /// <summary><c>Class::Method</c></summary>
        ClassColon,

        /// <summary><c>Namespace.Class.Method</c></summary>
        NamespaceDot,

        /// <summary><c>Namespace::Class::Method</c></summary>
        NamespaceColon,

        /// <summary><c>Namespace.Class::Method</c> (separators mixed)</summary>
        NamespaceDotThenColon,

        /// <summary><c>Namespace::Class.Method</c> (separators mixed)</summary>
        NamespaceColonThenDot
    }

    /// <summary>
    ///     The ways a link can almost, but must not, name the primary test of a fixture.
    /// </summary>
    public enum NonMatchingForm
    {
        /// <summary>The class name without its first character (<c>artTests.Method</c>).</summary>
        PartialClassSegment,

        /// <summary>A class that is not in the file.</summary>
        WrongClass,

        /// <summary>The last namespace segment replaced.</summary>
        WrongNamespace,

        /// <summary>An unknown segment in front of the full name.</summary>
        ExtraLeadingSegment,

        /// <summary>The method name in the wrong case.</summary>
        WrongCase,

        /// <summary>The namespace directly in front of the method, skipping the class.</summary>
        SkippedClass,

        /// <summary>A leading separator (<c>.Method</c>).</summary>
        EmptyLeadingSegment,

        /// <summary>A doubled separator (<c>Class..Method</c>).</summary>
        EmptyMiddleSegment
    }

    /// <summary>Gets every fixture combined with every link form that applies to it.</summary>
    public static TheoryData<string, LinkForm> FixtureLinkForms()
    {
        var data = new TheoryData<string, LinkForm>();
        foreach (var fixture in TraceMatrixNameMatchingFixtures.All)
        {
            foreach (var form in Enum.GetValues<LinkForm>())
            {
                // Forms that name the namespace do not apply to a global-namespace fixture
                if (IsNamespaceForm(form) && fixture.Namespace.Length == 0)
                {
                    continue;
                }

                data.Add(fixture.Id, form);
            }
        }

        return data;
    }

    /// <summary>Gets every fixture combined with every non-matching form that applies to it.</summary>
    public static TheoryData<string, NonMatchingForm> FixtureNonMatchingForms()
    {
        var data = new TheoryData<string, NonMatchingForm>();
        foreach (var fixture in TraceMatrixNameMatchingFixtures.All)
        {
            foreach (var form in Enum.GetValues<NonMatchingForm>())
            {
                // Forms that rely on a namespace do not apply to a global-namespace fixture
                if (form is NonMatchingForm.WrongNamespace or NonMatchingForm.SkippedClass &&
                    fixture.Namespace.Length == 0)
                {
                    continue;
                }

                data.Add(fixture.Id, form);
            }
        }

        return data;
    }

    /// <summary>Gets the fixtures that hold one method in two classes.</summary>
    public static TheoryData<string> FixturesWithSharedMethod()
    {
        var data = new TheoryData<string>();
        foreach (var fixture in TraceMatrixNameMatchingFixtures.All.Where(f => f.SharedMethod != null))
        {
            data.Add(fixture.Id);
        }

        return data;
    }

    /// <summary>
    ///     A link naming the primary test at any specificity matches the one passing result in every
    ///     producer's output, and the requirement is satisfied.
    /// </summary>
    /// <param name="fixtureId">The fixture to load.</param>
    /// <param name="form">The link form to build.</param>
    [Theory]
    [MemberData(nameof(FixtureLinkForms))]
    public void TraceMatrix_GetTestResult_LinkAtAnySpecificity_MatchesAllProducers(string fixtureId, LinkForm form)
    {
        // Arrange: load the fixture and build a link of the requested specificity
        var fixture = TraceMatrixNameMatchingFixtures.Get(fixtureId);
        var link = BuildLink(fixture, form);
        var matrix = CreateMatrix([link], WriteFixture(fixture));

        // Act: look up the link and evaluate the requirement
        var metrics = matrix.GetTestResult(link);
        var satisfied = matrix.CalculateSatisfiedRequirements();

        // Assert: exactly one passing execution, and the requirement is satisfied
        Assert.Multiple(
            () => Assert.Equal(1, metrics.Passes),
            () => Assert.Equal(0, metrics.Fails),
            () => Assert.Equal((1, 1), satisfied));
    }

    /// <summary>
    ///     A <c>source@</c> prefix combines with a link of any specificity: the source is matched
    ///     case-insensitively against the result file's base name.
    /// </summary>
    /// <param name="fixtureId">The fixture to load.</param>
    /// <param name="form">The link form to build.</param>
    [Theory]
    [MemberData(nameof(FixtureLinkForms))]
    public void TraceMatrix_GetTestResult_LinkWithSourceFilter_MatchesAllProducers(string fixtureId, LinkForm form)
    {
        // Arrange: build a link whose source is the upper-cased file base name
        var fixture = TraceMatrixNameMatchingFixtures.Get(fixtureId);
        var link = fixture.Id.ToUpperInvariant() + "@" + BuildLink(fixture, form);
        var matrix = CreateMatrix([link], WriteFixture(fixture));

        // Act: look up the link and evaluate the requirement
        var metrics = matrix.GetTestResult(link);
        var satisfied = matrix.CalculateSatisfiedRequirements();

        // Assert: exactly one passing execution, and the requirement is satisfied
        Assert.Multiple(
            () => Assert.Equal(1, metrics.Passes),
            () => Assert.Equal(0, metrics.Fails),
            () => Assert.Equal((1, 1), satisfied));
    }

    /// <summary>
    ///     A source that names a different file finds nothing, whatever the specificity of the link.
    /// </summary>
    /// <param name="fixtureId">The fixture to load.</param>
    /// <param name="form">The link form to build.</param>
    [Theory]
    [MemberData(nameof(FixtureLinkForms))]
    public void TraceMatrix_GetTestResult_LinkWithOtherSource_NotExecuted(string fixtureId, LinkForm form)
    {
        // Arrange: build a link whose source matches no file
        var fixture = TraceMatrixNameMatchingFixtures.Get(fixtureId);
        var link = "no-such-source@" + BuildLink(fixture, form);
        var matrix = CreateMatrix([link], WriteFixture(fixture));

        // Act: look up the link and evaluate the requirement
        var metrics = matrix.GetTestResult(link);
        var satisfied = matrix.CalculateSatisfiedRequirements();

        // Assert: nothing executed, so the requirement is not satisfied
        Assert.Multiple(
            () => Assert.Equal(0, metrics.Executed),
            () => Assert.Equal((0, 1), satisfied));
    }

    /// <summary>
    ///     A link that differs from the qualified name by a partial segment, another class or namespace,
    ///     an extra or empty segment, or a different case does not match.
    /// </summary>
    /// <param name="fixtureId">The fixture to load.</param>
    /// <param name="form">The non-matching link form to build.</param>
    [Theory]
    [MemberData(nameof(FixtureNonMatchingForms))]
    public void TraceMatrix_GetTestResult_NonMatchingLink_NotExecuted(string fixtureId, NonMatchingForm form)
    {
        // Arrange: build a link that is close to, but not, the qualified name
        var fixture = TraceMatrixNameMatchingFixtures.Get(fixtureId);
        var link = BuildNonMatchingLink(fixture, form);
        var matrix = CreateMatrix([link], WriteFixture(fixture));

        // Act: look up the link and evaluate the requirement
        var metrics = matrix.GetTestResult(link);
        var satisfied = matrix.CalculateSatisfiedRequirements();

        // Assert: nothing executed, so the requirement is not satisfied
        Assert.Multiple(
            () => Assert.Equal(0, metrics.Executed),
            () => Assert.Equal((0, 1), satisfied));
    }

    /// <summary>
    ///     A method that exists in two classes is matched by the bare name (both results aggregate) and
    ///     isolated by a link that names either class.
    /// </summary>
    /// <param name="fixtureId">The fixture to load.</param>
    [Theory]
    [MemberData(nameof(FixturesWithSharedMethod))]
    public void TraceMatrix_GetTestResult_MethodInTwoClasses_BareAggregatesQualifiedIsolates(string fixtureId)
    {
        // Arrange: load a fixture holding the same method in two classes
        var fixture = TraceMatrixNameMatchingFixtures.Get(fixtureId);
        var shared = fixture.SharedMethod!;
        var other = fixture.OtherClass!;
        var matrix = CreateMatrix(
            [shared, $"{fixture.Class}.{shared}", $"{other}::{shared}"],
            WriteFixture(fixture));

        // Act: look up the bare, first-class and second-class links
        var bare = matrix.GetTestResult(shared);
        var first = matrix.GetTestResult($"{fixture.Class}.{shared}");
        var second = matrix.GetTestResult($"{other}::{shared}");

        // Assert: the bare link sees both classes; each qualified link sees only its own
        Assert.Multiple(
            () => Assert.Equal((2, 0), (bare.Passes, bare.Fails)),
            () => Assert.Equal((1, 0), (first.Passes, first.Fails)),
            () => Assert.Equal((1, 0), (second.Passes, second.Fails)));
    }

    /// <summary>
    ///     When a method fails in one class, the bare link aggregates the failure and is unsatisfied,
    ///     while a link naming the passing class stays satisfied and one naming the failing class does not.
    /// </summary>
    [Fact]
    public void TraceMatrix_GetTestResult_MethodFailingInOneClass_BareLinkUnsatisfied()
    {
        // Arrange: one requirement per link over a file where only OrderTests fails
        var file = WriteContent("shared-failure.xml", TraceMatrixNameMatchingFixtures.SharedFailureJUnitXml);
        var bareMatrix = CreateMatrix(["Shared_Method_Works"], file);
        var passingMatrix = CreateMatrix(["Demo.Shop.CartTests.Shared_Method_Works"], file);
        var failingMatrix = CreateMatrix(["OrderTests::Shared_Method_Works"], file);

        // Act: evaluate each link
        var bare = bareMatrix.GetTestResult("Shared_Method_Works");
        var passing = passingMatrix.GetTestResult("Demo.Shop.CartTests.Shared_Method_Works");
        var failing = failingMatrix.GetTestResult("OrderTests::Shared_Method_Works");

        // Assert: the bare link counts both results; only the passing class is satisfied
        Assert.Multiple(
            () => Assert.Equal((1, 1), (bare.Passes, bare.Fails)),
            () => Assert.Equal((0, 1), bareMatrix.CalculateSatisfiedRequirements()),
            () => Assert.Equal([RequirementId], bareMatrix.GetUnsatisfiedRequirements()),
            () => Assert.Equal((1, 0), (passing.Passes, passing.Fails)),
            () => Assert.Equal((1, 1), passingMatrix.CalculateSatisfiedRequirements()),
            () => Assert.Equal((0, 1), (failing.Passes, failing.Fails)),
            () => Assert.Equal((0, 1), failingMatrix.CalculateSatisfiedRequirements()));
    }

    /// <summary>
    ///     The same qualified test in several result files aggregates across the files, and a source
    ///     filter selects one of them.
    /// </summary>
    [Fact]
    public void TraceMatrix_GetTestResult_SameTestInTwoFiles_AggregatesAndSourceSelects()
    {
        // Arrange: the same results written as two platform files
        var windows = WriteContent("windows-results.trx", TraceMatrixNameMatchingFixtures.XUnitV3Trx);
        var linux = WriteContent("linux-results.trx", TraceMatrixNameMatchingFixtures.XUnitV3Trx);
        var matrix = CreateMatrix(["Demo.Shop.CartTests.Cart_Total_SumsItems"], windows, linux);

        // Act: look up the link unfiltered and with each source
        var all = matrix.GetTestResult("Demo.Shop.CartTests.Cart_Total_SumsItems");
        var one = matrix.GetTestResult("windows@Demo.Shop.CartTests.Cart_Total_SumsItems");
        var none = matrix.GetTestResult("macos@Demo.Shop.CartTests.Cart_Total_SumsItems");

        // Assert: both files count unfiltered, one with a matching source, none otherwise
        Assert.Multiple(
            () => Assert.Equal(2, all.Passes),
            () => Assert.Equal(1, one.Passes),
            () => Assert.Equal(0, none.Executed));
    }

    /// <summary>
    ///     A qualified link with a source selects the named file when several files hold the test.
    /// </summary>
    [Fact]
    public void TraceMatrix_GetTestResult_QualifiedLinkWithSource_SelectsNamedFileOnly()
    {
        // Arrange: two different producers holding the same qualified test
        var xunit = WriteFixture(TraceMatrixNameMatchingFixtures.Get("xunit-v3"));
        var nunit = WriteFixture(TraceMatrixNameMatchingFixtures.Get("nunit"));
        var matrix = CreateMatrix(["nunit@Demo::Shop::CartTests::Cart_Total_SumsItems"], xunit, nunit);

        // Act: look up the link with and without the source
        var unfiltered = matrix.GetTestResult("Demo::Shop::CartTests::Cart_Total_SumsItems");
        var filtered = matrix.GetTestResult("nunit@Demo::Shop::CartTests::Cart_Total_SumsItems");

        // Assert: both files unfiltered, only the NUnit file when filtered
        Assert.Multiple(
            () => Assert.Equal(2, unfiltered.Passes),
            () => Assert.Equal(1, filtered.Passes));
    }

    /// <summary>
    ///     Links keep their text as written in <c>GetAllTestResults</c>, however they were matched.
    /// </summary>
    [Fact]
    public void TraceMatrix_GetAllTestResults_QualifiedLinks_UseLinkTextAsKey()
    {
        // Arrange: two requirements linking the same test with different link forms
        var file = WriteFixture(TraceMatrixNameMatchingFixtures.Get("cpp-unittest"));
        var matrix = CreateMatrix(["MyMethod", "cpp@MyNs::MyClass::MyMethod"], file);

        // Act: get all results
        var results = matrix.GetAllTestResults();

        // Assert: both links are reported under the text written in the requirement
        Assert.Multiple(
            () => Assert.Equal(2, results.Count),
            () => Assert.Equal(1, results["MyMethod"].Passes),
            () => Assert.Equal(1, results["cpp@MyNs::MyClass::MyMethod"].Passes));
    }

    /// <summary>
    ///     Results without a class name (a TRX without <c>className</c>, a JUnit <c>DefaultSuite</c>) are
    ///     matched by their name alone.
    /// </summary>
    /// <param name="fileName">The file name to write.</param>
    /// <param name="content">The result file content.</param>
    [Theory]
    [InlineData("no-class.trx", TraceMatrixNameMatchingFixtures.NoClassNameTrx)]
    [InlineData("default-suite.xml", TraceMatrixNameMatchingFixtures.DefaultSuiteJUnitXml)]
    public void TraceMatrix_GetTestResult_ResultWithoutClassName_MatchesByNameOnly(string fileName, string content)
    {
        // Arrange: load a file whose result has no class
        var matrix = CreateMatrix(["Plain_Test"], WriteContent(fileName, content));

        // Act: look up the name, and a qualified and an empty-segment form
        var plain = matrix.GetTestResult("Plain_Test");
        var qualified = matrix.GetTestResult("SomeClass.Plain_Test");
        var emptyLead = matrix.GetTestResult(".Plain_Test");

        // Assert: only the bare name matches
        Assert.Multiple(
            () => Assert.Equal(1, plain.Passes),
            () => Assert.Equal(0, qualified.Executed),
            () => Assert.Equal(0, emptyLead.Executed));
    }

    /// <summary>
    ///     A global-namespace and a nested-namespace C++ class are matched at every depth, with either
    ///     separator, and a skipped namespace segment does not match.
    /// </summary>
    /// <param name="link">The link to look up.</param>
    /// <param name="passes">The expected passing executions.</param>
    /// <param name="fails">The expected failing executions.</param>
    [Theory]
    [InlineData("GlobalMethod", 1, 0)]
    [InlineData("GlobalClass.GlobalMethod", 1, 0)]
    [InlineData("GlobalClass::GlobalMethod", 1, 0)]
    [InlineData("MyClass::GlobalMethod", 0, 0)]
    [InlineData("NestedMethod", 1, 0)]
    [InlineData("NestedClass::NestedMethod", 1, 0)]
    [InlineData("Inner::NestedClass::NestedMethod", 1, 0)]
    [InlineData("Inner.NestedClass::NestedMethod", 1, 0)]
    [InlineData("Outer::Inner::NestedClass::NestedMethod", 1, 0)]
    [InlineData("Outer.Inner.NestedClass.NestedMethod", 1, 0)]
    [InlineData("Outer::NestedClass::NestedMethod", 0, 0)]
    [InlineData("Inner::NestedMethod", 0, 0)]
    [InlineData("MyNs::MyClass::FailingMethod", 0, 1)]
    [InlineData("MyClass::FailingMethod", 0, 1)]
    [InlineData("MyNs::AttributedMethod", 0, 0)]
    public void TraceMatrix_GetTestResult_CppNamespaces_MatchesTrailingSegments(string link, int passes, int fails)
    {
        // Arrange: the native C++ results with global, nested and one-level namespaces
        var matrix = CreateMatrix([link], WriteFixture(TraceMatrixNameMatchingFixtures.Get("cpp-unittest")));

        // Act: look up the link
        var metrics = matrix.GetTestResult(link);

        // Assert: the expected executions
        Assert.Equal((passes, fails), (metrics.Passes, metrics.Fails));
    }

    /// <summary>
    ///     When the test name carries only part of the class path (class <c>Demo.Shop.CartTests</c>, name
    ///     <c>CartTests.Cart_Total_SumsItems</c>), the repeated segments are counted once, so the fully
    ///     qualified link matches as well as the shorter forms and the name as reported.
    /// </summary>
    /// <param name="link">The link to look up.</param>
    /// <param name="passes">The expected passing executions.</param>
    [Theory]
    [InlineData("Cart_Total_SumsItems", 1)]
    [InlineData("CartTests.Cart_Total_SumsItems", 1)]
    [InlineData("Shop.CartTests.Cart_Total_SumsItems", 1)]
    [InlineData("Demo.Shop.CartTests.Cart_Total_SumsItems", 1)]
    [InlineData("Demo::Shop::CartTests::Cart_Total_SumsItems", 1)]
    [InlineData("partial@Demo.Shop.CartTests.Cart_Total_SumsItems", 1)]
    [InlineData("Cart_Tax_Applies", 1)]
    [InlineData("Shop.CartTests.Cart_Tax_Applies", 1)]
    [InlineData("Demo.Shop.CartTests.Cart_Tax_Applies", 1)]
    [InlineData("Demo.Shop.CartTests.CartTests", 1)]
    [InlineData("Demo.Shop.CartTests.CartTests.Cart_Total_SumsItems", 0)]
    [InlineData("Other.Shop.CartTests.Cart_Total_SumsItems", 0)]
    [InlineData("Demo.CartTests.Cart_Total_SumsItems", 0)]
    public void TraceMatrix_GetTestResult_NamePartlyRepeatsClassPath_MatchesFullyQualifiedLink(string link, int passes)
    {
        // Arrange: load results whose names repeat part of the class path
        var matrix = CreateMatrix([link], WriteContent("partial.xml", TraceMatrixNameMatchingFixtures.PartialClassPathJUnitXml));

        // Act: look up the link
        var metrics = matrix.GetTestResult(link);

        // Assert: the expected number of passing executions and no failures
        Assert.Equal((passes, 0), (metrics.Passes, metrics.Fails));
    }

    /// <summary>
    ///     A module-level pytest test (no class) is matched by its module path.
    /// </summary>
    /// <param name="link">The link to look up.</param>
    /// <param name="passes">The expected passing executions.</param>
    [Theory]
    [InlineData("test_module_level", 1)]
    [InlineData("test_cart.test_module_level", 1)]
    [InlineData("tests.test_cart.test_module_level", 1)]
    [InlineData("TestCart.test_module_level", 0)]
    [InlineData("tests.test_module_level", 0)]
    public void TraceMatrix_GetTestResult_PytestModuleLevelTest_MatchesModulePath(string link, int passes)
    {
        // Arrange: the pytest results, which include a module-level test
        var matrix = CreateMatrix([link], WriteFixture(TraceMatrixNameMatchingFixtures.Get("pytest")));

        // Act: look up the link
        var metrics = matrix.GetTestResult(link);

        // Assert: the expected number of passing executions
        Assert.Equal(passes, metrics.Passes);
    }

    /// <summary>
    ///     An argument list or parameterized label belongs to the last segment and is never split, so
    ///     dots inside it cannot create extra segments. The names each producer writes keep working as
    ///     before, and now also with a class and namespace in front. Producers that write the bare method
    ///     name for every row (xUnit TRX) aggregate the rows; producers that write the arguments in the
    ///     name need them in the link.
    /// </summary>
    /// <param name="fixtureId">The fixture to load.</param>
    /// <param name="link">The link to look up.</param>
    /// <param name="passes">The expected passing executions.</param>
    [Theory]
    [InlineData("xunit-v3", "Cart_Param_Works", 2)]
    [InlineData("xunit-v3", "CartTests.Cart_Param_Works", 2)]
    [InlineData("xunit-v3", "Demo.Shop.CartTests.Cart_Param_Works", 2)]
    [InlineData("xunit-v3", "Cart_Dotted_Works", 1)]
    [InlineData("xunit-v3", "Cart_Param_Works(x: 1)", 0)]
    [InlineData("xunit-v2", "Cart_Param_Works", 2)]
    [InlineData("xunit-v2", "Demo::Shop::CartTests::Cart_Param_Works", 2)]
    [InlineData("xunit-v2", "Cart_Dotted_Works", 1)]
    [InlineData("mstest", "Cart_Param_Works (1)", 1)]
    [InlineData("mstest", "CartTests.Cart_Param_Works (2)", 1)]
    [InlineData("mstest", "Demo.Shop.CartTests.Cart_Param_Works (1)", 1)]
    [InlineData("mstest", "Cart_Dotted_Works (\"a.b\",3)", 1)]
    [InlineData("mstest", "CartTests.Cart_Dotted_Works (\"a.b\",3)", 1)]
    [InlineData("mstest", "Demo.Shop.CartTests.Cart_Dotted_Works (\"a.b\",3)", 1)]
    [InlineData("mstest", "Cart_Param_Works", 0)]
    [InlineData("mstest", "Cart_Param_Works(1)", 0)]
    [InlineData("mstest", "b\",3)", 0)]
    [InlineData("nunit", "Cart_Param_Works(1)", 1)]
    [InlineData("nunit", "CartTests.Cart_Param_Works(2)", 1)]
    [InlineData("nunit", "Demo.Shop.CartTests.Cart_Param_Works(1)", 1)]
    [InlineData("nunit", "Cart_Dotted_Works(\"a.b\",3)", 1)]
    [InlineData("nunit", "Demo::Shop::CartTests::Cart_Dotted_Works(\"a.b\",3)", 1)]
    [InlineData("nunit", "Cart_Param_Works", 0)]
    [InlineData("nunit", "Cart_Dotted_Works", 0)]
    [InlineData("nunit", "b\",3)", 0)]
    [InlineData("nunit", "Cart_Dotted_Works(\"a", 0)]
    [InlineData("xunit-v2-junit", "Cart_Param_Works(x: 1)", 1)]
    [InlineData("xunit-v2-junit", "CartTests.Cart_Param_Works(x: 2)", 1)]
    [InlineData("xunit-v2-junit", "Cart_Dotted_Works(s: \"a.b\", x: 3)", 1)]
    [InlineData("xunit-v2-junit", "Demo.Shop.CartTests.Cart_Dotted_Works(s: \"a.b\", x: 3)", 1)]
    [InlineData("xunit-v2-junit", "Cart_Param_Works", 0)]
    [InlineData("xunit-v2-junit", "b\", x: 3)", 0)]
    [InlineData("nunit-junit", "Cart_Dotted_Works(\"a.b\",3)", 1)]
    [InlineData("nunit-junit", "CartTests.Cart_Dotted_Works(\"a.b\",3)", 1)]
    [InlineData("nunit-junit", "Cart_Dotted_Works", 0)]
    [InlineData("pytest", "test_param_works[1]", 1)]
    [InlineData("pytest", "test_dotted_works[a.b]", 1)]
    [InlineData("pytest", "TestCart.test_dotted_works[a.b]", 1)]
    [InlineData("pytest", "test_cart.TestCart.test_dotted_works[a.b]", 1)]
    [InlineData("pytest", "tests.test_cart.TestCart.test_dotted_works[a.b]", 1)]
    [InlineData("pytest", "test_dotted_works", 0)]
    [InlineData("pytest", "b]", 0)]
    [InlineData("pytest", "TestCart.test_dotted_works[a", 0)]
    [InlineData("surefire", "testParam[0]", 1)]
    [InlineData("surefire", "CartTest.testParam[0]", 1)]
    [InlineData("surefire", "com.example.CartTest.testParam[0]", 1)]
    [InlineData("surefire", "testParam", 0)]
    [InlineData("googletest", "Param/0", 1)]
    [InlineData("googletest", "Inst/CartTest.Param/0", 1)]
    [InlineData("googletest", "Inst/CartTest::Param/1", 1)]
    [InlineData("googletest", "CartTest.Param/0", 0)]
    [InlineData("qualified-junit", "Cart_Param_Works(1)", 1)]
    [InlineData("qualified-junit", "CartTests.Cart_Param_Works(1)", 1)]
    [InlineData("qualified-junit", "Demo.Shop.CartTests.Cart_Param_Works(1)", 1)]
    public void TraceMatrix_GetTestResult_ParameterizedNames_ArgumentsStayInLastSegment(
        string fixtureId,
        string link,
        int passes)
    {
        // Arrange: load the producer's results, which include parameterized tests
        var matrix = CreateMatrix([link], WriteFixture(TraceMatrixNameMatchingFixtures.Get(fixtureId)));

        // Act: look up the link
        var metrics = matrix.GetTestResult(link);

        // Assert: the expected number of passing executions and no failures
        Assert.Multiple(
            () => Assert.Equal(passes, metrics.Passes),
            () => Assert.Equal(0, metrics.Fails));
    }

    /// <summary>
    ///     Links that matched before qualified matching was introduced (the exact name written by the
    ///     producer, with or without a source) still produce the same counts.
    /// </summary>
    /// <param name="fixtureId">The fixture to load.</param>
    /// <param name="link">The link to look up.</param>
    /// <param name="passes">The expected passing executions.</param>
    /// <param name="fails">The expected failing executions.</param>
    [Theory]
    [InlineData("xunit-v3", "Cart_Total_SumsItems", 1, 0)]
    [InlineData("xunit-v3", "Cart_Fails_Always", 0, 1)]
    [InlineData("xunit-v3", "Shared_Method_Works", 2, 0)]
    [InlineData("xunit-v3", "XUNIT-V3@Shared_Method_Works", 2, 0)]
    [InlineData("xunit-v2", "Cart_Total_SumsItems", 1, 0)]
    [InlineData("mstest", "Cart_Fails_Always", 0, 1)]
    [InlineData("mstest", "Cart_Param_Works (2)", 1, 0)]
    [InlineData("nunit", "Cart_Param_Works(1)", 1, 0)]
    [InlineData("nunit", "nunit@Cart_Total_SumsItems", 1, 0)]
    [InlineData("xunit-v2-junit", "Cart_Fails_Always", 0, 1)]
    [InlineData("cpp-unittest", "MyNs::MyClass::MyMethod", 1, 0)]
    [InlineData("cpp-unittest", "MyNs::MyClass::FailingMethod", 0, 1)]
    [InlineData("cpp-unittest", "cpp@Outer::Inner::NestedClass::NestedMethod", 1, 0)]
    [InlineData("qualified-junit", "Demo.Shop.CartTests.Cart_Total_SumsItems", 1, 0)]
    [InlineData("surefire", "testTotal", 1, 0)]
    [InlineData("surefire", "testFails", 0, 1)]
    [InlineData("pytest", "test_total_sums_items", 1, 0)]
    [InlineData("googletest", "Total", 1, 0)]
    [InlineData("googletest", "Fails", 0, 1)]
    [InlineData("nunit", "Cart_Param_Works", 0, 0)]
    public void TraceMatrix_GetTestResult_LinkThatMatchedBefore_KeepsResult(
        string fixtureId,
        string link,
        int passes,
        int fails)
    {
        // Arrange: load the producer's results
        var matrix = CreateMatrix([link], WriteFixture(TraceMatrixNameMatchingFixtures.Get(fixtureId)));

        // Act: look up the link
        var metrics = matrix.GetTestResult(link);

        // Assert: the counts the exact-name lookup produced
        Assert.Equal((passes, fails), (metrics.Passes, metrics.Fails));
    }

    /// <summary>
    ///     Builds a link naming the primary test of a fixture at the requested specificity.
    /// </summary>
    /// <param name="fixture">The fixture whose primary test is named.</param>
    /// <param name="form">The link form.</param>
    /// <returns>The link text.</returns>
    private static string BuildLink(NameFixture fixture, LinkForm form)
    {
        // Segments in front of the method: namespace segments then the class
        string[] owner = [.. fixture.NamespaceSegments, fixture.Class];

        return form switch
        {
            LinkForm.Method => fixture.Method,
            LinkForm.ClassDot => $"{fixture.Class}.{fixture.Method}",
            LinkForm.ClassColon => $"{fixture.Class}::{fixture.Method}",
            LinkForm.NamespaceDot => $"{string.Join('.', owner)}.{fixture.Method}",
            LinkForm.NamespaceColon => $"{string.Join("::", owner)}::{fixture.Method}",
            LinkForm.NamespaceDotThenColon => $"{string.Join('.', owner)}::{fixture.Method}",
            LinkForm.NamespaceColonThenDot => $"{string.Join("::", owner)}.{fixture.Method}",
            _ => throw new ArgumentOutOfRangeException(nameof(form), form, null)
        };
    }

    /// <summary>
    ///     Builds a link that is close to, but does not name, the primary test of a fixture.
    /// </summary>
    /// <param name="fixture">The fixture whose primary test is imitated.</param>
    /// <param name="form">The non-matching form.</param>
    /// <returns>The link text.</returns>
    private static string BuildNonMatchingLink(NameFixture fixture, NonMatchingForm form)
    {
        var namespaces = fixture.NamespaceSegments;
        var full = string.Join('.', [.. namespaces, fixture.Class, fixture.Method]);

        return form switch
        {
            NonMatchingForm.PartialClassSegment => $"{fixture.Class[1..]}.{fixture.Method}",
            NonMatchingForm.WrongClass => $"WrongClass.{fixture.Method}",
            NonMatchingForm.WrongNamespace =>
                string.Join('.', [.. namespaces[..^1], "Other", fixture.Class, fixture.Method]),
            NonMatchingForm.ExtraLeadingSegment => $"Extra.{full}",
            NonMatchingForm.WrongCase => $"{fixture.Class}.{fixture.Method.ToUpperInvariant()}",
            NonMatchingForm.SkippedClass => $"{namespaces[^1]}.{fixture.Method}",
            NonMatchingForm.EmptyLeadingSegment => $".{fixture.Method}",
            NonMatchingForm.EmptyMiddleSegment => $"{fixture.Class}..{fixture.Method}",
            _ => throw new ArgumentOutOfRangeException(nameof(form), form, null)
        };
    }

    /// <summary>
    ///     Determines whether a link form names the namespace.
    /// </summary>
    /// <param name="form">The link form.</param>
    /// <returns><c>true</c> when the form includes the namespace segments.</returns>
    private static bool IsNamespaceForm(LinkForm form) =>
        form is LinkForm.NamespaceDot or LinkForm.NamespaceColon or
            LinkForm.NamespaceDotThenColon or LinkForm.NamespaceColonThenDot;

    /// <summary>
    ///     Writes a fixture to the temporary directory under its identifier.
    /// </summary>
    /// <param name="fixture">The fixture to write.</param>
    /// <returns>The path of the written file.</returns>
    private string WriteFixture(NameFixture fixture) => WriteContent(fixture.FileName, fixture.Content);

    /// <summary>
    ///     Writes result file content to the temporary directory.
    /// </summary>
    /// <param name="fileName">The file name (its base name is the source for source filters).</param>
    /// <param name="content">The file content.</param>
    /// <returns>The path of the written file.</returns>
    private string WriteContent(string fileName, string content)
    {
        var path = _testDirectory.GetFilePath(fileName);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    /// <summary>
    ///     Creates a trace matrix over result files for one requirement that lists the given test links.
    /// </summary>
    /// <param name="links">The test links of the requirement.</param>
    /// <param name="resultFiles">The result files to load.</param>
    /// <returns>The trace matrix.</returns>
    private TraceMatrix CreateMatrix(IEnumerable<string> links, params string[] resultFiles)
    {
        // Write the requirement; JSON string escaping is valid YAML double-quoted escaping
        var yaml = new StringBuilder();
        yaml.AppendLine("sections:");
        yaml.AppendLine("  - title: Name Matching");
        yaml.AppendLine("    requirements:");
        yaml.AppendLine($"      - id: {RequirementId}");
        yaml.AppendLine("        title: The system shall be verified by the linked tests.");
        yaml.AppendLine("        tests:");
        foreach (var link in links)
        {
            yaml.AppendLine($"          - {JsonSerializer.Serialize(link)}");
        }

        var requirementsPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(requirementsPath, yaml.ToString());

        // Load it and build the matrix
        var loadResult = Requirements.Load(requirementsPath);
        Assert.NotNull(loadResult.Requirements);
        return new TraceMatrix(loadResult.Requirements, resultFiles);
    }
}

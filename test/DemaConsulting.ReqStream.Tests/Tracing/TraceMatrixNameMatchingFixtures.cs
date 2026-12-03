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

// The adapter identifiers in the real fixtures (executor URIs written by the test adapters) are kept as the
// adapters wrote them; they are not words.
// textlint:ignore cppunittestexecutor netcore testexecutor

namespace DemaConsulting.ReqStream.Tests.Tracing;

/// <summary>
///     Where a test result fixture came from.
/// </summary>
internal enum FixtureProvenance
{
    /// <summary>Output of the real producer, trimmed (GUIDs, paths, machine names, stack traces removed).</summary>
    Real,

    /// <summary>Written by hand from the producer's documented format; no producer was run.</summary>
    HandWritten
}

/// <summary>
///     Describes one embedded test result fixture and the test it is expected to contain.
/// </summary>
/// <param name="Id">Unique identifier; also the file base name used to test source filters.</param>
/// <param name="Provenance">Whether the content is real producer output or hand-written.</param>
/// <param name="Producer">The producer that wrote (or is imitated by) the content.</param>
/// <param name="Extension">File extension to write the content with (<c>.trx</c> or <c>.xml</c>).</param>
/// <param name="Content">The result file text.</param>
/// <param name="Namespace">
///     Dotted namespace of the primary test's class (empty for the global namespace).
/// </param>
/// <param name="Class">Simple class name of the primary test.</param>
/// <param name="Method">Method name of the primary test; it passes exactly once and is unique in the file.</param>
/// <param name="SharedMethod">Method name present, passing, in both <paramref name="Class"/> and
/// <paramref name="OtherClass"/> (null when the fixture has no such pair).</param>
/// <param name="OtherClass">Simple name of the second class holding <paramref name="SharedMethod"/>.</param>
internal sealed record NameFixture(
    string Id,
    FixtureProvenance Provenance,
    string Producer,
    string Extension,
    string Content,
    string Namespace,
    string Class,
    string Method,
    string? SharedMethod,
    string? OtherClass)
{
    /// <summary>Gets the file name the fixture is written to.</summary>
    public string FileName => Id + Extension;

    /// <summary>Gets the namespace segments (empty for the global namespace).</summary>
    public string[] NamespaceSegments => Namespace.Length == 0 ? [] : Namespace.Split('.');

    /// <inheritdoc />
    public override string ToString() => Id;
}

/// <summary>
///     Embedded test result fixtures for the test-name matching tests. Every fixture is a string so that
///     no test reads a repository file at run time.
/// </summary>
/// <remarks>
///     Real fixtures were produced by running the named framework against a small demo project
///     (classes <c>Demo.Shop.CartTests</c> and <c>Demo.Shop.OrderTests</c>) and trimmed by hand. Trimming
///     removed machine names, file paths, timings, stack traces, console output and summaries, and replaced
///     GUIDs with short identifiers; it did not change any <c>className</c>, <c>name</c>, <c>classname</c>
///     or outcome.
///     Hand-written fixtures are marked <c>HAND-WRITTEN</c> on each member.
/// </remarks>
internal static class TraceMatrixNameMatchingFixtures
{
    /// <summary>
    ///     REAL: native C++ (Microsoft CppUnitTest) TRX from vstest 18.6. <c>className</c> is dotted and
    ///     <c>name</c> is the full <c>Ns::Class::Method</c>.
    /// </summary>
    public const string CppUnitTestTrx = """
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun id="cpp-run" name="cpp" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Results>
            <UnitTestResult executionId="e1" testId="t1" testName="GlobalMethod" outcome="Passed" />
            <UnitTestResult executionId="e2" testId="t2" testName="FailingMethod" outcome="Failed">
              <Output>
                <ErrorInfo>
                  <Message>Assert failed. Expected:&lt;1&gt; Actual:&lt;2&gt;</Message>
                </ErrorInfo>
              </Output>
            </UnitTestResult>
            <UnitTestResult executionId="e3" testId="t3" testName="MyMethod" outcome="Passed" />
            <UnitTestResult executionId="e4" testId="t4" testName="NestedMethod" outcome="Passed" />
            <UnitTestResult executionId="e5" testId="t5" testName="AttributedMethod" outcome="Passed" />
          </Results>
          <TestDefinitions>
            <UnitTest name="FailingMethod" id="t2">
              <Execution id="e2" />
              <TestMethod adapterTypeName="executor://cppunittestexecutor/v1" className="MyNs.MyClass" name="MyNs::MyClass::FailingMethod" />
            </UnitTest>
            <UnitTest name="GlobalMethod" id="t1">
              <Execution id="e1" />
              <TestMethod adapterTypeName="executor://cppunittestexecutor/v1" className="GlobalClass" name="GlobalClass::GlobalMethod" />
            </UnitTest>
            <UnitTest name="AttributedMethod" id="t5">
              <Execution id="e5" />
              <TestMethod adapterTypeName="executor://cppunittestexecutor/v1" className="MyNs.MyClass" name="MyNs::MyClass::AttributedMethod" />
            </UnitTest>
            <UnitTest name="MyMethod" id="t3">
              <Execution id="e3" />
              <TestMethod adapterTypeName="executor://cppunittestexecutor/v1" className="MyNs.MyClass" name="MyNs::MyClass::MyMethod" />
            </UnitTest>
            <UnitTest name="NestedMethod" id="t4">
              <Execution id="e4" />
              <TestMethod adapterTypeName="executor://cppunittestexecutor/v1" className="Outer.Inner.NestedClass" name="Outer::Inner::NestedClass::NestedMethod" />
            </UnitTest>
          </TestDefinitions>
        </TestRun>
        """;

    /// <summary>
    ///     REAL: xUnit v3 TRX written by <c>--report-trx</c> (Microsoft.Testing.Platform). The method name is
    ///     bare, also for theory rows (the arguments are only in <c>UnitTestResult/@testName</c>, which is not
    ///     read).
    /// </summary>
    public const string XUnitV3Trx = """
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun id="xv3-run" name="xv3" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Results>
            <UnitTestResult executionId="e1" testId="t1" testName="Demo.Shop.CartTests.Shared_Method_Works" outcome="Passed" />
            <UnitTestResult executionId="e2" testId="t2" testName="Demo.Shop.OrderTests.Shared_Method_Works" outcome="Passed" />
            <UnitTestResult executionId="e3" testId="t3" testName="Demo.Shop.CartTests.Cart_Param_Works(x: 2)" outcome="Passed" />
            <UnitTestResult executionId="e4" testId="t4" testName="Demo.Shop.CartTests.Cart_Param_Works(x: 1)" outcome="Passed" />
            <UnitTestResult executionId="e5" testId="t5" testName="Demo.Shop.CartTests.Cart_Total_SumsItems" outcome="Passed" />
            <UnitTestResult executionId="e6" testId="t6" testName="Demo.Shop.CartTests.Cart_Fails_Always" outcome="Failed">
              <Output>
                <ErrorInfo>
                  <Message>x</Message>
                </ErrorInfo>
              </Output>
            </UnitTestResult>
            <UnitTestResult executionId="e7" testId="t7" testName="Demo.Shop.CartTests.Cart_Dotted_Works(s: &quot;a.b&quot;, x: 3)" outcome="Passed" />
          </Results>
          <TestDefinitions>
            <UnitTest name="Demo.Shop.CartTests.Shared_Method_Works" id="t1">
              <Execution id="e1" />
              <TestMethod adapterTypeName="executor://30ea7c6e-dd24-4152-a360-1387158cd41d/4.0.3" className="Demo.Shop.CartTests" name="Shared_Method_Works" />
            </UnitTest>
            <UnitTest name="Demo.Shop.OrderTests.Shared_Method_Works" id="t2">
              <Execution id="e2" />
              <TestMethod adapterTypeName="executor://30ea7c6e-dd24-4152-a360-1387158cd41d/4.0.3" className="Demo.Shop.OrderTests" name="Shared_Method_Works" />
            </UnitTest>
            <UnitTest name="Demo.Shop.CartTests.Cart_Param_Works(x: 2)" id="t3">
              <Execution id="e3" />
              <TestMethod adapterTypeName="executor://30ea7c6e-dd24-4152-a360-1387158cd41d/4.0.3" className="Demo.Shop.CartTests" name="Cart_Param_Works" />
            </UnitTest>
            <UnitTest name="Demo.Shop.CartTests.Cart_Param_Works(x: 1)" id="t4">
              <Execution id="e4" />
              <TestMethod adapterTypeName="executor://30ea7c6e-dd24-4152-a360-1387158cd41d/4.0.3" className="Demo.Shop.CartTests" name="Cart_Param_Works" />
            </UnitTest>
            <UnitTest name="Demo.Shop.CartTests.Cart_Total_SumsItems" id="t5">
              <Execution id="e5" />
              <TestMethod adapterTypeName="executor://30ea7c6e-dd24-4152-a360-1387158cd41d/4.0.3" className="Demo.Shop.CartTests" name="Cart_Total_SumsItems" />
            </UnitTest>
            <UnitTest name="Demo.Shop.CartTests.Cart_Fails_Always" id="t6">
              <Execution id="e6" />
              <TestMethod adapterTypeName="executor://30ea7c6e-dd24-4152-a360-1387158cd41d/4.0.3" className="Demo.Shop.CartTests" name="Cart_Fails_Always" />
            </UnitTest>
            <UnitTest name="Demo.Shop.CartTests.Cart_Dotted_Works(s: &quot;a.b&quot;, x: 3)" id="t7">
              <Execution id="e7" />
              <TestMethod adapterTypeName="executor://30ea7c6e-dd24-4152-a360-1387158cd41d/4.0.3" className="Demo.Shop.CartTests" name="Cart_Dotted_Works" />
            </UnitTest>
          </TestDefinitions>
        </TestRun>
        """;

    /// <summary>
    ///     REAL: xUnit v2 TRX written by the VSTest adapter. The method name is bare, also for theory rows.
    /// </summary>
    public const string XUnitV2Trx = """
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun id="xv2-run" name="xv2" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Results>
            <UnitTestResult executionId="e1" testId="t1" testName="Demo.Shop.CartTests.Cart_Param_Works(x: 1)" outcome="Passed" />
            <UnitTestResult executionId="e2" testId="t2" testName="Demo.Shop.CartTests.Cart_Param_Works(x: 2)" outcome="Passed" />
            <UnitTestResult executionId="e3" testId="t3" testName="Demo.Shop.OrderTests.Shared_Method_Works" outcome="Passed" />
            <UnitTestResult executionId="e4" testId="t4" testName="Demo.Shop.CartTests.Cart_Total_SumsItems" outcome="Passed" />
            <UnitTestResult executionId="e5" testId="t5" testName="Demo.Shop.CartTests.Cart_Fails_Always" outcome="Failed">
              <Output>
                <ErrorInfo>
                  <Message>x</Message>
                </ErrorInfo>
              </Output>
            </UnitTestResult>
            <UnitTestResult executionId="e6" testId="t6" testName="Demo.Shop.CartTests.Cart_Dotted_Works(s: &quot;a.b&quot;, x: 3)" outcome="Passed" />
            <UnitTestResult executionId="e7" testId="t7" testName="Demo.Shop.CartTests.Shared_Method_Works" outcome="Passed" />
          </Results>
          <TestDefinitions>
            <UnitTest name="Demo.Shop.CartTests.Cart_Param_Works(x: 1)" id="t1">
              <Execution id="e1" />
              <TestMethod adapterTypeName="executor://xunit/VsTestRunner3/netcore/" className="Demo.Shop.CartTests" name="Cart_Param_Works" />
            </UnitTest>
            <UnitTest name="Demo.Shop.CartTests.Cart_Param_Works(x: 2)" id="t2">
              <Execution id="e2" />
              <TestMethod adapterTypeName="executor://xunit/VsTestRunner3/netcore/" className="Demo.Shop.CartTests" name="Cart_Param_Works" />
            </UnitTest>
            <UnitTest name="Demo.Shop.OrderTests.Shared_Method_Works" id="t3">
              <Execution id="e3" />
              <TestMethod adapterTypeName="executor://xunit/VsTestRunner3/netcore/" className="Demo.Shop.OrderTests" name="Shared_Method_Works" />
            </UnitTest>
            <UnitTest name="Demo.Shop.CartTests.Cart_Total_SumsItems" id="t4">
              <Execution id="e4" />
              <TestMethod adapterTypeName="executor://xunit/VsTestRunner3/netcore/" className="Demo.Shop.CartTests" name="Cart_Total_SumsItems" />
            </UnitTest>
            <UnitTest name="Demo.Shop.CartTests.Cart_Fails_Always" id="t5">
              <Execution id="e5" />
              <TestMethod adapterTypeName="executor://xunit/VsTestRunner3/netcore/" className="Demo.Shop.CartTests" name="Cart_Fails_Always" />
            </UnitTest>
            <UnitTest name="Demo.Shop.CartTests.Cart_Dotted_Works(s: &quot;a.b&quot;, x: 3)" id="t6">
              <Execution id="e6" />
              <TestMethod adapterTypeName="executor://xunit/VsTestRunner3/netcore/" className="Demo.Shop.CartTests" name="Cart_Dotted_Works" />
            </UnitTest>
            <UnitTest name="Demo.Shop.CartTests.Shared_Method_Works" id="t7">
              <Execution id="e7" />
              <TestMethod adapterTypeName="executor://xunit/VsTestRunner3/netcore/" className="Demo.Shop.CartTests" name="Shared_Method_Works" />
            </UnitTest>
          </TestDefinitions>
        </TestRun>
        """;

    /// <summary>
    ///     REAL: MSTest.Sdk TRX (Microsoft.Testing.Platform). The method name is bare, but theory rows keep
    ///     their arguments after a space: <c>Cart_Param_Works (1)</c>.
    /// </summary>
    public const string MsTestTrx = """
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun id="mstest-run" name="mstest" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Results>
            <UnitTestResult executionId="e1" testId="t1" testName="Cart_Total_SumsItems" outcome="Passed" />
            <UnitTestResult executionId="e2" testId="t2" testName="Shared_Method_Works" outcome="Passed" />
            <UnitTestResult executionId="e3" testId="t3" testName="Cart_Fails_Always" outcome="Failed">
              <Output>
                <ErrorInfo>
                  <Message>x</Message>
                </ErrorInfo>
              </Output>
            </UnitTestResult>
            <UnitTestResult executionId="e4" testId="t4" testName="Cart_Param_Works (1)" outcome="Passed" />
            <UnitTestResult executionId="e5" testId="t5" testName="Cart_Param_Works (2)" outcome="Passed" />
            <UnitTestResult executionId="e6" testId="t6" testName="Cart_Dotted_Works (&quot;a.b&quot;,3)" outcome="Passed" />
            <UnitTestResult executionId="e7" testId="t7" testName="Shared_Method_Works" outcome="Passed" />
          </Results>
          <TestDefinitions>
            <UnitTest name="Cart_Total_SumsItems" id="t1">
              <Execution id="e1" />
              <TestMethod adapterTypeName="executor://MSTest.Sdk/3.9.3" className="Demo.Shop.CartTests" name="Cart_Total_SumsItems" />
            </UnitTest>
            <UnitTest name="Shared_Method_Works" id="t2">
              <Execution id="e2" />
              <TestMethod adapterTypeName="executor://MSTest.Sdk/3.9.3" className="Demo.Shop.CartTests" name="Shared_Method_Works" />
            </UnitTest>
            <UnitTest name="Cart_Fails_Always" id="t3">
              <Execution id="e3" />
              <TestMethod adapterTypeName="executor://MSTest.Sdk/3.9.3" className="Demo.Shop.CartTests" name="Cart_Fails_Always" />
            </UnitTest>
            <UnitTest name="Cart_Param_Works (1)" id="t4">
              <Execution id="e4" />
              <TestMethod adapterTypeName="executor://MSTest.Sdk/3.9.3" className="Demo.Shop.CartTests" name="Cart_Param_Works (1)" />
            </UnitTest>
            <UnitTest name="Cart_Param_Works (2)" id="t5">
              <Execution id="e5" />
              <TestMethod adapterTypeName="executor://MSTest.Sdk/3.9.3" className="Demo.Shop.CartTests" name="Cart_Param_Works (2)" />
            </UnitTest>
            <UnitTest name="Cart_Dotted_Works (&quot;a.b&quot;,3)" id="t6">
              <Execution id="e6" />
              <TestMethod adapterTypeName="executor://MSTest.Sdk/3.9.3" className="Demo.Shop.CartTests" name="Cart_Dotted_Works (&quot;a.b&quot;,3)" />
            </UnitTest>
            <UnitTest name="Shared_Method_Works" id="t7">
              <Execution id="e7" />
              <TestMethod adapterTypeName="executor://MSTest.Sdk/3.9.3" className="Demo.Shop.OrderTests" name="Shared_Method_Works" />
            </UnitTest>
          </TestDefinitions>
        </TestRun>
        """;

    /// <summary>
    ///     REAL: NUnit TRX written by the VSTest adapter. Theory rows keep their arguments without a space:
    ///     <c>Cart_Param_Works(1)</c>.
    /// </summary>
    public const string NUnitTrx = """
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun id="nunit-run" name="nunit" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Results>
            <UnitTestResult executionId="e1" testId="t1" testName="Shared_Method_Works" outcome="Passed" />
            <UnitTestResult executionId="e2" testId="t2" testName="Cart_Total_SumsItems" outcome="Passed" />
            <UnitTestResult executionId="e3" testId="t3" testName="Cart_Param_Works(1)" outcome="Passed" />
            <UnitTestResult executionId="e4" testId="t4" testName="Shared_Method_Works" outcome="Passed" />
            <UnitTestResult executionId="e5" testId="t5" testName="Cart_Fails_Always" outcome="Failed">
              <Output>
                <ErrorInfo>
                  <Message>x</Message>
                </ErrorInfo>
              </Output>
            </UnitTestResult>
            <UnitTestResult executionId="e6" testId="t6" testName="Cart_Dotted_Works(&quot;a.b&quot;,3)" outcome="Passed" />
            <UnitTestResult executionId="e7" testId="t7" testName="Cart_Param_Works(2)" outcome="Passed" />
          </Results>
          <TestDefinitions>
            <UnitTest name="Shared_Method_Works" id="t4">
              <Execution id="e4" />
              <TestMethod adapterTypeName="executor://nunit3testexecutor/" className="Demo.Shop.CartTests" name="Shared_Method_Works" />
            </UnitTest>
            <UnitTest name="Cart_Fails_Always" id="t5">
              <Execution id="e5" />
              <TestMethod adapterTypeName="executor://nunit3testexecutor/" className="Demo.Shop.CartTests" name="Cart_Fails_Always" />
            </UnitTest>
            <UnitTest name="Cart_Param_Works(2)" id="t7">
              <Execution id="e7" />
              <TestMethod adapterTypeName="executor://nunit3testexecutor/" className="Demo.Shop.CartTests" name="Cart_Param_Works(2)" />
            </UnitTest>
            <UnitTest name="Cart_Dotted_Works(&quot;a.b&quot;,3)" id="t6">
              <Execution id="e6" />
              <TestMethod adapterTypeName="executor://nunit3testexecutor/" className="Demo.Shop.CartTests" name="Cart_Dotted_Works(&quot;a.b&quot;,3)" />
            </UnitTest>
            <UnitTest name="Cart_Param_Works(1)" id="t3">
              <Execution id="e3" />
              <TestMethod adapterTypeName="executor://nunit3testexecutor/" className="Demo.Shop.CartTests" name="Cart_Param_Works(1)" />
            </UnitTest>
            <UnitTest name="Shared_Method_Works" id="t1">
              <Execution id="e1" />
              <TestMethod adapterTypeName="executor://nunit3testexecutor/" className="Demo.Shop.OrderTests" name="Shared_Method_Works" />
            </UnitTest>
            <UnitTest name="Cart_Total_SumsItems" id="t2">
              <Execution id="e2" />
              <TestMethod adapterTypeName="executor://nunit3testexecutor/" className="Demo.Shop.CartTests" name="Cart_Total_SumsItems" />
            </UnitTest>
          </TestDefinitions>
        </TestRun>
        """;

    /// <summary>
    ///     REAL: JUnit XML written by JunitXml.TestLogger on xUnit v2. Theory rows carry named arguments
    ///     (<c>Cart_Param_Works(x: 1)</c>).
    /// </summary>
    public const string XUnitV2JUnitXml = """
        <testsuites>
          <testsuite name="xv2.dll" tests="7" skipped="0" failures="1" errors="0">
            <testcase classname="Demo.Shop.CartTests" name="Cart_Total_SumsItems" time="0.0021862" />
            <testcase classname="Demo.Shop.OrderTests" name="Shared_Method_Works" time="0.0021723" />
            <testcase classname="Demo.Shop.CartTests" name="Cart_Fails_Always" time="0.0017078">
              <failure type="failure" message="x">at Demo.Shop.CartTests.Cart_Fails_Always()</failure>
            </testcase>
            <testcase classname="Demo.Shop.CartTests" name="Cart_Param_Works(x: 1)" time="0.0000413" />
            <testcase classname="Demo.Shop.CartTests" name="Cart_Param_Works(x: 2)" time="0.0001640" />
            <testcase classname="Demo.Shop.CartTests" name="Cart_Dotted_Works(s: &quot;a.b&quot;, x: 3)" time="0.0000422" />
            <testcase classname="Demo.Shop.CartTests" name="Shared_Method_Works" time="0.0000354" />
          </testsuite>
        </testsuites>
        """;

    /// <summary>
    ///     REAL: JUnit XML written by JunitXml.TestLogger on NUnit. Theory rows carry positional arguments
    ///     (<c>Cart_Param_Works(1)</c>).
    /// </summary>
    public const string NUnitJUnitXml = """
        <testsuites>
          <testsuite name="tests.dll" tests="7" skipped="0" failures="1" errors="0">
            <testcase classname="Demo.Shop.CartTests" name="Cart_Dotted_Works(&quot;a.b&quot;,3)" time="0.0017920" />
            <testcase classname="Demo.Shop.CartTests" name="Cart_Fails_Always" time="0.0165130">
              <failure type="failure" message="x">at Demo.Shop.CartTests.Cart_Fails_Always()</failure>
            </testcase>
            <testcase classname="Demo.Shop.CartTests" name="Cart_Param_Works(1)" time="0.0000450" />
            <testcase classname="Demo.Shop.CartTests" name="Cart_Param_Works(2)" time="0.0001240" />
            <testcase classname="Demo.Shop.CartTests" name="Cart_Total_SumsItems" time="0.0000430" />
            <testcase classname="Demo.Shop.CartTests" name="Shared_Method_Works" time="0.0000260" />
            <testcase classname="Demo.Shop.OrderTests" name="Shared_Method_Works" time="0.0000300" />
          </testsuite>
        </testsuites>
        """;

    /// <summary>
    ///     REAL: pytest JUnit XML report (pytest 9.1.1). <c>classname</c> is the dotted module path plus the
    ///     class; a module-level test has the module as its <c>classname</c>; parameter ids use brackets and
    ///     may contain dots (<c>test_dotted_works[a.b]</c>).
    /// </summary>
    public const string PytestXml = """
        <?xml version="1.0" encoding="utf-8"?>
        <testsuites name="pytest tests">
          <testsuite name="pytest" errors="0" failures="1" skipped="0" tests="8">
            <testcase classname="tests.test_cart.TestCart" name="test_total_sums_items" time="0.000" />
            <testcase classname="tests.test_cart.TestCart" name="test_shared_method_works" time="0.000" />
            <testcase classname="tests.test_cart.TestCart" name="test_fails_always" time="0.000">
              <failure message="assert False">assert False</failure>
            </testcase>
            <testcase classname="tests.test_cart.TestCart" name="test_param_works[1]" time="0.000" />
            <testcase classname="tests.test_cart.TestCart" name="test_param_works[2]" time="0.000" />
            <testcase classname="tests.test_cart.TestCart" name="test_dotted_works[a.b]" time="0.000" />
            <testcase classname="tests.test_cart.TestOrder" name="test_shared_method_works" time="0.000" />
            <testcase classname="tests.test_cart" name="test_module_level" time="0.000" />
          </testsuite>
        </testsuites>
        """;

    /// <summary>
    ///     HAND-WRITTEN variant of a real JUnit file: the <c>name</c> already starts with the class path
    ///     (some producers write the fully qualified test name). No producer was run.
    /// </summary>
    public const string QualifiedNameJUnitXml = """
        <testsuites>
          <testsuite name="qualified.dll" tests="4" skipped="0" failures="0" errors="0">
            <testcase classname="Demo.Shop.CartTests" name="Demo.Shop.CartTests.Cart_Total_SumsItems" time="0.001" />
            <testcase classname="Demo.Shop.CartTests" name="Demo.Shop.CartTests.Shared_Method_Works" time="0.001" />
            <testcase classname="Demo.Shop.OrderTests" name="Demo.Shop.OrderTests.Shared_Method_Works" time="0.001" />
            <testcase classname="Demo.Shop.CartTests" name="Demo.Shop.CartTests.Cart_Param_Works(1)" time="0.001" />
          </testsuite>
        </testsuites>
        """;

    /// <summary>
    ///     HAND-WRITTEN from the documented Maven Surefire report format (no Maven was run): a bare
    ///     <c>testsuite</c> root, Java package as the namespace, JUnit 4 parameter labels in brackets.
    /// </summary>
    public const string SurefireXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <testsuite name="com.example.CartTest" time="0.012" tests="5" errors="0" skipped="0" failures="1">
          <testcase name="testTotal" classname="com.example.CartTest" time="0.003" />
          <testcase name="testShared" classname="com.example.CartTest" time="0.001" />
          <testcase name="testShared" classname="com.example.OrderTest" time="0.001" />
          <testcase name="testFails" classname="com.example.CartTest" time="0.002">
            <failure message="expected: &lt;1&gt; but was: &lt;2&gt;" type="java.lang.AssertionError">java.lang.AssertionError</failure>
          </testcase>
          <testcase name="testParam[0]" classname="com.example.CartTest" time="0.001" />
        </testsuite>
        """;

    /// <summary>
    ///     HAND-WRITTEN from the documented GoogleTest XML output (no GoogleTest was run): no namespace, the
    ///     test suite as <c>classname</c>, and a value-parameterized suite named <c>Inst/CartTest</c> with
    ///     tests named <c>Param/0</c>.
    /// </summary>
    public const string GoogleTestXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <testsuites tests="6" failures="1" disabled="0" errors="0" name="AllTests">
          <testsuite name="CartTest" tests="3" failures="1" disabled="0" errors="0">
            <testcase name="Total" status="run" result="completed" time="0" classname="CartTest" />
            <testcase name="Shared" status="run" result="completed" time="0" classname="CartTest" />
            <testcase name="Fails" status="run" result="completed" time="0" classname="CartTest">
              <failure message="Expected equality" type="" />
            </testcase>
          </testsuite>
          <testsuite name="OrderTest" tests="1" failures="0" disabled="0" errors="0">
            <testcase name="Shared" status="run" result="completed" time="0" classname="OrderTest" />
          </testsuite>
          <testsuite name="Inst/CartTest" tests="2" failures="0" disabled="0" errors="0">
            <testcase name="Param/0" status="run" result="completed" time="0" classname="Inst/CartTest" />
            <testcase name="Param/1" status="run" result="completed" time="0" classname="Inst/CartTest" />
          </testsuite>
        </testsuites>
        """;

    /// <summary>
    ///     HAND-WRITTEN: JUnit XML in which the same method passes in one class and fails in another.
    /// </summary>
    public const string SharedFailureJUnitXml = """
        <testsuites>
          <testsuite name="shared.dll" tests="2" skipped="0" failures="1" errors="0">
            <testcase classname="Demo.Shop.CartTests" name="Shared_Method_Works" time="0.001" />
            <testcase classname="Demo.Shop.OrderTests" name="Shared_Method_Works" time="0.001">
              <failure type="failure" message="x">x</failure>
            </testcase>
          </testsuite>
        </testsuites>
        """;

    /// <summary>
    ///     HAND-WRITTEN: a TRX whose test method has no <c>className</c> (the name is the only identity).
    /// </summary>
    public const string NoClassNameTrx = """
        <?xml version="1.0" encoding="utf-8"?>
        <TestRun id="no-class-run" name="no-class" xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
          <Results>
            <UnitTestResult executionId="e1" testId="t1" testName="Plain_Test" outcome="Passed" />
          </Results>
          <TestDefinitions>
            <UnitTest name="Plain_Test" id="t1">
              <Execution id="e1" />
              <TestMethod name="Plain_Test" />
            </UnitTest>
          </TestDefinitions>
        </TestRun>
        """;

    /// <summary>
    ///     HAND-WRITTEN: JUnit XML whose <c>classname</c> is the placeholder <c>DefaultSuite</c>, which the
    ///     reader turns into an empty class name.
    /// </summary>
    public const string DefaultSuiteJUnitXml = """
        <testsuites>
          <testsuite name="default" tests="1" skipped="0" failures="0" errors="0">
            <testcase classname="DefaultSuite" name="Plain_Test" time="0.001" />
          </testsuite>
        </testsuites>
        """;

    /// <summary>
    ///     HAND-WRITTEN: JUnit XML whose <c>name</c> carries only part of the class path, as some producers
    ///     write the class-relative name. One name repeats the last class segment, one the last two, and
    ///     one equals the last class segment and so has no segment of its own to drop.
    /// </summary>
    public const string PartialClassPathJUnitXml = """
        <testsuites>
          <testsuite name="partial.dll" tests="3" skipped="0" failures="0" errors="0">
            <testcase classname="Demo.Shop.CartTests" name="CartTests.Cart_Total_SumsItems" time="0.001" />
            <testcase classname="Demo.Shop.CartTests" name="Shop.CartTests.Cart_Tax_Applies" time="0.001" />
            <testcase classname="Demo.Shop.CartTests" name="CartTests" time="0.001" />
          </testsuite>
        </testsuites>
        """;

    /// <summary>
    ///     The fixtures used by the data-driven matrix. Each names one primary test (a unique, passing test)
    ///     and, where the file has one, a method shared by two classes.
    /// </summary>
    public static IReadOnlyList<NameFixture> All { get; } =
    [
        new("cpp-unittest", FixtureProvenance.Real, "CppUnitTest TRX (native C++)", ".trx", CppUnitTestTrx,
            "MyNs", "MyClass", "MyMethod", null, null),
        new("xunit-v3", FixtureProvenance.Real, "xUnit v3 TRX (MTP)", ".trx", XUnitV3Trx,
            "Demo.Shop", "CartTests", "Cart_Total_SumsItems", "Shared_Method_Works", "OrderTests"),
        new("xunit-v2", FixtureProvenance.Real, "xUnit v2 TRX (VSTest)", ".trx", XUnitV2Trx,
            "Demo.Shop", "CartTests", "Cart_Total_SumsItems", "Shared_Method_Works", "OrderTests"),
        new("mstest", FixtureProvenance.Real, "MSTest.Sdk TRX (MTP)", ".trx", MsTestTrx,
            "Demo.Shop", "CartTests", "Cart_Total_SumsItems", "Shared_Method_Works", "OrderTests"),
        new("nunit", FixtureProvenance.Real, "NUnit TRX (VSTest)", ".trx", NUnitTrx,
            "Demo.Shop", "CartTests", "Cart_Total_SumsItems", "Shared_Method_Works", "OrderTests"),
        new("xunit-v2-junit", FixtureProvenance.Real, "JUnit XML (JunitXml.TestLogger, xUnit v2)", ".xml", XUnitV2JUnitXml,
            "Demo.Shop", "CartTests", "Cart_Total_SumsItems", "Shared_Method_Works", "OrderTests"),
        new("nunit-junit", FixtureProvenance.Real, "JUnit XML (JunitXml.TestLogger, NUnit)", ".xml", NUnitJUnitXml,
            "Demo.Shop", "CartTests", "Cart_Total_SumsItems", "Shared_Method_Works", "OrderTests"),
        new("pytest", FixtureProvenance.Real, "pytest JUnit XML report", ".xml", PytestXml,
            "tests.test_cart", "TestCart", "test_total_sums_items", "test_shared_method_works", "TestOrder"),
        new("qualified-junit", FixtureProvenance.HandWritten, "JUnit XML with fully qualified names", ".xml", QualifiedNameJUnitXml,
            "Demo.Shop", "CartTests", "Cart_Total_SumsItems", "Shared_Method_Works", "OrderTests"),
        new("surefire", FixtureProvenance.HandWritten, "Maven Surefire JUnit XML", ".xml", SurefireXml,
            "com.example", "CartTest", "testTotal", "testShared", "OrderTest"),
        new("googletest", FixtureProvenance.HandWritten, "GoogleTest XML", ".xml", GoogleTestXml,
            "", "CartTest", "Total", "Shared", "OrderTest")
    ];

    /// <summary>
    ///     Gets a fixture by identifier.
    /// </summary>
    /// <param name="id">The fixture identifier.</param>
    /// <returns>The fixture.</returns>
    /// <exception cref="KeyNotFoundException">Thrown when no fixture has the identifier.</exception>
    public static NameFixture Get(string id) =>
        All.FirstOrDefault(f => f.Id == id) ?? throw new KeyNotFoundException($"Unknown fixture '{id}'.");
}

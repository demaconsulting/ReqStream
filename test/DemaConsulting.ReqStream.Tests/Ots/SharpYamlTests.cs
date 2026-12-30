// Copyright (c) DEMA Consulting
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

using System.Reflection;
using SharpYaml;
using SharpYaml.Events;

namespace DemaConsulting.ReqStream.Tests.Ots;

/// <summary>
/// Verification of the SharpYaml behaviors that ReqStream relies on.
/// </summary>
/// <remarks>
/// SharpYaml is a runtime OTS item. ReqStream's own tests show it working through the requirements loader;
/// these tests record, directly against the library, the behaviors that the loader builds on (the event stream with
/// raw scalar text, tags, anchors, aliases, and zero-based marks; the nesting limit; the character set; the error
/// reason and mark), so that a SharpYaml upgrade that changes one of them fails here first, whichever version the
/// build resolves. They use only the
/// public event API of the package and never its unbounded model loader.
/// </remarks>
public class SharpYamlTests
{
    /// <summary>
    /// The nesting limit that the requirements loader passes to the parser.
    /// </summary>
    private const int MaxDepth = 64;

    /// <summary>
    /// Reads a text with the event parser at the fixed nesting limit.
    /// </summary>
    /// <remarks>
    /// Each event is described as soon as it is read, because the parser can reuse one event object for the next.
    /// </remarks>
    /// <param name="text">The YAML text.</param>
    /// <returns>The description of every event, in stream order.</returns>
    private static List<string> ReadEvents(string text)
    {
        using var reader = new StringReader(text);
        var parser = Parser.CreateParser(reader, MaxDepth);
        var events = new List<string>();
        while (parser.MoveNext())
        {
            var current = parser.Current!;
            var at = $"@{current.Start.Line},{current.Start.Column}";
            events.Add(current switch
            {
                Scalar scalar => $"Scalar:{scalar.Value}:{scalar.Style}:{scalar.Tag}:{scalar.Anchor}{at}",
                AnchorAlias alias => $"Alias:{alias.Value}{at}",
                MappingStart mapping => $"MappingStart:{mapping.Tag}:{mapping.Anchor}{at}",
                SequenceStart sequence => $"SequenceStart:{sequence.Tag}:{sequence.Anchor}{at}",
                _ => current.GetType().Name
            });
        }

        return events;
    }

    /// <summary>
    /// Reads a text to its end and returns the failure it raises.
    /// </summary>
    /// <param name="text">The YAML text.</param>
    /// <returns>The failure of the library.</returns>
    private static YamlException ReadFailure(string text) =>
        Assert.ThrowsAny<YamlException>(() => ReadEvents(text));

    /// <summary>
    /// Verifies that the assembly is the SharpYaml package. The tests below verify that the resolved version meets the
    /// requirements, so this check names no particular version; it is not evidence for a behavior of the library.
    /// </summary>
    [Fact]
    public void SharpYaml_Assembly_IsTheExpectedPackage()
    {
        // Arrange: the assembly of the library
        var assembly = typeof(Parser).Assembly;

        // Act: read its name and informational version
        var name = assembly.GetName().Name;
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        // Assert: the package is SharpYaml and reports a version
        Assert.Equal("SharpYaml", name);
        Assert.False(string.IsNullOrWhiteSpace(version));
    }

    /// <summary>
    /// Verifies that the parser exposes each scalar with its raw text, style, tag, and anchor, and a zero-based
    /// start mark (at the tag or anchor when the scalar has one), so that every scalar can stay a string and a
    /// message can name a position.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_Scalars_ExposeRawTextTagAnchorAndZeroBasedMarks()
    {
        // Act: parse a null spelling, a quoted scalar, a tagged scalar, and an anchored scalar on known lines
        var events = ReadEvents("a: ~\nb: \"x\"\nc: !!str 1\nd: &k v\n");

        // Assert: the text is raw, the style and tag are visible, and the marks count from zero
        Assert.Contains("Scalar:~:Plain::@0,3", events);
        Assert.Contains("Scalar:x:DoubleQuoted::@1,3", events);
        Assert.Contains("Scalar:1:Plain:tag:yaml.org,2002:str:@2,3", events);
        Assert.Contains("Scalar:v:Plain::k@3,3", events);
    }

    /// <summary>
    /// Verifies that an alias is reported as its own event type that is not a node event, so that a reader has to
    /// check aliases explicitly, including an alias that is used as a mapping key.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_Alias_IsAnEventThatIsNotANodeEvent()
    {
        // Arrange: an anchored key and the alias of it used as a second key
        using var reader = new StringReader("&k a: 1\n*k : 2\n");
        var parser = Parser.CreateParser(reader, MaxDepth);
        var aliases = new List<(string Name, int Line)>();

        // Act: read every event
        while (parser.MoveNext())
        {
            if (parser.Current is AnchorAlias alias)
            {
                aliases.Add((alias.Value, alias.Start.Line));
            }
        }

        // Assert: one alias event for the key, and its type is not a node event
        Assert.Equal([("k", 1)], aliases);
        Assert.False(typeof(NodeEvent).IsAssignableFrom(typeof(AnchorAlias)));
    }

    /// <summary>
    /// Verifies that the parser reads every document of a stream, one document start each.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_Stream_ReportsEveryDocument()
    {
        // Act: parse a stream of two documents
        var events = ReadEvents("a: 1\n---\nb: 2\n");

        // Assert: two document starts
        Assert.Equal(2, events.Count(e => e == nameof(DocumentStart)));
    }

    /// <summary>
    /// Verifies that the parser accepts a document nested to the limit and refuses a deeper one with a mark.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_NestingLimit_RefusesDeeperDocumentWithMark()
    {
        // Arrange: a document nested exactly to the limit and one level deeper
        var atLimit = new string('[', MaxDepth) + new string(']', MaxDepth);
        var tooDeep = new string('[', MaxDepth + 1) + new string(']', MaxDepth + 1);

        // Act: read the one at the limit, then the deeper one
        var events = ReadEvents(atLimit);
        var failure = ReadFailure(tooDeep);

        // Assert: the first is read, and the second fails with the reason and a mark
        Assert.Equal(MaxDepth, events.Count(e => e.StartsWith("SequenceStart", StringComparison.Ordinal)));
        Assert.Contains("maximum nesting depth of 64", failure.Reason, StringComparison.Ordinal);
        Assert.Equal(0, failure.Start.Line);
        Assert.True(failure.Start.Column > 0);
    }

    /// <summary>
    /// Verifies that a syntax error carries a reason and a zero-based mark.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_SyntaxError_ReportsReasonAndZeroBasedMark()
    {
        // Act: read a flow sequence that is never closed
        var failure = ReadFailure("sections: [\n");

        // Assert: the failure names the reason and the mark where the stream ended
        Assert.False(string.IsNullOrEmpty(failure.Reason));
        Assert.Equal(1, failure.Start.Line);
        Assert.Equal(0, failure.Start.Column);
    }

    /// <summary>
    /// Verifies that a control character outside the YAML character set is refused with a mark.
    /// </summary>
    [Fact]
    public void SharpYaml_Parser_ControlCharacter_IsRefusedWithMark()
    {
        // Act: read a scalar that holds U+0001
        var failure = ReadFailure("a: b\u0001c\n");

        // Assert: the failure names the character set and the mark of the character
        Assert.Contains("character set", failure.Reason, StringComparison.Ordinal);
        Assert.Equal(0, failure.Start.Line);
        Assert.Equal(4, failure.Start.Column);
    }

    /// <summary>
    /// Verifies that a library failure can be created with a reason, as the requirements loader does for the
    /// failures it detects itself, and keeps that reason.
    /// </summary>
    [Fact]
    public void SharpYaml_YamlException_CreatedWithMarkAndReason_KeepsBoth()
    {
        // Arrange: a mark on the third line and the fifth column (zero-based 2 and 4)
        var mark = new Mark(0, 2, 4);

        // Act: create the failure
        var failure = new YamlException(mark, mark, "Duplicate key id");

        // Assert: the reason and the mark are kept
        Assert.Equal("Duplicate key id", failure.Reason);
        Assert.Equal(2, failure.Start.Line);
        Assert.Equal(4, failure.Start.Column);
    }
}

## SharpYaml

### Required Functionality

SharpYaml (`ReqStream-OTS-SharpYaml`) shall parse YAML 1.2 text into a stream of events that carry raw scalar
text, tags, anchors, aliases, and zero-based positions, refuse a document nested beyond the limit it is given, and
report malformed text with a reason and a position. SharpYaml is the YAML parsing library used to read requirements
files, converting YAML text into the events from which the Modeling subsystem builds its node tree, and reporting
malformed files with location information.

### Verification Approach

SharpYaml is verified by two kinds of evidence. The requirements loading tests exercise SharpYaml on well-formed and
malformed YAML inputs through the requirements loader, and confirm that the library correctly parses YAML and that
errors carry location information. The tests in `Ots/SharpYamlTests.cs` drive the public event API of the
package directly and record the behaviors that the loader builds on and that its own tests cannot show on their own
(the event stream, the alias event that is not a node event, the nesting limit, the character set, and the reason and
mark of a failure), so that a SharpYaml upgrade that changes one of them fails there first. These tests use only the
public event API and never the unbounded model loader of the package.

### Test Scenarios

**Well-Formed YAML Parsing**: Verifies that SharpYaml correctly parses well-formed YAML requirements files and
returns a populated requirements model. This scenario is tested by
`Requirements_Load_ValidFile_ReturnsRequirementsAndNoIssues`.

**YAML Error Reporting with Location**: Verifies that SharpYaml reports parse errors with location information for
invalid YAML content. This scenario is tested by `Requirements_Load_InvalidYamlContent_ReportsErrorWithFileLocation`.

**Malformed YAML Handling**: Verifies that malformed YAML input causes requirements loading to return null with
associated error issues. This scenario is tested by `Requirements_Load_MalformedYaml_ReturnsNullAndIssues`.

**Simple Requirement Parsing**: Verifies that a single requirement within a section is parsed correctly from YAML.
This scenario is tested by `Section_Load_SimpleRequirement_ParsesCorrectly`.

**Complex Structure Parsing**: Verifies that a complex multi-section, multi-requirement YAML structure is parsed
correctly. This scenario is tested by `Requirements_Load_ComplexStructure_ParsesCorrectly`.

**Scalar Events**: Verifies that each scalar is reported with its raw text (a null spelling keeps its spelling), its
style, its tag, its anchor, and a zero-based start mark. This scenario is tested by
`SharpYaml_Parser_Scalars_ExposeRawTextTagAnchorAndZeroBasedMarks`.

**Alias Event**: Verifies that an alias, including one used as a mapping key, is an event of its own type that is not a
node event. This scenario is tested by `SharpYaml_Parser_Alias_IsAnEventThatIsNotANodeEvent`.

**Every Document**: Verifies that the parser reports one document start for each document of a stream. This scenario
is tested by `SharpYaml_Parser_Stream_ReportsEveryDocument`.

**Nesting Limit**: Verifies that a document nested to the limit is read and that a document one level deeper fails with
a reason and a mark. This scenario is tested by `SharpYaml_Parser_NestingLimit_RefusesDeeperDocumentWithMark`.

**Syntax Error Reason and Mark**: Verifies that a syntax error carries a reason and a zero-based mark. This scenario
is tested by `SharpYaml_Parser_SyntaxError_ReportsReasonAndZeroBasedMark`.

**Character Set**: Verifies that a control character outside the YAML character set is refused with the mark of the
character. This scenario is tested by `SharpYaml_Parser_ControlCharacter_IsRefusedWithMark`.

**Failure Creation**: Verifies that a failure created with a mark and a reason, as the requirements loader does for the
defects it finds itself (a repeated key, an alias without an anchor), keeps both. This scenario is tested by
`SharpYaml_YamlException_CreatedWithMarkAndReason_KeepsBoth`.

**Expected Package**: Verifies that the assembly is the SharpYaml package, whichever version the build resolves. This
test ties nothing to one version and is not evidence for a behavior of the library; it is
`SharpYaml_Assembly_IsTheExpectedPackage`.

### Requirements Coverage

Each entry gives the requirement, its scenario in parentheses, and the test methods that verify it.

- ReqStream-OTS-SharpYaml (Well-Formed YAML Parsing): `Requirements_Load_ValidFile_ReturnsRequirementsAndNoIssues`
- ReqStream-OTS-SharpYaml (YAML Error Reporting with Location):
  `Requirements_Load_InvalidYamlContent_ReportsErrorWithFileLocation`
- ReqStream-OTS-SharpYaml (Malformed YAML Handling): `Requirements_Load_MalformedYaml_ReturnsNullAndIssues`
- ReqStream-OTS-SharpYaml (Simple Requirement Parsing): `Section_Load_SimpleRequirement_ParsesCorrectly`
- ReqStream-OTS-SharpYaml (Complex Structure Parsing): `Requirements_Load_ComplexStructure_ParsesCorrectly`
- ReqStream-OTS-SharpYaml (Scalar Events): `SharpYaml_Parser_Scalars_ExposeRawTextTagAnchorAndZeroBasedMarks`
- ReqStream-OTS-SharpYaml (Alias Event): `SharpYaml_Parser_Alias_IsAnEventThatIsNotANodeEvent`
- ReqStream-OTS-SharpYaml (Every Document): `SharpYaml_Parser_Stream_ReportsEveryDocument`
- ReqStream-OTS-SharpYaml (Nesting Limit): `SharpYaml_Parser_NestingLimit_RefusesDeeperDocumentWithMark`
- ReqStream-OTS-SharpYaml (Syntax Error Reason and Mark): `SharpYaml_Parser_SyntaxError_ReportsReasonAndZeroBasedMark`
- ReqStream-OTS-SharpYaml (Character Set): `SharpYaml_Parser_ControlCharacter_IsRefusedWithMark`
- ReqStream-OTS-SharpYaml (Failure Creation): `SharpYaml_YamlException_CreatedWithMarkAndReason_KeepsBoth`

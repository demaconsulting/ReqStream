## SharpYaml

`SharpYaml` provides YAML 1.2 parsing for the ReqStream Modeling subsystem. It reads the YAML text of a
requirements file as a stream of parsing events (documents, mappings, sequences, scalars, and aliases, each with a
zero-based position), from which `RequirementsLoader` builds the tree of nodes that it walks to build the
requirements tree.

### Purpose

`SharpYaml` was chosen because it is a managed, dependency-free YAML 1.2 library for the supported runtimes, is
actively maintained on NuGet, carries an MIT license compatible with ReqStream's own license, is faster and uses
less memory than the library it replaces, and exposes a low-level event parser with fixed nesting limit, raw scalar
text, and positions. These give `RequirementsLoader` full control over node traversal and type-checking without
requiring a rigid deserialization contract.

### Classification

`SharpYaml` is produced by another project with its own release lifecycle and ReqStream does not change it. It is
linked into the tool and ships in its package, so it is classified as a runtime OTS software item.

### Features Used

| Feature | Usage in ReqStream |
| :--- | :--- |
| `Parser.CreateParser(TextReader, int)` | The event parser over the text of one file, with the nesting limit |
| `DocumentStart` | Marks the start of each document; anchors belong to one document |
| `MappingStart`/`MappingEnd`, `SequenceStart`/`SequenceEnd` | The nesting that tells a key from a value |
| `Scalar` | The raw text, the tag, and the zero-based start of each scalar |
| `NodeEvent.Anchor`, `NodeEvent.Tag` | The anchor an alias names, and the tag, which is only validated |
| `AnchorAlias` | The name of an alias, which is not a `NodeEvent`, so it is checked explicitly |
| `YamlException` (`Reason`, `Start`) and `Mark` | Every failure; the zero-based mark becomes a message position |

### Integration Pattern

`SharpYaml` is a NuGet package reference, at a plain (minimum) version, of the main `DemaConsulting.ReqStream` project.
Only the `SharpYaml` and `SharpYaml.Events` namespaces are used; the serializer and the model namespace
(`SharpYaml.Model`, whose loader has no limit on alias expansion) are not consumed. The integration follows these steps:

1. `Parser.CreateParser(reader, 64)` is called with a `StringReader` over the file content, so that the nesting limit
   is stated explicitly rather than inherited from the defaults of the library.
2. `RequirementsLoader` reads the events of the stream and builds one tree of scalar, sequence, and mapping nodes
   for its only document. An alias becomes the node of its anchor, so aliases are never copied.
3. The root node of the document is cast to a mapping node to access document-level fields.
4. Nested nodes are walked recursively by `RequirementsLoader` to populate `Section` and `Requirement` objects.

The behaviors of the library that this design relies on are the following.

- **Text only.** The text is parsed from a string, never from a stream: the file reader of `RequirementsLoader`
  decodes the bytes, so a byte that cannot be decoded has already been replaced and cannot make the parser throw.
- **Fixed limits.** The parser refuses a document nested deeper than 64 levels with a `YamlException` and a mark. The
  limit of 100,000 nodes on the expansion of aliases is `RequirementsLoader`'s own: the library reports an alias as an
  event and leaves the expansion to the reader, so the loader counts the nodes that its aliases stand for and fails at
  the alias that exceeds the limit.
- **Aliases are not node events.** An `AnchorAlias` does not derive from `NodeEvent`, so a reader that handles node
  events alone never sees it. `RequirementsLoader` handles an alias explicitly wherever a node may appear, including
  as a mapping key, which must still reach the repeated-key check. An alias whose anchor is not defined earlier in its
  document is an error.
- **Repeated keys are the reader's check.** The parser reports a repeated key as ordinary events, so
  `RequirementsLoader` refuses it with the position of the repeated key. Keys compare by text, so `a`, `'a'`,
  and `!!str a` are the same key.
- **One document.** The parser reports a `DocumentStart` for each document, so `RequirementsLoader` refuses the
  second one at its start with `Expected 'StreamEnd', got 'DocumentStart'`: a requirements file holds one document,
  and files are combined through `includes`.
- **Tags are checked, never applied.** The parser resolves `!!int` and its siblings to full tag names and reports any
  other tag as written. `RequirementsLoader` refuses a tag outside the YAML Core schema
  (`Encountered an unresolved tag`) and a Core tag that does not match its value or kind
  (`The tag ... does not match ...`); a tag never converts a value, so `!!int abc` and `!!bool yes` are errors.
- **Raw scalar text.** Every scalar is text, whatever its style, so `~`, `null`, and `010` keep their spelling.
- **Zero-based marks.** SharpYaml counts lines and columns from zero. `RequirementsLoader` converts a mark to the
  one-based position of its messages when it reads one (the start of an event, and the `Start` of a failure) and back
  to a mark only to create the failure for a defect that the loader finds itself.

`SharpYaml` throws `YamlException` for malformed YAML. `RequirementsLoader` catches it and converts it to a `LintIssue`
with `LintSeverity.Error`, including the file path and the one-based line and column from the exception's `Start`
property, and the `Reason` of the exception. No other ReqStream unit depends on `SharpYaml` directly, apart from
`Program`, which classifies `YamlException` as an expected error; all YAML parsing is encapsulated within
`RequirementsLoader`.

### Version Constraints

The package reference is a plain (minimum) version, not a pin, although `SharpYaml` 3.x changes behavior between minor
releases (nesting limit, merge keys, flow indentation). The tests of the OTS requirements record the behavior that the
loader depends on, so an upgrade that changes it fails them first and is handled in the same change as the OTS
requirements, design, and verification evidence. The test `SharpYaml_Assembly_IsTheExpectedPackage` proves only that
the assembly is the `SharpYaml` package. The version number is managed in the project file and in the SBOM per the
OTS Dependencies Design policy.

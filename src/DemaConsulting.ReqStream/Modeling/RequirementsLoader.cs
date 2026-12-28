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

using System.Text.RegularExpressions;
using DemaConsulting.ReqStream.Utilities;
using SharpYaml;
using SharpYaml.Events;

namespace DemaConsulting.ReqStream.Modeling;

/// <summary>
///     Loads requirements from YAML files using a single DOM parse per file (each file's YAML is
///     parsed exactly once), followed by two logical passes over the resulting DOM trees: a tree
///     build pass that builds the requirements model, and a mapping resolution pass that applies
///     test mappings once the full requirements tree (across all included files) is known.
/// </summary>
/// <remarks>
///     Internal static class that is the sole reader of YAML from disk for requirements data.
///     Isolated behind <see cref="Requirements.Load"/>. Not thread-safe; designed for
///     single-threaded loading.
/// </remarks>
internal static class RequirementsLoader
{
    /// <summary>
    ///     The fixed limit on the nesting of mappings and sequences in a requirements file.
    /// </summary>
    /// <remarks>
    ///     A deeper document fails with its position instead of overflowing the stack of the process.
    /// </remarks>
    private const int MaxNestingDepth = 64;

    /// <summary>
    ///     The fixed limit on the number of nodes that the aliases of a requirements file may expand to.
    /// </summary>
    private const long MaxAliasExpansion = 100_000;

    /// <summary>
    ///     Known fields at the document root level.
    /// </summary>
    private static readonly HashSet<string> KnownDocumentFields =
        new(StringComparer.Ordinal) { "sections", "mappings", "includes", "root-tags" };

    /// <summary>
    ///     Known fields within a section.
    /// </summary>
    private static readonly HashSet<string> KnownSectionFields =
        new(StringComparer.Ordinal) { "title", "requirements", "sections" };

    /// <summary>
    ///     Known fields within a requirement.
    /// </summary>
    private static readonly HashSet<string> KnownRequirementFields =
        new(StringComparer.Ordinal) { "id", "title", "justification", "tests", "children", "tags" };

    /// <summary>
    ///     Known fields within a test mapping.
    /// </summary>
    private static readonly HashSet<string> KnownMappingFields =
        new(StringComparer.Ordinal) { "id", "tests" };

    /// <summary>
    ///     Loads one or more requirements YAML files by walking each file's DOM tree, simultaneously
    ///     building the requirements model and collecting lint issues.
    /// </summary>
    /// <param name="paths">One or more paths to YAML files to load.</param>
    /// <returns>
    ///     A <see cref="LoadResult"/> containing the parsed <see cref="Requirements"/> (or <c>null</c>
    ///     when error-level issues are present) and a read-only list of <see cref="LintIssue"/> objects
    ///     describing all issues found.
    /// </returns>
    /// <exception cref="ArgumentException">Thrown when no paths are provided.</exception>
    /// <remarks>
    ///     Initializes all shared state for one load session (requirements tree, seenIds,
    ///     allRequirements, visitedFiles, activeFiles, pendingMappings). Runs two passes:
    ///     Pass 1 builds the full merged requirements tree across all files reachable via
    ///     <c>includes:</c>, by delegating to <see cref="LoadFile"/>, while <c>mappings:</c>
    ///     blocks are deferred (not yet resolved) into <c>pendingMappings</c>. Pass 2, run only
    ///     after the entire tree (across all included files) has been built, resolves every
    ///     deferred mapping via <see cref="LoadDocumentMappings"/> so that mappings may reference
    ///     requirements defined in any file, regardless of include order. Cycle detection via
    ///     <see cref="ValidateCycles"/> runs last, once mappings are resolved.
    ///     Returns null <see cref="Requirements"/> when any error-level issue is found,
    ///     allowing callers to detect failure without exception handling.
    /// </remarks>
    internal static LoadResult Load(string[] paths)
    {
        if (paths == null || paths.Length == 0)
        {
            throw new ArgumentException("At least one file path must be provided", nameof(paths));
        }

        var issues = new List<LintIssue>();
        var requirements = new Requirements();

        // seenIds tracks requirement IDs to detect duplicates: id -> first "path(line,col)" location
        var seenIds = new Dictionary<string, string>(StringComparer.Ordinal);

        // allRequirements collects built requirement objects for cycle detection and mapping resolution
        var allRequirements = new Dictionary<string, Requirement>(StringComparer.Ordinal);

        // visitedFiles prevents re-processing the same file via include loops
        var visitedFiles = new HashSet<string>(StringComparer.Ordinal);

        // activeFiles tracks the current include call stack to detect circular includes
        var activeFiles = new HashSet<string>(StringComparer.Ordinal);

        // pendingMappings collects each file's 'mappings:' root, deferred until the full
        // requirements tree (across all included files) has been built
        var pendingMappings = new List<(string Path, YamlMappingNode Root)>();

        // Pass 1: walk each file, building the model (deferring mapping resolution) and collecting issues
        foreach (var path in paths)
        {
            LoadFile(requirements, issues, path, seenIds, allRequirements, visitedFiles, activeFiles, pendingMappings);
        }

        // Pass 2: now that the full requirements tree is built, resolve deferred test mappings
        foreach (var (mappingPath, mappingRoot) in pendingMappings)
        {
            LoadDocumentMappings(issues, mappingPath, mappingRoot, allRequirements);
        }

        // Validate cycle-free requirement references on a best-effort basis, even if other errors exist
        if (allRequirements.Count > 0)
        {
            ValidateCycles(allRequirements, issues);
        }

        // Return null requirements if any error-level issues were found
        var hasErrors = issues.Any(i => i.Severity == LintSeverity.Error);
        return new LoadResult(hasErrors ? null : requirements, issues);
    }

    /// <summary>
    ///     Reads and processes a single YAML file (one DOM parse per file), walking its DOM tree
    ///     to build model objects and collect lint issues, deferring mapping resolution. Follows
    ///     include directives recursively so the tree-build pass covers the full include graph
    ///     before any mapping is resolved.
    /// </summary>
    /// <param name="requirements">The requirements tree being built.</param>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The path to the YAML file.</param>
    /// <param name="seenIds">Dictionary of requirement IDs already seen and the file they came from.</param>
    /// <param name="allRequirements">Dictionary of all built requirement objects, keyed by ID.</param>
    /// <param name="visitedFiles">Set of fully-resolved file paths already processed.</param>
    /// <param name="activeFiles">Set of fully-resolved file paths in the current include call stack.</param>
    /// <param name="pendingMappings">
    ///     Collects each file's <c>mappings:</c> document root, deferred for resolution in the
    ///     second pass (see <see cref="Load"/>) after the full requirements tree has been built.
    /// </param>
    /// <remarks>
    ///     Handles file-not-found and I/O errors by recording them as <see cref="LintIssue"/> objects
    ///     and returning — never throws for domain errors. Uses <c>activeFiles</c> to detect circular
    ///     file includes before following include directives. Uses <c>visitedFiles</c> to skip files
    ///     already processed (handles diamond-include patterns without re-processing). Mapping
    ///     resolution is intentionally deferred (see <c>pendingMappings</c>) so that mappings may
    ///     reference requirements defined in files not yet visited at this point in the recursion.
    /// </remarks>
    private static void LoadFile(
        Requirements requirements,
        List<LintIssue> issues,
        string path,
        Dictionary<string, string> seenIds,
        Dictionary<string, Requirement> allRequirements,
        HashSet<string> visitedFiles,
        HashSet<string> activeFiles,
        List<(string Path, YamlMappingNode Root)> pendingMappings)
    {
        // Resolve to full path to detect duplicate includes
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex)
        {
            issues.Add(new LintIssue(path, LintSeverity.Error, $"Invalid file path: {ex.Message}"));
            return;
        }

        // Detect circular includes: if this file is already in the active call stack, report it
        if (activeFiles.Contains(fullPath))
        {
            issues.Add(new LintIssue(path, LintSeverity.Error, $"Circular include detected: '{path}' is already being loaded"));
            return;
        }

        // Skip already-visited files (prevents re-processing the same file when included multiple times)
        if (!visitedFiles.Add(fullPath))
        {
            return;
        }

        // Verify the file exists
        if (!File.Exists(fullPath))
        {
            issues.Add(new LintIssue(path, LintSeverity.Error, "File not found"));
            return;
        }

        // Read the file content
        string yaml;
        try
        {
            yaml = File.ReadAllText(fullPath);
        }
        catch (Exception ex)
        {
            issues.Add(new LintIssue(path, LintSeverity.Error, $"Failed to read file: {ex.Message}"));
            return;
        }

        // Parse into a YAML DOM tree
        YamlNode? rawRoot;
        try
        {
            rawRoot = ParseYaml(yaml);
        }
        catch (Exception ex)
        {
            // SharpYaml counts lines and columns from zero; the diagnostics count from one
            var location = ex is YamlException yamlEx
                ? $"{path}({yamlEx.Start.Line + 1},{yamlEx.Start.Column + 1})"
                : path;
            var reason = ex is YamlException { Reason.Length: > 0 } reasoned ? reasoned.Reason : ex.Message;
            issues.Add(new LintIssue(location, LintSeverity.Error, $"Malformed YAML: {reason}"));
            return;
        }

        // Empty documents are valid - nothing to do
        if (rawRoot == null)
        {
            return;
        }

        // A document-start marker (---) with no content produces an empty scalar at root
        // rather than a null node; treat this as an empty document too.
        if (rawRoot is YamlScalarNode { Value.Length: 0 })
        {
            return;
        }

        // Document root must be a mapping node
        if (rawRoot is not YamlMappingNode root)
        {
            issues.Add(new LintIssue(
                $"{path}({rawRoot.Start.Line},{rawRoot.Start.Column})",
                LintSeverity.Error,
                "Document root must be a mapping"));
            return;
        }

        // Walk the document, building model objects and collecting issues (mapping resolution deferred)
        LoadDocument(requirements, issues, path, root, seenIds, allRequirements, pendingMappings);

        // Track this file as active during recursive include processing
        activeFiles.Add(fullPath);

        // Follow include directives recursively
        var baseDirectory = Path.GetDirectoryName(fullPath) ?? string.Empty;
        var includes = GetValidatedStringList(
            issues, path, root,
            "includes",
            "Each 'includes' entry must be a scalar string",
            "Each 'includes' entry cannot be blank");
        foreach (var include in includes)
        {
            string includePath;
            try
            {
                includePath = PathHelpers.SafePathCombine(baseDirectory, include);
            }
            catch (ArgumentException ex)
            {
                issues.Add(new LintIssue(path, LintSeverity.Error, $"Invalid 'includes' path '{include}': {ex.Message}"));
                continue;
            }

            LoadFile(requirements, issues, includePath, seenIds, allRequirements, visitedFiles, activeFiles, pendingMappings);
        }

        // Remove from active set after this file's includes are fully processed
        activeFiles.Remove(fullPath);
    }

    /// <summary>
    ///     Walks a document root mapping node, checking for unknown fields and loading
    ///     sections; defers mapping resolution to the second pass (see <see cref="Load"/>).
    /// </summary>
    /// <param name="requirements">The requirements tree being built.</param>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The file path for error locations.</param>
    /// <param name="root">The document root mapping node.</param>
    /// <param name="seenIds">Dictionary of requirement IDs already seen.</param>
    /// <param name="allRequirements">Dictionary of all built requirement objects.</param>
    /// <param name="pendingMappings">
    ///     Collects this document's <c>mappings:</c> root for deferred resolution once the full
    ///     requirements tree (across all included files) has been built.
    /// </param>
    private static void LoadDocument(
        Requirements requirements,
        List<LintIssue> issues,
        string path,
        YamlMappingNode root,
        Dictionary<string, string> seenIds,
        Dictionary<string, Requirement> allRequirements,
        List<(string Path, YamlMappingNode Root)> pendingMappings)
    {
        // Report unknown fields at document root
        foreach (var key in root.Children.Keys.OfType<YamlScalarNode>())
        {
            var keyValue = key.Value ?? string.Empty;
            if (!KnownDocumentFields.Contains(keyValue))
            {
                issues.Add(new LintIssue(
                    $"{path}({key.Start.Line},{key.Start.Column})",
                    LintSeverity.Error,
                    $"Unknown field '{keyValue}'"));
            }
        }

        // Load top-level sections into the requirements tree
        LoadDocumentSections(requirements, issues, path, root, seenIds, allRequirements);

        // Parse this document's root-tags and union them into the shared requirements tree,
        // accumulating across every included file (never overwriting a prior file's values)
        var rootTags = GetValidatedStringList(
            issues, path, root,
            "root-tags",
            "Each 'root-tags' entry must be a scalar string",
            "Each 'root-tags' entry cannot be blank");
        requirements.RootTags.UnionWith(rootTags);

        // Defer test mapping resolution to the second pass, once the full requirements tree
        // (across all included files) has been built
        pendingMappings.Add((path, root));
    }

    /// <summary>
    ///     Loads sections from the document root into the requirements tree.
    /// </summary>
    /// <param name="parent">The parent section to add loaded sections to.</param>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The file path for error locations.</param>
    /// <param name="root">The mapping node containing the sections sequence.</param>
    /// <param name="seenIds">Dictionary of requirement IDs already seen.</param>
    /// <param name="allRequirements">Dictionary of all built requirement objects.</param>
    private static void LoadDocumentSections(
        Section parent,
        List<LintIssue> issues,
        string path,
        YamlMappingNode root,
        Dictionary<string, string> seenIds,
        Dictionary<string, Requirement> allRequirements)
    {
        var sections = GetSequenceChecked(issues, path, root, "sections");
        if (sections == null)
        {
            return;
        }

        foreach (var sectionNode in sections.Children)
        {
            if (sectionNode is YamlMappingNode sectionMapping)
            {
                LoadSection(parent, issues, path, sectionMapping, seenIds, allRequirements);
            }
            else
            {
                issues.Add(new LintIssue(
                    $"{path}({sectionNode.Start.Line},{sectionNode.Start.Column})",
                    LintSeverity.Error,
                    "Section must be a mapping"));
            }
        }
    }

    /// <summary>
    ///     Walks a section mapping node, building a <see cref="Section"/> model object while
    ///     checking for structural issues, then recursively loading its requirements and child sections.
    /// </summary>
    /// <param name="parent">The parent section to add the built section to.</param>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The file path for error locations.</param>
    /// <param name="node">The section mapping node.</param>
    /// <param name="seenIds">Dictionary of requirement IDs already seen.</param>
    /// <param name="allRequirements">Dictionary of all built requirement objects.</param>
    private static void LoadSection(
        Section parent,
        List<LintIssue> issues,
        string path,
        YamlMappingNode node,
        Dictionary<string, string> seenIds,
        Dictionary<string, Requirement> allRequirements)
    {
        // Report unknown fields in section
        foreach (var key in node.Children.Keys.OfType<YamlScalarNode>())
        {
            var keyValue = key.Value ?? string.Empty;
            if (!KnownSectionFields.Contains(keyValue))
            {
                issues.Add(new LintIssue(
                    $"{path}({key.Start.Line},{key.Start.Column})",
                    LintSeverity.Error,
                    $"Unknown field '{keyValue}' in section"));
            }
        }

        // Extract and validate the title
        var titleNode = GetScalar(node, "title");
        Section? section = null;

        if (titleNode == null)
        {
            issues.Add(new LintIssue(
                $"{path}({node.Start.Line},{node.Start.Column})",
                LintSeverity.Error,
                "Section missing required field 'title'"));
        }
        else if (string.IsNullOrWhiteSpace(titleNode.Value))
        {
            issues.Add(new LintIssue(
                $"{path}({titleNode.Start.Line},{titleNode.Start.Column})",
                LintSeverity.Error,
                "Section 'title' cannot be blank"));
        }
        else
        {
            // Find an existing section with the same title (section merging) or create a new one
            section = parent.Sections.FirstOrDefault(s => s.Title == titleNode.Value);
            if (section == null)
            {
                section = new Section { Title = titleNode.Value };
                parent.Sections.Add(section);
            }
        }

        // Continue walking into requirements and child sections even if the title is invalid,
        // so we collect all issues. Use parent as fallback when section could not be created.
        var effectiveSection = section ?? parent;
        LoadSectionRequirements(effectiveSection, issues, path, node, seenIds, allRequirements);
        LoadChildSections(effectiveSection, issues, path, node, seenIds, allRequirements);
    }

    /// <summary>
    ///     Loads requirements from a section node, walking each requirement node to build
    ///     <see cref="Requirement"/> model objects and collect issues.
    /// </summary>
    /// <param name="section">The section to add loaded requirements to.</param>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The file path for error locations.</param>
    /// <param name="node">The section mapping node containing the requirements sequence.</param>
    /// <param name="seenIds">Dictionary of requirement IDs already seen.</param>
    /// <param name="allRequirements">Dictionary of all built requirement objects.</param>
    private static void LoadSectionRequirements(
        Section section,
        List<LintIssue> issues,
        string path,
        YamlMappingNode node,
        Dictionary<string, string> seenIds,
        Dictionary<string, Requirement> allRequirements)
    {
        var requirements = GetSequenceChecked(issues, path, node, "requirements");
        if (requirements == null)
        {
            return;
        }

        foreach (var reqNode in requirements.Children)
        {
            if (reqNode is YamlMappingNode reqMapping)
            {
                LoadRequirement(section, issues, path, reqMapping, seenIds, allRequirements);
            }
            else
            {
                issues.Add(new LintIssue(
                    $"{path}({reqNode.Start.Line},{reqNode.Start.Column})",
                    LintSeverity.Error,
                    "Requirement must be a mapping"));
            }
        }
    }

    /// <summary>
    ///     Loads child sections from a section node.
    /// </summary>
    /// <param name="parent">The parent section to add child sections to.</param>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The file path for error locations.</param>
    /// <param name="node">The section mapping node containing the child sections sequence.</param>
    /// <param name="seenIds">Dictionary of requirement IDs already seen.</param>
    /// <param name="allRequirements">Dictionary of all built requirement objects.</param>
    private static void LoadChildSections(
        Section parent,
        List<LintIssue> issues,
        string path,
        YamlMappingNode node,
        Dictionary<string, string> seenIds,
        Dictionary<string, Requirement> allRequirements)
    {
        var sections = GetSequenceChecked(issues, path, node, "sections");
        if (sections == null)
        {
            return;
        }

        foreach (var childNode in sections.Children)
        {
            if (childNode is YamlMappingNode childMapping)
            {
                LoadSection(parent, issues, path, childMapping, seenIds, allRequirements);
            }
            else
            {
                issues.Add(new LintIssue(
                    $"{path}({childNode.Start.Line},{childNode.Start.Column})",
                    LintSeverity.Error,
                    "Section must be a mapping"));
            }
        }
    }

    /// <summary>
    ///     Walks a requirement mapping node, building a <see cref="Requirement"/> model object while
    ///     checking for structural issues. Adds the requirement to the section and registers it for
    ///     duplicate detection and test-mapping resolution.
    /// </summary>
    /// <param name="section">The section to add the requirement to.</param>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The file path for error locations.</param>
    /// <param name="node">The requirement mapping node.</param>
    /// <param name="seenIds">Dictionary of requirement IDs already seen.</param>
    /// <param name="allRequirements">Dictionary of all built requirement objects.</param>
    private static void LoadRequirement(
        Section section,
        List<LintIssue> issues,
        string path,
        YamlMappingNode node,
        Dictionary<string, string> seenIds,
        Dictionary<string, Requirement> allRequirements)
    {
        // Report unknown fields in requirement
        foreach (var key in node.Children.Keys.OfType<YamlScalarNode>())
        {
            var keyValue = key.Value ?? string.Empty;
            if (!KnownRequirementFields.Contains(keyValue))
            {
                issues.Add(new LintIssue(
                    $"{path}({key.Start.Line},{key.Start.Column})",
                    LintSeverity.Error,
                    $"Unknown field '{keyValue}' in requirement"));
            }
        }

        // Extract and validate 'id'
        var idNode = GetScalar(node, "id");
        string? reqId = null;

        if (idNode == null)
        {
            issues.Add(new LintIssue(
                $"{path}({node.Start.Line},{node.Start.Column})",
                LintSeverity.Error,
                "Requirement missing required field 'id'"));
        }
        else if (string.IsNullOrWhiteSpace(idNode.Value))
        {
            issues.Add(new LintIssue(
                $"{path}({idNode.Start.Line},{idNode.Start.Column})",
                LintSeverity.Error,
                "Requirement 'id' cannot be blank"));
        }
        else if (seenIds.TryGetValue(idNode.Value, out var firstLocation))
        {
            issues.Add(new LintIssue(
                $"{path}({idNode.Start.Line},{idNode.Start.Column})",
                LintSeverity.Error,
                $"Duplicate requirement ID '{idNode.Value}' (first seen at {firstLocation})"));
        }
        else
        {
            reqId = idNode.Value;
            seenIds[reqId] = $"{path}({idNode.Start.Line},{idNode.Start.Column})";
        }

        // Extract and validate 'title'
        var titleNode = GetScalar(node, "title");
        string? reqTitle = null;

        if (titleNode == null)
        {
            var label = reqId != null ? $"requirement '{reqId}'" : "requirement";
            issues.Add(new LintIssue(
                $"{path}({node.Start.Line},{node.Start.Column})",
                LintSeverity.Error,
                $"{label} missing required field 'title'"));
        }
        else if (string.IsNullOrWhiteSpace(titleNode.Value))
        {
            issues.Add(new LintIssue(
                $"{path}({titleNode.Start.Line},{titleNode.Start.Column})",
                LintSeverity.Error,
                "Requirement 'title' cannot be blank"));
        }
        else
        {
            reqTitle = titleNode.Value;
        }

        // Extract optional 'justification' (plain scalar or block scalar)
        var justificationNode = GetScalar(node, "justification");
        var justification = justificationNode?.Value;

        // Extract and validate 'tests' list
        var tests = GetValidatedStringList(
            issues, path, node,
            "tests",
            "Test entry must be a scalar value",
            "Test name cannot be blank");

        // Extract and validate 'children' list (requirement ID references for hierarchical decomposition)
        var children = GetValidatedStringList(
            issues, path, node,
            "children",
            "Child requirement reference must be a scalar string",
            "Child requirement reference cannot be blank");

        // Extract and validate 'tags' list
        var tags = GetValidatedStringList(
            issues, path, node,
            "tags",
            "Tag entry must be a scalar value",
            "Tag name cannot be blank");

        // Build the Requirement model object only when we have a valid id and title
        if (reqId == null || reqTitle == null)
        {
            return;
        }

        var requirement = new Requirement
        {
            Id = reqId,
            Title = reqTitle,
            Justification = justification,
            Location = seenIds[reqId]
        };
        requirement.Tests.AddRange(tests);
        requirement.Children.AddRange(children);
        requirement.Tags.AddRange(tags);

        section.Requirements.Add(requirement);
        allRequirements[reqId] = requirement;
    }

    /// <summary>
    ///     Loads test mappings from a document root and applies them to already-built requirements.
    /// </summary>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The file path for error locations.</param>
    /// <param name="root">The document root mapping node.</param>
    /// <param name="allRequirements">Dictionary of all built requirement objects.</param>
    /// <remarks>
    ///     Called during the second pass (see <see cref="Load"/>), once the full requirements tree
    ///     across all included files has been built, so mappings may reference requirements defined
    ///     in any file regardless of include order.
    /// </remarks>
    private static void LoadDocumentMappings(
        List<LintIssue> issues,
        string path,
        YamlMappingNode root,
        Dictionary<string, Requirement> allRequirements)
    {
        var mappings = GetSequenceChecked(issues, path, root, "mappings");
        if (mappings == null)
        {
            return;
        }

        foreach (var mappingNode in mappings.Children)
        {
            if (mappingNode is YamlMappingNode mappingMapping)
            {
                LoadMapping(issues, path, mappingMapping, allRequirements);
            }
            else
            {
                issues.Add(new LintIssue(
                    $"{path}({mappingNode.Start.Line},{mappingNode.Start.Column})",
                    LintSeverity.Error,
                    "Mapping must be a mapping node"));
            }
        }
    }

    /// <summary>
    ///     Walks a test mapping node, checking for structural issues and adding tests to the
    ///     referenced requirement.
    /// </summary>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The file path for error locations.</param>
    /// <param name="node">The mapping node.</param>
    /// <param name="allRequirements">Dictionary of all built requirement objects.</param>
    private static void LoadMapping(
        List<LintIssue> issues,
        string path,
        YamlMappingNode node,
        Dictionary<string, Requirement> allRequirements)
    {
        // Report unknown fields in mapping
        foreach (var key in node.Children.Keys.OfType<YamlScalarNode>())
        {
            var keyValue = key.Value ?? string.Empty;
            if (!KnownMappingFields.Contains(keyValue))
            {
                issues.Add(new LintIssue(
                    $"{path}({key.Start.Line},{key.Start.Column})",
                    LintSeverity.Error,
                    $"Unknown field '{keyValue}' in mapping"));
            }
        }

        // Extract and validate mapping 'id'
        var idNode = GetScalar(node, "id");
        if (idNode == null)
        {
            issues.Add(new LintIssue(
                $"{path}({node.Start.Line},{node.Start.Column})",
                LintSeverity.Error,
                "Mapping missing required field 'id'"));
            return;
        }

        if (string.IsNullOrWhiteSpace(idNode.Value))
        {
            issues.Add(new LintIssue(
                $"{path}({idNode.Start.Line},{idNode.Start.Column})",
                LintSeverity.Error,
                "Mapping 'id' cannot be blank"));
            return;
        }

        // Resolve the referenced requirement, reporting an error for unknown mapping IDs
        if (!allRequirements.TryGetValue(idNode.Value, out var requirement))
        {
            issues.Add(new LintIssue(
                $"{path}({idNode.Start.Line},{idNode.Start.Column})",
                LintSeverity.Error,
                $"Mapping references unknown requirement id '{idNode.Value}'"));
        }

        // Extract and validate 'tests', then apply to the requirement
        var tests = GetValidatedStringList(
            issues, path, node,
            "tests",
            "Test entry must be a scalar value in mapping",
            "Test name cannot be blank in mapping");

        if (requirement != null)
        {
            requirement.Tests.AddRange(tests);
        }
    }

    /// <summary>
    ///     Validates that no cyclic requirement references exist in the built model.
    ///     Adds error-level <see cref="LintIssue"/> objects for any cycles found.
    /// </summary>
    /// <param name="allRequirements">All built requirements, keyed by ID.</param>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <remarks>
    ///     Called once after all files are loaded. Skipped entirely when no requirements were
    ///     loaded. Uses a three-set DFS (visiting/currentPath/visited) that is safe to call
    ///     multiple times from the outer loop.
    /// </remarks>
    private static void ValidateCycles(
        Dictionary<string, Requirement> allRequirements,
        List<LintIssue> issues)
    {
        var visiting = new HashSet<string>();
        var currentPath = new List<string>();
        var visited = new HashSet<string>();

        foreach (var reqId in allRequirements.Keys.Where(id => !visited.Contains(id)))
        {
            ValidateCyclesFrom(reqId, allRequirements, issues, visiting, currentPath, visited);
        }
    }

    /// <summary>
    ///     Recursively checks a requirement and its children for cyclic references using DFS.
    /// </summary>
    /// <param name="reqId">The requirement ID to start from.</param>
    /// <param name="allRequirements">All built requirements, keyed by ID.</param>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="visiting">IDs currently on the active DFS stack.</param>
    /// <param name="currentPath">Ordered list of IDs on the active DFS path (for cycle reporting).</param>
    /// <param name="visited">IDs already fully processed.</param>
    /// <remarks>
    ///     Standard DFS cycle-detection algorithm. A hit in <c>visiting</c> indicates a back-edge
    ///     (cycle). The <c>currentPath</c> list reconstructs the human-readable cycle path for the
    ///     error message. After processing all children, the ID moves from <c>visiting</c> to
    ///     <c>visited</c> to prevent redundant traversal.
    /// </remarks>
    private static void ValidateCyclesFrom(
        string reqId,
        Dictionary<string, Requirement> allRequirements,
        List<LintIssue> issues,
        HashSet<string> visiting,
        List<string> currentPath,
        HashSet<string> visited)
    {
        visiting.Add(reqId);
        currentPath.Add(reqId);

        if (allRequirements.TryGetValue(reqId, out var requirement))
        {
            foreach (var childId in requirement.Children)
            {
                if (!allRequirements.TryGetValue(childId, out var childReq))
                {
                    issues.Add(new LintIssue(
                        requirement.Location ?? reqId,
                        LintSeverity.Error,
                        $"Requirement '{reqId}' references unknown child '{childId}'"));
                    continue;
                }

                if (visiting.Contains(childId))
                {
                    var cycleStart = currentPath.IndexOf(childId);
                    var cyclePath = string.Join(" -> ", currentPath.Skip(cycleStart).Append(childId));
                    var location = childReq.Location ?? childId;
                    issues.Add(new LintIssue(
                        location,
                        LintSeverity.Error,
                        $"Circular requirement reference detected: {cyclePath}"));
                }
                else if (!visited.Contains(childId))
                {
                    ValidateCyclesFrom(childId, allRequirements, issues, visiting, currentPath, visited);
                }
            }
        }

        visiting.Remove(reqId);
        currentPath.RemoveAt(currentPath.Count - 1);
        visited.Add(reqId);
    }

    /// <summary>
    ///     Parses a YAML string and returns the root node of its only document, or null for empty
    ///     documents. A second document is an error: a file holds one document, and files are combined
    ///     through <c>includes</c>.
    /// </summary>
    /// <param name="yaml">The YAML text to parse.</param>
    /// <returns>The root node, or null for an empty document.</returns>
    /// <exception cref="YamlException">
    ///     Thrown when the YAML is malformed, is nested deeper than <see cref="MaxNestingDepth"/>
    ///     levels, expands aliases beyond <see cref="MaxAliasExpansion"/> nodes, repeats a key in a
    ///     mapping, holds a second document, carries a tag outside the YAML Core schema or one that does
    ///     not match its value, or uses an alias with no anchor before it.
    /// </exception>
    private static YamlNode? ParseYaml(string yaml)
    {
        // The text is parsed as a string, never as a stream, so that a byte that cannot be
        // decoded has already been replaced by the file reader and cannot make the parser throw.
        using var reader = new StringReader(yaml);
        return new YamlTreeBuilder(Parser.CreateParser(reader, MaxNestingDepth)).Read();
    }

    /// <summary>
    ///     Gets a scalar node from a mapping node by key.
    /// </summary>
    /// <param name="mapping">The mapping node to search.</param>
    /// <param name="key">The key to look up.</param>
    /// <returns>The scalar node, or null if not found or not a scalar.</returns>
    private static YamlScalarNode? GetScalar(YamlMappingNode mapping, string key)
    {
        var keyNode = new YamlScalarNode(key);
        return mapping.Children.TryGetValue(keyNode, out var value) ? value as YamlScalarNode : null;
    }

    /// <summary>
    ///     Gets a sequence node from a mapping node by key, adding a type-mismatch lint issue if
    ///     the key exists but its value is not a sequence.
    /// </summary>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The file path for error locations.</param>
    /// <param name="mapping">The mapping node to search.</param>
    /// <param name="key">The key to look up.</param>
    /// <returns>The sequence node, or null if not found or a type error was reported.</returns>
    private static YamlSequenceNode? GetSequenceChecked(
        List<LintIssue> issues,
        string path,
        YamlMappingNode mapping,
        string key)
    {
        var keyNode = new YamlScalarNode(key);
        if (!mapping.Children.TryGetValue(keyNode, out var value))
        {
            return null;
        }

        if (value is YamlSequenceNode seq)
        {
            return seq;
        }

        issues.Add(new LintIssue(
            $"{path}({value.Start.Line},{value.Start.Column})",
            LintSeverity.Error,
            $"Field '{key}' must be a sequence"));
        return null;
    }

    /// <summary>
    ///     Gets a validated list of string values from a sequence field in a mapping node.
    ///     Adds a type-mismatch lint issue if the field is not a sequence. Adds an error lint
    ///     issue for each non-scalar entry. Optionally adds an error for blank entries.
    /// </summary>
    /// <param name="issues">The list to add lint issues to.</param>
    /// <param name="path">The file path for error locations.</param>
    /// <param name="mapping">The mapping node to search.</param>
    /// <param name="key">The key to look up.</param>
    /// <param name="nonScalarMessage">Error message to emit when an entry is not a scalar.</param>
    /// <param name="blankMessage">Error message to emit when an entry is blank, or null to allow blanks.</param>
    /// <returns>The list of valid string values (never null).</returns>
    private static List<string> GetValidatedStringList(
        List<LintIssue> issues,
        string path,
        YamlMappingNode mapping,
        string key,
        string nonScalarMessage,
        string? blankMessage = null)
    {
        var result = new List<string>();
        var sequence = GetSequenceChecked(issues, path, mapping, key);
        if (sequence == null)
        {
            return result;
        }

        foreach (var child in sequence.Children)
        {
            if (child is not YamlScalarNode scalar)
            {
                issues.Add(new LintIssue(
                    $"{path}({child.Start.Line},{child.Start.Column})",
                    LintSeverity.Error,
                    nonScalarMessage));
                continue;
            }

            if (blankMessage != null && string.IsNullOrWhiteSpace(scalar.Value))
            {
                issues.Add(new LintIssue(
                    $"{path}({scalar.Start.Line},{scalar.Start.Column})",
                    LintSeverity.Error,
                    blankMessage));
                continue;
            }

            // Null scalars (e.g. from '- ~' or '- null' in YAML) keep their raw text, so they are
            // reported or added like any other scalar value.
            result.Add(scalar.Value);
        }

        return result;
    }

    /// <summary>
    ///     A position in a YAML text, counting lines and columns from one as the diagnostics do.
    /// </summary>
    /// <param name="Line">The line (1-based).</param>
    /// <param name="Column">The column (1-based).</param>
    private readonly record struct YamlPosition(int Line, int Column);

    /// <summary>
    ///     A node of the tree that <see cref="YamlTreeBuilder"/> builds from the parsing events.
    /// </summary>
    /// <param name="start">The position where the node starts.</param>
    private abstract class YamlNode(YamlPosition start)
    {
        /// <summary>
        ///     Gets the position where the node starts. A node that an alias refers to keeps the
        ///     position of its anchor.
        /// </summary>
        public YamlPosition Start { get; } = start;
    }

    /// <summary>
    ///     A scalar node: the raw text of the scalar, whatever its style.
    /// </summary>
    private sealed class YamlScalarNode : YamlNode
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="YamlScalarNode"/> class, as a lookup key.
        /// </summary>
        /// <param name="value">The text of the scalar.</param>
        public YamlScalarNode(string value)
            : this(value, default)
        {
        }

        /// <summary>
        ///     Initializes a new instance of the <see cref="YamlScalarNode"/> class.
        /// </summary>
        /// <param name="value">The text of the scalar.</param>
        /// <param name="start">The position where the scalar starts.</param>
        public YamlScalarNode(string value, YamlPosition start)
            : base(start)
        {
            Value = value;
        }

        /// <summary>
        ///     Gets the text of the scalar; empty for a scalar with no text.
        /// </summary>
        public string Value { get; }
    }

    /// <summary>
    ///     A sequence node: its child nodes in document order.
    /// </summary>
    /// <param name="start">The position where the sequence starts.</param>
    private sealed class YamlSequenceNode(YamlPosition start) : YamlNode(start)
    {
        /// <summary>
        ///     Gets the child nodes in document order.
        /// </summary>
        public List<YamlNode> Children { get; } = [];
    }

    /// <summary>
    ///     A mapping node: its entries in document order, looked up by key.
    /// </summary>
    /// <param name="start">The position where the mapping starts.</param>
    private sealed class YamlMappingNode(YamlPosition start) : YamlNode(start)
    {
        /// <summary>
        ///     Gets the entries in document order. Keys compare by <see cref="YamlNodeComparer"/>, so a
        ///     key repeated in one mapping is detected while the tree is built.
        /// </summary>
        public Dictionary<YamlNode, YamlNode> Children { get; } = new(YamlNodeComparer.Instance);
    }

    /// <summary>
    ///     Compares nodes as mapping keys: scalars by text, sequences by children, and mappings by
    ///     identity (an alias of a mapping is the same mapping). Every tag has been checked against
    ///     its value by then, so a key is its text, whether it is tagged or not.
    /// </summary>
    private sealed class YamlNodeComparer : IEqualityComparer<YamlNode>
    {
        /// <summary>
        ///     Gets the shared instance.
        /// </summary>
        public static YamlNodeComparer Instance { get; } = new();

        /// <summary>
        ///     Determines whether two nodes are the same mapping key.
        /// </summary>
        /// <param name="x">The first node.</param>
        /// <param name="y">The second node.</param>
        /// <returns><see langword="true"/> when the nodes are the same key.</returns>
        public bool Equals(YamlNode? x, YamlNode? y)
        {
            if (ReferenceEquals(x, y))
            {
                return true;
            }

            switch (x)
            {
                case YamlScalarNode xs when y is YamlScalarNode ys:
                    return string.Equals(xs.Value, ys.Value, StringComparison.Ordinal);

                case YamlSequenceNode xq when y is YamlSequenceNode yq:
                    return xq.Children.Count == yq.Children.Count
                           && xq.Children.Zip(yq.Children).All(pair => Equals(pair.First, pair.Second));

                default:
                    return false;
            }
        }

        /// <summary>
        ///     Gets a hash code that is equal for nodes that <see cref="Equals(YamlNode?, YamlNode?)"/>
        ///     treats as the same key.
        /// </summary>
        /// <param name="obj">The node.</param>
        /// <returns>The hash code.</returns>
        public int GetHashCode(YamlNode obj)
        {
            switch (obj)
            {
                case YamlScalarNode scalar:
                    return scalar.Value.GetHashCode(StringComparison.Ordinal);

                case YamlSequenceNode sequence:
                    var hash = new HashCode();
                    foreach (var child in sequence.Children)
                    {
                        hash.Add(GetHashCode(child));
                    }

                    return hash.ToHashCode();

                default:
                    return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
            }
        }
    }

    /// <summary>
    ///     Builds the tree of the only document of a text from the parsing events, within fixed limits.
    /// </summary>
    /// <remarks>
    ///     The parser is read forward one event at a time. An alias becomes the node of its anchor,
    ///     so aliases are never copied; the nodes that aliases stand for are only counted, and the
    ///     build fails once they exceed <see cref="MaxAliasExpansion"/>. An anchor is defined once
    ///     its node is complete, so an alias can never refer to a node that contains it, and anchors
    ///     belong to one document. The recursion is bounded by the nesting limit of the parser.
    /// </remarks>
    /// <param name="parser">The event parser, before its first event.</param>
    private sealed class YamlTreeBuilder(IParser parser)
    {
        // The tags of the YAML Core schema (!!str and its siblings), the only tags a requirements file may carry

        /// <summary>The Core tag of a null.</summary>
        private const string NullTag = "tag:yaml.org,2002:null";

        /// <summary>The Core tag of a boolean.</summary>
        private const string BoolTag = "tag:yaml.org,2002:bool";

        /// <summary>The Core tag of an integer.</summary>
        private const string IntTag = "tag:yaml.org,2002:int";

        /// <summary>The Core tag of a float.</summary>
        private const string FloatTag = "tag:yaml.org,2002:float";

        /// <summary>The Core tag of a string.</summary>
        private const string StrTag = "tag:yaml.org,2002:str";

        /// <summary>The Core tag of a sequence.</summary>
        private const string SeqTag = "tag:yaml.org,2002:seq";

        /// <summary>The Core tag of a mapping.</summary>
        private const string MapTag = "tag:yaml.org,2002:map";

        /// <summary>
        ///     The text that the Core schema resolves to an integer: decimal, <c>0o</c> octal, or <c>0x</c> hexadecimal.
        ///     YAML 1.1 forms (<c>010</c>, <c>0b</c>, <c>_</c>, sexagesimal) are not integers.
        /// </summary>
        private static readonly Regex IntPattern = new(
            @"\A([-+]?[0-9]+|0o[0-7]+|0x[0-9a-fA-F]+)\z",
            RegexOptions.Compiled | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));

        /// <summary>
        ///     The text that the Core schema resolves to a float: a number with a fraction or exponent, an integer,
        ///     an infinity, or not-a-number.
        /// </summary>
        private static readonly Regex FloatPattern = new(
            @"\A([-+]?(\.[0-9]+|[0-9]+(\.[0-9]*)?)([eE][-+]?[0-9]+)?|[-+]?\.(inf|Inf|INF)|\.(nan|NaN|NAN))\z",
            RegexOptions.Compiled | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));

        /// <summary>
        ///     The completed nodes that carry an anchor in the current document, with the number of
        ///     nodes each stands for.
        /// </summary>
        private readonly Dictionary<string, (YamlNode Node, long Size)> _anchors = new(StringComparer.Ordinal);

        /// <summary>
        ///     The number of nodes that the aliases of the current document stand for.
        /// </summary>
        private long _expanded;

        /// <summary>
        ///     Reads the whole stream and returns the root of its only document.
        /// </summary>
        /// <returns>The root node of the document, or null when the text holds no document.</returns>
        /// <exception cref="YamlException">
        ///     Thrown for a defect of the text, including a second document: a requirements file holds one
        ///     document, and files are combined through <c>includes</c>.
        /// </exception>
        public YamlNode? Read()
        {
            YamlNode? root = null;
            var documents = 0;

            // The stream start, then each document until the end of the stream
            parser.MoveNext();
            while (parser.MoveNext() && parser.Current is DocumentStart documentStart)
            {
                // Only one document is allowed, and it is refused as soon as it starts
                if (++documents > 1)
                {
                    throw new YamlException(documentStart.Start, documentStart.End, "Expected 'StreamEnd', got 'DocumentStart'");
                }

                _anchors.Clear();
                _expanded = 0;
                parser.MoveNext();

                // An alias cannot be the whole document: anchors belong to one document
                if (parser.Current is AnchorAlias)
                {
                    throw Fail(default, "A document cannot contain only an alias");
                }

                root = BuildNode(out _);
            }

            return root;
        }

        /// <summary>
        ///     Creates the failure that the loader reports at a zero-based mark.
        /// </summary>
        /// <param name="mark">The zero-based mark.</param>
        /// <param name="reason">What is wrong.</param>
        /// <returns>The exception to throw.</returns>
        private static YamlException Fail(Mark mark, string reason) => new(mark, mark, reason);

        /// <summary>
        ///     Converts a position back to the zero-based mark of the failure that reports it.
        /// </summary>
        /// <param name="position">The position (1-based; the default position stands for the start of the text).</param>
        /// <returns>The mark.</returns>
        private static Mark ToMark(YamlPosition position) =>
            new(0, Math.Max(position.Line - 1, 0), Math.Max(position.Column - 1, 0));

        /// <summary>
        ///     Gets the position of an event, counting lines and columns from one.
        /// </summary>
        /// <param name="parsingEvent">The event.</param>
        /// <returns>The position.</returns>
        private static YamlPosition PositionOf(ParsingEvent parsingEvent) =>
            new(parsingEvent.Start.Line + 1, parsingEvent.Start.Column + 1);

        /// <summary>
        ///     Builds the node that starts at the current event and leaves the parser after it.
        /// </summary>
        /// <param name="size">The number of nodes the node stands for, aliases included.</param>
        /// <returns>The node.</returns>
        /// <exception cref="YamlException">Thrown for a defect of the text.</exception>
        private YamlNode BuildNode(out long size)
        {
            switch (parser.Current)
            {
                case Scalar scalar:
                    CheckScalarTag(scalar);
                    var scalarNode = new YamlScalarNode(scalar.Value ?? string.Empty, PositionOf(scalar));
                    size = 1;
                    parser.MoveNext();
                    return Register(scalar, scalarNode, size);

                case SequenceStart sequenceStart:
                    CheckCollectionTag(sequenceStart, SeqTag, "a sequence");
                    var sequenceNode = new YamlSequenceNode(PositionOf(sequenceStart));
                    size = 1;
                    parser.MoveNext();
                    while (parser.Current is not SequenceEnd)
                    {
                        sequenceNode.Children.Add(BuildNode(out var childSize));
                        size += childSize;
                    }

                    parser.MoveNext();
                    return Register(sequenceStart, sequenceNode, size);

                case MappingStart mappingStart:
                    CheckCollectionTag(mappingStart, MapTag, "a mapping");
                    var mappingNode = new YamlMappingNode(PositionOf(mappingStart));
                    size = 1;
                    parser.MoveNext();
                    while (parser.Current is not MappingEnd)
                    {
                        var key = BuildNode(out var keySize);
                        var value = BuildNode(out var valueSize);
                        if (!mappingNode.Children.TryAdd(key, value))
                        {
                            throw Fail(ToMark(key.Start), $"Duplicate key {Describe(key)}");
                        }

                        size += keySize + valueSize;
                    }

                    parser.MoveNext();
                    return Register(mappingStart, mappingNode, size);

                case AnchorAlias alias:
                    // An alias is not a NodeEvent, so it is handled on its own, as a key too
                    if (!_anchors.TryGetValue(alias.Value, out var target))
                    {
                        throw Fail(default, $"The anchor '{alias.Value}' does not exists");
                    }

                    _expanded += target.Size;
                    if (_expanded > MaxAliasExpansion)
                    {
                        throw Fail(
                            alias.Start,
                            $"Aliases expand to more than {MaxAliasExpansion} nodes, the limit of requirements files.");
                    }

                    size = target.Size;
                    parser.MoveNext();
                    return target.Node;

                default:
                    throw new InvalidOperationException($"Unexpected YAML event {parser.Current?.GetType().Name}.");
            }
        }

        /// <summary>
        ///     Defines the anchor of a completed node, when the event carries one.
        /// </summary>
        /// <typeparam name="T">The type of the node.</typeparam>
        /// <param name="nodeEvent">The event that started the node.</param>
        /// <param name="node">The completed node.</param>
        /// <param name="size">The number of nodes the node stands for.</param>
        /// <returns>The node.</returns>
        private T Register<T>(NodeEvent nodeEvent, T node, long size)
            where T : YamlNode
        {
            if (!string.IsNullOrEmpty(nodeEvent.Anchor))
            {
                _anchors[nodeEvent.Anchor] = (node, size);
            }

            return node;
        }

        /// <summary>
        ///     Checks that the explicit tag of a scalar, if any, is a tag of the YAML Core schema and
        ///     matches the text of the scalar. A tag never converts a value: <c>!!int abc</c> is refused
        ///     rather than read as text.
        /// </summary>
        /// <param name="scalar">The scalar event.</param>
        /// <exception cref="YamlException">Thrown for a tag outside the Core schema or one that does not match the text.</exception>
        private static void CheckScalarTag(Scalar scalar)
        {
            var tag = scalar.Tag;
            if (string.IsNullOrEmpty(tag))
            {
                return;
            }

            var text = scalar.Value ?? string.Empty;
            var matches = tag switch
            {
                StrTag => true,
                NullTag => text is "" or "~" or "null" or "Null" or "NULL",
                BoolTag => text is "true" or "True" or "TRUE" or "false" or "False" or "FALSE",
                IntTag => IntPattern.IsMatch(text),
                FloatTag => FloatPattern.IsMatch(text),
                SeqTag or MapTag => false,
                _ => throw Fail(ToMark(PositionOf(scalar)), $"Encountered an unresolved tag '{tag}'"),
            };

            if (!matches)
            {
                throw Fail(ToMark(PositionOf(scalar)), $"The tag '{tag}' does not match the value '{text}'");
            }
        }

        /// <summary>
        ///     Checks that the explicit tag of a sequence or mapping, if any, is the Core tag of that kind.
        /// </summary>
        /// <param name="nodeEvent">The event that starts the collection.</param>
        /// <param name="expectedTag">The Core tag of the kind of collection.</param>
        /// <param name="kind">The kind of collection, for the message.</param>
        /// <exception cref="YamlException">Thrown for a tag outside the Core schema or one of another kind.</exception>
        private static void CheckCollectionTag(NodeEvent nodeEvent, string expectedTag, string kind)
        {
            var tag = nodeEvent.Tag;
            if (string.IsNullOrEmpty(tag) || tag == expectedTag)
            {
                return;
            }

            var message = tag is StrTag or NullTag or BoolTag or IntTag or FloatTag or SeqTag or MapTag
                ? $"The tag '{tag}' does not match {kind}"
                : $"Encountered an unresolved tag '{tag}'";
            throw Fail(ToMark(PositionOf(nodeEvent)), message);
        }

        /// <summary>
        ///     Describes a mapping key for the message of a repeated key.
        /// </summary>
        /// <param name="node">The key.</param>
        /// <returns>The text of a scalar, <c>[ a, b ]</c> for a sequence, <c>{ { k, v } }</c> for a mapping.</returns>
        private static string Describe(YamlNode node) =>
            node switch
            {
                YamlScalarNode scalar => scalar.Value,
                YamlSequenceNode sequence => $"[ {string.Join(", ", sequence.Children.Select(Describe))} ]",
                YamlMappingNode mapping =>
                    $"{{ {string.Join(", ", mapping.Children.Select(pair => $"{{ {Describe(pair.Key)}, {Describe(pair.Value)} }}"))} }}",
                _ => string.Empty,
            };
    }
}

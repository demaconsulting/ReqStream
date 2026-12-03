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
using DemaConsulting.ReqStream.Utilities;

namespace DemaConsulting.ReqStream.Tests.Modeling;

/// <summary>
/// Unit tests for Requirements Markdown export functionality.
/// </summary>
public sealed class RequirementsExportTests : IDisposable
{
    /// <summary>Temporary directory providing isolated file-system workspace for this test class instance.</summary>
    private readonly TemporaryDirectory _testDirectory = new();

    /// <summary>
    /// Initialize test by creating a temporary test directory.
    /// </summary>
    public RequirementsExportTests()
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
    /// Test exporting a simple requirements document to Markdown.
    /// </summary>
    [Fact]
    public void Requirements_Export_SimpleRequirements_CreatesMarkdownFile()
    {
        // Arrange: create a requirements YAML file with two security requirements
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
      - id: SYS-SEC-002
        title: The system shall enforce password complexity.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export requirements to a Markdown file
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        requirements.Export(mdPath);

        // Assert: file is created and contains the expected section heading and requirement table rows
        Assert.True(File.Exists(mdPath));
        var content = File.ReadAllText(mdPath);
        Assert.Contains("# System Security", content);
        Assert.Contains("| ID | Title |", content);
        Assert.Contains("| SYS-SEC-001 | The system shall support credentials authentication. |", content);
        Assert.Contains("| SYS-SEC-002 | The system shall enforce password complexity. |", content);
    }

    /// <summary>
    /// Test exporting requirements with custom depth.
    /// </summary>
    [Fact]
    public void Requirements_Export_WithCustomDepth_UsesCorrectHeaderLevel()
    {
        // Arrange: create a requirements YAML file with one requirement
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export with depth 3
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        requirements.Export(mdPath, depth: 3);

        // Assert: heading uses the requested depth level (###)
        var content = File.ReadAllText(mdPath);
        Assert.Contains("### System Security", content);
    }

    /// <summary>
    /// Test exporting nested sections with proper hierarchy.
    /// </summary>
    [Fact]
    public void Requirements_Export_NestedSections_CreatesHierarchy()
    {
        // Arrange: create a requirements YAML file with nested sections
        var yamlContent = @"---
sections:
  - title: Data Management
    sections:
      - title: User Authentication
        requirements:
          - id: AUTH-001
            title: All requests shall be authenticated.
      - title: Logging
        requirements:
          - id: LOG-001
            title: All requests shall be logged.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export requirements to Markdown
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        requirements.Export(mdPath);

        // Assert: parent and child section headings are nested at correct depths
        var content = File.ReadAllText(mdPath);
        Assert.Contains("# Data Management", content);
        Assert.Contains("## User Authentication", content);
        Assert.Contains("## Logging", content);
        Assert.Contains("| AUTH-001 | All requests shall be authenticated. |", content);
        Assert.Contains("| LOG-001 | All requests shall be logged. |", content);
    }

    /// <summary>
    /// Test exporting a section with no requirements (only subsections).
    /// </summary>
    [Fact]
    public void Requirements_Export_SectionWithNoRequirements_CreatesHeaderOnly()
    {
        // Arrange: create a requirements YAML file with a parent section that has no direct requirements
        var yamlContent = @"---
sections:
  - title: Parent Section
    sections:
      - title: Child Section
        requirements:
          - id: CHILD-001
            title: Child requirement.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export requirements to Markdown
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        requirements.Export(mdPath);

        // Assert: parent section heading is emitted even though it contains no direct requirements
        var content = File.ReadAllText(mdPath);
        Assert.Contains("# Parent Section", content);
        Assert.Contains("## Child Section", content);
        Assert.Contains("| CHILD-001 | Child requirement. |", content);
    }

    /// <summary>
    /// Test that export throws exception when file path is null.
    /// </summary>
    [Fact]
    public void Requirements_Export_NullFilePath_ThrowsArgumentException()
    {
        // Arrange: load a valid requirements file
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act + Assert: calling Export with null path throws ArgumentException
        var ex = Assert.Throws<ArgumentException>(() => requirements.Export(null!));
        Assert.Contains("File path cannot be null or empty", ex.Message);
    }

    /// <summary>
    /// Test that export throws exception when file path is empty.
    /// </summary>
    [Fact]
    public void Requirements_Export_EmptyFilePath_ThrowsArgumentException()
    {
        // Arrange: load a valid requirements file
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act + Assert: calling Export with empty path throws ArgumentException
        var ex = Assert.Throws<ArgumentException>(() => requirements.Export(string.Empty));
        Assert.Contains("File path cannot be null or empty", ex.Message);
    }

    /// <summary>
    /// Test exporting multiple sections at the root level.
    /// </summary>
    [Fact]
    public void Requirements_Export_MultipleSections_ExportsAll()
    {
        // Arrange: create a requirements YAML file with two top-level sections
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
  - title: Data Management
    requirements:
      - id: DATA-001
        title: All requests shall be logged.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export requirements to Markdown
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        requirements.Export(mdPath);

        // Assert: both top-level section headings and their requirement rows are present
        var content = File.ReadAllText(mdPath);
        Assert.Contains("# System Security", content);
        Assert.Contains("# Data Management", content);
        Assert.Contains("| SYS-SEC-001 | The system shall support credentials authentication. |", content);
        Assert.Contains("| DATA-001 | All requests shall be logged. |", content);
    }

    /// <summary>
    /// Test exporting empty requirements document.
    /// </summary>
    [Fact]
    public void Requirements_Export_EmptyRequirements_CreatesEmptyFile()
    {
        // Arrange: create an empty requirements YAML file
        var yamlContent = @"---
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export requirements to Markdown
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        requirements.Export(mdPath);

        // Assert: file is created and its content is empty (no sections to emit)
        Assert.True(File.Exists(mdPath));
        var content = File.ReadAllText(mdPath);
        Assert.Equal(string.Empty, content);
    }

    /// <summary>
    /// Test exporting justifications for requirements with justification field.
    /// </summary>
    [Fact]
    public void Requirements_ExportJustifications_WithJustifications_CreatesMarkdownFile()
    {
        // Arrange: create a requirements YAML file with two requirements with justifications
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
        justification: |
          This requirement ensures that only authorized users can access
          the system, maintaining data security and integrity.
      - id: SYS-SEC-002
        title: The system shall enforce password complexity.
        justification: |
          Strong passwords reduce the risk of unauthorized access through
          brute force or dictionary attacks.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export justifications to Markdown
        var mdPath = _testDirectory.GetFilePath("justifications.md");
        requirements.ExportJustifications(mdPath);

        // Assert: file is created with section heading, requirement sub-headings, bold titles, and justification text
        Assert.True(File.Exists(mdPath));
        var content = File.ReadAllText(mdPath);
        Assert.Contains("# System Security", content);
        Assert.Contains("## SYS-SEC-001", content);
        Assert.Contains("**The system shall support credentials authentication.**", content);
        Assert.Contains("authorized users", content);
        Assert.Contains("## SYS-SEC-002", content);
        Assert.Contains("**The system shall enforce password complexity.**", content);
        Assert.Contains("brute force", content);
    }

    /// <summary>
    /// Test exporting justifications with custom depth.
    /// </summary>
    [Fact]
    public void Requirements_ExportJustifications_WithCustomDepth_UsesCorrectHeaderLevel()
    {
        // Arrange: create a requirements YAML file with one requirement with justification
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
        justification: This ensures data security.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export justifications with depth 2
        var mdPath = _testDirectory.GetFilePath("justifications.md");
        requirements.ExportJustifications(mdPath, depth: 2);

        // Assert: section heading uses depth 2 (##) and requirement sub-heading uses depth 3 (###)
        var content = File.ReadAllText(mdPath);
        Assert.Contains("## System Security", content);
        Assert.Contains("### SYS-SEC-001", content);
        Assert.Contains("**The system shall support credentials authentication.**", content);
    }

    /// <summary>
    /// Test exporting justifications for requirements without justification field.
    /// </summary>
    [Fact]
    public void Requirements_ExportJustifications_WithoutJustifications_CreatesHeadersOnly()
    {
        // Arrange: create a requirements YAML file with a requirement that has no justification
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export justifications to Markdown
        var mdPath = _testDirectory.GetFilePath("justifications.md");
        requirements.ExportJustifications(mdPath);

        // Assert: expected structure is present and no justification body text appears
        Assert.True(File.Exists(mdPath));
        var content = File.ReadAllText(mdPath);
        Assert.Contains("# System Security", content);
        Assert.Contains("## SYS-SEC-001", content);
        Assert.Contains("**The system shall support credentials authentication.**", content);
        Assert.DoesNotContain("The system shall support credentials authentication.\n\n", content);
    }

    /// <summary>
    /// Test exporting justifications with nested sections.
    /// </summary>
    [Fact]
    public void Requirements_ExportJustifications_NestedSections_CreatesHierarchy()
    {
        // Arrange: create a requirements YAML file with nested sections and justifications
        var yamlContent = @"---
sections:
  - title: Data Management
    sections:
      - title: User Authentication
        requirements:
          - id: AUTH-001
            title: All requests shall be authenticated.
            justification: Protects against unauthorized access.
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export justifications to Markdown
        var mdPath = _testDirectory.GetFilePath("justifications.md");
        requirements.ExportJustifications(mdPath);

        // Assert: parent and child section headings are at correct depths with requirement sub-headings
        var content = File.ReadAllText(mdPath);
        Assert.Contains("# Data Management", content);
        Assert.Contains("## User Authentication", content);
        Assert.Contains("### AUTH-001", content);
        Assert.Contains("**All requests shall be authenticated.**", content);
        Assert.Contains("unauthorized access", content);
    }

    /// <summary>
    /// Test exporting requirements with filter tags.
    /// </summary>
    [Fact]
    public void Requirements_Export_WithFilterTags_ExportsOnlyMatchingRequirements()
    {
        // Arrange: create a requirements YAML file with requirements tagged security and performance
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
        tags:
          - security
          - critical
      - id: SYS-SEC-002
        title: The system shall enforce password complexity.
        tags:
          - security
      - id: SYS-PERF-001
        title: The system shall respond within 100ms.
        tags:
          - performance
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export with security filter
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        var filterTags = new HashSet<string> { "security" };
        requirements.Export(mdPath, filterTags: filterTags);

        // Assert: only security-tagged requirements are included; performance requirement is absent
        Assert.True(File.Exists(mdPath));
        var content = File.ReadAllText(mdPath);
        Assert.Contains("# System Security", content);
        Assert.Contains("| SYS-SEC-001 | The system shall support credentials authentication. |", content);
        Assert.Contains("| SYS-SEC-002 | The system shall enforce password complexity. |", content);
        Assert.DoesNotContain("SYS-PERF-001", content);
        Assert.DoesNotContain("respond within 100ms", content);
    }

    /// <summary>
    /// Test exporting requirements with multiple filter tags.
    /// </summary>
    [Fact]
    public void Requirements_Export_WithMultipleFilterTags_ExportsRequirementsMatchingAnyTag()
    {
        // Arrange: create a requirements YAML file with security, performance, and data-integrity requirements
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
        tags:
          - security
      - id: SYS-PERF-001
        title: The system shall respond within 100ms.
        tags:
          - performance
      - id: SYS-DATA-001
        title: The system shall maintain data integrity.
        tags:
          - data-integrity
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export with security and data-integrity filter
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        var filterTags = new HashSet<string> { "security", "data-integrity" };
        requirements.Export(mdPath, filterTags: filterTags);

        // Assert: security and data-integrity requirements are included; performance requirement is absent
        Assert.True(File.Exists(mdPath));
        var content = File.ReadAllText(mdPath);
        Assert.Contains("| SYS-SEC-001 | The system shall support credentials authentication. |", content);
        Assert.Contains("| SYS-DATA-001 | The system shall maintain data integrity. |", content);
        Assert.DoesNotContain("SYS-PERF-001", content);
    }

    /// <summary>
    /// Test exporting requirements with filter that matches no requirements.
    /// </summary>
    [Fact]
    public void Requirements_Export_WithFilterMatchingNoRequirements_ExportsEmptyFile()
    {
        // Arrange: create a requirements YAML file with only security-tagged requirements
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
        tags:
          - security
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export with a performance filter that matches nothing
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        var filterTags = new HashSet<string> { "performance" };
        requirements.Export(mdPath, filterTags: filterTags);

        // Assert: file is created but contains no section headings or requirement rows
        Assert.True(File.Exists(mdPath));
        var content = File.ReadAllText(mdPath);
        Assert.DoesNotContain("System Security", content);
        Assert.DoesNotContain("SYS-SEC-001", content);
    }

    /// <summary>
    /// Test exporting requirements without filter exports all requirements.
    /// </summary>
    [Fact]
    public void Requirements_Export_WithoutFilter_ExportsAllRequirements()
    {
        // Arrange: create a requirements YAML file with security and performance requirements
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
        tags:
          - security
      - id: SYS-PERF-001
        title: The system shall respond within 100ms.
        tags:
          - performance
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export with no filter
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        requirements.Export(mdPath);

        // Assert: all requirements from all tags are present in the output
        Assert.True(File.Exists(mdPath));
        var content = File.ReadAllText(mdPath);
        Assert.Contains("| SYS-SEC-001 | The system shall support credentials authentication. |", content);
        Assert.Contains("| SYS-PERF-001 | The system shall respond within 100ms. |", content);
    }

    /// <summary>
    /// Test exporting justifications with filter tags.
    /// </summary>
    [Fact]
    public void Requirements_ExportJustifications_WithFilterTags_ExportsOnlyMatchingRequirements()
    {
        // Arrange: create a requirements YAML file with security and performance requirements with justifications
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
        justification: Authentication is critical for security.
        tags:
          - security
          - critical
      - id: SYS-PERF-001
        title: The system shall respond within 100ms.
        justification: Performance is important for user experience.
        tags:
          - performance
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export justifications with security filter
        var mdPath = _testDirectory.GetFilePath("justifications.md");
        var filterTags = new HashSet<string> { "security" };
        requirements.ExportJustifications(mdPath, filterTags: filterTags);

        // Assert: only the security-tagged requirement and its justification are present
        var content = File.ReadAllText(mdPath);
        Assert.Contains("# System Security", content);
        Assert.Contains("## SYS-SEC-001", content);
        Assert.Contains("Authentication is critical for security.", content);
        Assert.DoesNotContain("SYS-PERF-001", content);
        Assert.DoesNotContain("Performance is important", content);
    }

    /// <summary>
    /// Test exporting with filter excludes sections with no matching requirements.
    /// </summary>
    [Fact]
    public void Requirements_Export_WithFilterExcludesEmptySections_OnlyShowsSectionsWithMatchingRequirements()
    {
        // Arrange: create a requirements YAML file with two top-level sections, each with differently tagged requirements
        var yamlContent = @"---
sections:
  - title: System Security
    requirements:
      - id: SYS-SEC-001
        title: The system shall support credentials authentication.
        tags:
          - security
  - title: Performance
    requirements:
      - id: SYS-PERF-001
        title: The system shall respond within 100ms.
        tags:
          - performance
";
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, yamlContent);
        var loadResult = Requirements.Load(reqPath);
        Assert.NotNull(loadResult.Requirements);
        var requirements = loadResult.Requirements;

        // Act: export with security filter
        var mdPath = _testDirectory.GetFilePath("requirements.md");
        var filterTags = new HashSet<string> { "security" };
        requirements.Export(mdPath, filterTags: filterTags);

        // Assert: the security section and its requirement are present; the performance section is absent
        Assert.True(File.Exists(mdPath));
        var content = File.ReadAllText(mdPath);
        Assert.Contains("# System Security", content);
        Assert.Contains("| SYS-SEC-001 |", content);
        Assert.DoesNotContain("Performance", content);
        Assert.DoesNotContain("SYS-PERF-001", content);
    }

    /// <summary>
    /// Test that Export writes the report into a folder that does not exist yet, creating it.
    /// </summary>
    [Fact]
    public void Requirements_Export_MissingFolder_CreatesFolderAndFile()
    {
        // Arrange: load a single requirement
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, """
            sections:
              - title: Folder Section
                requirements:
                  - id: FOLDER-001
                    title: The system shall do something.
            """);
        var requirements = Requirements.Load(reqPath).Requirements;
        Assert.NotNull(requirements);

        // Act: export into a missing nested folder
        var mdPath = Path.Combine(_testDirectory.DirectoryPath, "out", "nested", "requirements.md");
        requirements.Export(mdPath);

        // Assert: the folder and the report exist
        Assert.True(File.Exists(mdPath));
        Assert.Contains("FOLDER-001", File.ReadAllText(mdPath));
    }

    /// <summary>
    /// Test that ExportJustifications writes the report into a folder that does not exist yet, creating it.
    /// </summary>
    [Fact]
    public void Requirements_ExportJustifications_MissingFolder_CreatesFolderAndFile()
    {
        // Arrange: load a single requirement with a justification
        var reqPath = _testDirectory.GetFilePath("requirements.yaml");
        File.WriteAllText(reqPath, """
            sections:
              - title: Folder Section
                requirements:
                  - id: FOLDER-002
                    title: The system shall do something.
                    justification: Folder creation rationale.
            """);
        var requirements = Requirements.Load(reqPath).Requirements;
        Assert.NotNull(requirements);

        // Act: export the justifications into a missing nested folder
        var mdPath = Path.Combine(_testDirectory.DirectoryPath, "out", "nested", "justifications.md");
        requirements.ExportJustifications(mdPath);

        // Assert: the folder and the report exist
        Assert.True(File.Exists(mdPath));
        var content = File.ReadAllText(mdPath);
        Assert.Contains("FOLDER-002", content);
        Assert.Contains("Folder creation rationale.", content);
    }
}

### PathHelpers

#### Verification Approach

The PathHelpers unit is verified using xUnit unit tests in `PathHelpersTests.cs`. Tests assert
correct behavior for valid path combinations and verify that path-traversal attempts are
rejected with `ArgumentException`.

#### Test Environment

The PathHelpers unit tests require no setup beyond the standard xUnit test runner and .NET runtime.
No file system access or external dependencies are used.

#### Acceptance Criteria

The PathHelpers unit verification is complete when all xUnit tests in `PathHelpersTests.cs` pass
without uncaught exceptions and all assertions succeed. The unit is considered verified when every
PathHelpers requirement is mapped to at least one passing test method in the ReqStream trace
matrix.

#### Test Scenarios

**Valid Path**: Tests verify that `SafePathCombine` correctly combines paths that remain within
the base directory. This scenario is tested by
`PathHelpers_SafePathCombine_ValidRelativePath_ReturnsCombinedPath` and
`PathHelpers_SafePathCombine_ValidSubdirectory_ReturnsCombinedPath`.

**Path Traversal**: Tests verify that path-traversal attempts using `..`, nested `../..`, and
absolute path overrides are rejected. This scenario is tested by
`PathHelpers_SafePathCombine_DotDotPath_ThrowsArgumentException`,
`PathHelpers_SafePathCombine_DeepDotDotPath_ThrowsArgumentException`, and
`PathHelpers_SafePathCombine_AbsoluteOverridePath_ThrowsArgumentException`.

**Null Input**: Tests verify that null base path and null relative path inputs are rejected with
`ArgumentNullException`. This scenario is tested by
`PathHelpers_SafePathCombine_NullBasePath_ThrowsArgumentNullException` and
`PathHelpers_SafePathCombine_NullRelativePath_ThrowsArgumentNullException`.

**Output Folder**: Tests verify that `CreateParentDirectory` creates every missing folder of an
output file path, leaves an existing folder and its contents unchanged, throws `IOException` when
a file has the folder's name, and rejects `null`, empty, and blank paths. This scenario is tested
by `PathHelpers_CreateParentDirectory_MissingFolder_CreatesFolder`,
`PathHelpers_CreateParentDirectory_ExistingFolder_KeepsContents`,
`PathHelpers_CreateParentDirectory_FolderIsFile_ThrowsIOException`,
`PathHelpers_CreateParentDirectory_NullPath_ThrowsArgumentNullException`, and
`PathHelpers_CreateParentDirectory_EmptyPath_ThrowsArgumentException`.

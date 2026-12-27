package ReqStream_RequirementsLoader {
    private import SoftwareItemMetadata::*;

    part def RequirementsLoader {
        doc /* YAML deserializer and lint validator for requirements files. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.ReqStream/Modeling/RequirementsLoader.cs");
            testFiles = ("test/DemaConsulting.ReqStream.Tests/Modeling/RequirementsLoaderTests.cs");
            designFiles = ("docs/design/reqstream/modeling/requirements-loader.md");
            verificationFiles = ("docs/verification/reqstream/modeling/requirements-loader.md");
            requirementFiles = ("docs/reqstream/reqstream/modeling/requirements-loader.yaml");
        }
    }

    // Parses requirements YAML through the SharpYaml event parser
    dependency RequirementsLoader to OtsDependencies::SharpYaml;
}

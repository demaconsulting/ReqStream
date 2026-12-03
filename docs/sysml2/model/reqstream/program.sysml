package ReqStream_Program {
    private import SoftwareItemMetadata::*;

    part def Program {
        doc /* Entry point, execution orchestrator, and orphan-check reporting/enforcement. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.ReqStream/Program.cs");
            testFiles = ("test/DemaConsulting.ReqStream.Tests/ProgramTests.cs");
            designFiles = ("docs/design/reqstream/program.md");
            verificationFiles = ("docs/verification/reqstream/program.md");
            requirementFiles = ("docs/reqstream/reqstream/program.yaml");
        }
    }

    // Classifies YAML parser failures as expected errors
    dependency Program to OtsDependencies::YamlDotNet;
}

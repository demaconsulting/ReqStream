package ReqStream_Validation {
    private import SoftwareItemMetadata::*;

    part def Validation {
        doc /* Self-validation test runner. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.ReqStream/SelfTest/Validation.cs");
            testFiles = ("test/DemaConsulting.ReqStream.Tests/SelfTest/ValidationTests.cs");
            designFiles = ("docs/design/reqstream/self-test/validation.md");
            verificationFiles = ("docs/verification/reqstream/self-test/validation.md");
            requirementFiles = ("docs/reqstream/reqstream/self-test/validation.yaml");
        }
    }

    // Writes the self-validation results as TRX or JUnit files
    dependency Validation to OtsDependencies::TestResults;
}

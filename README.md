# ![ReqStream: Requirements traced to test results][hero]

[![GitHub forks][forks-shield]][forks-url]
[![GitHub stars][stars-shield]][stars-url]
[![GitHub contributors][contributors-shield]][contributors-url]
[![License][license-shield]][license-url]
[![Build][build-shield]][build-url]
[![Quality Gate][quality-gate-shield]][quality-gate-url]
[![Security][security-shield]][security-url]
[![NuGet][nuget-shield]][nuget-url]

<!-- IMPORTANT: All links in this file must be absolute URLs.
     This file is distributed in packages and relative links will not resolve. -->

ReqStream is a .NET command-line tool for managing software requirements in YAML format, providing validation,
linting, traceability, and test-mapping capabilities.

The workflow below shows how to use it: author requirements in YAML, run ReqStream from the command line
or a CI pipeline, and use the generated reports and exit code as compliance evidence and a quality gate.

![ReqStream workflow: author requirements YAML with linked tests, run reqstream from the command line or a CI
pipeline, get a requirements report, trace matrix, justifications, and a pass/fail exit code, then use them as a
CI quality gate, compliance evidence, release documents, or focused audits][workflow]

## Features

ReqStream provides:

- 📝 **YAML Requirements**: Human-readable requirements files that live beside your code
- 🔗 **Hierarchical Structure**: Sections, child requirements, and file includes that merge cleanly
- 🧪 **Test Mapping**: Links requirements to tests by method, class, or namespace name (C# and C++)
- 🎯 **Source-Specific Matching**: `windows@MyTest` takes evidence only from matching result files
- 📊 **TRX and JUnit Results**: Reads test results from TRX and JUnit XML files
- 📤 **Markdown Reports**: Exports requirements reports, trace matrices, and justifications
- 🚦 **Enforcement Mode**: `--enforce` fails the build when any requirement lacks passing tests
- 🧩 **Orphan Detection**: `--root-tags` finds requirements not reachable from a root requirement
- 🔍 **Linting**: `--lint` reports every structural issue and broken reference in one pass
- 🏷️ **Tag Filtering**: `--filter` scopes reports and enforcement to tagged requirements
- 💡 **Built-in Help**: `reqstream help` teaches the tool with worked examples, search, and JSON
- ✅ **Self-Validation**: `--validate` shows the installed tool works and saves TRX or JUnit results
- 🖥️ **Multi-Platform Support**: Runs on Windows, Linux, and macOS with .NET 10 and 11
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]

## Installation

Install the tool globally using the .NET CLI (requires the [.NET SDK][dotnet-sdk] 10.0 or 11.0):

```bash
dotnet tool install -g DemaConsulting.ReqStream
```

## Getting Started

Write the requirements in a YAML file and link each one to the tests that prove it:

```yaml
sections:
  - title: Login
    requirements:
      - id: App-Login
        title: The app shall let a registered user sign in.
        tests:
          - Login_ValidUser_SignsIn
```

Then check the file, and trace it to the test results:

```bash
# Report every problem in the requirements files
reqstream --requirements requirements.yaml --lint

# Export the requirements and a trace matrix, and fail if any requirement lacks passing tests
reqstream --requirements requirements.yaml --tests "test-results/**/*.trx" \
  --report requirements.md --matrix trace-matrix.md --enforce

# Learn the rest from the tool: list the help topics, then read one
reqstream help
reqstream help getting-started
```

The exit code is `0` on success and non-zero on a lint error or an unsatisfied requirement, so the tool works as a CI
quality gate.

## Learn More

The [User Guide][link-guide] covers everything else, and `reqstream help <topic>` gives the same guidance at the
command line:

- [Installation][link-guide-install], including local tool installation and updates
- [Requirements file format][link-guide-format], [test name matching][link-guide-names], and
  [source-specific test matching][link-guide-source]
- [Command-line options][link-guide-options] and [built-in help][link-guide-help]
- [Linting requirements files][link-guide-lint]
- [Tag filtering][link-guide-tags]
- [Exporting reports, trace matrices, and justifications][link-guide-export]
- [Requirements enforcement][link-guide-enforce], [orphan detection][link-guide-orphans], and
  [CI/CD integration][link-guide-ci]
- [Self-validation and the validation report][link-guide-validation]
- [FAQ and troubleshooting][link-guide-faq]

## Self-Validation

Run the built-in validation tests, and optionally save the results as TRX (`.trx`) or JUnit (`.xml`). A passing run is
evidence that the installed tool processes requirements, traces tests, filters, enforces, detects orphans, and lints
correctly:

```bash
reqstream --validate
reqstream --validate --results results.trx
```

## Documentation

Each release on the [ReqStream releases page][link-releases] includes generated documentation:

- **Build Notes**: Release information and changes
- **User Guide**: Comprehensive usage documentation
- **Code Quality Report**: CodeQL and SonarCloud analysis results
- **Requirements**: Functional and non-functional requirements
- **Requirements Justifications**: Detailed requirement rationale
- **Trace Matrix**: Requirements to test traceability

## Contributing

Contributions are welcome! See the [Contributing Guidelines][contributing] for reporting bugs, suggesting features,
submitting pull requests, development setup, and coding standards.

Please note that this project is released with a [Contributor Code of Conduct][code-of-conduct]. By participating
in this project you agree to abide by its terms.

## License

This project is licensed under the MIT License — see the [LICENSE][license] file for details.

By contributing to this project, you agree that your contributions will be licensed under the MIT License.

## Support

- [Report a bug or request a feature][issues]
- [Ask a question or start a discussion][discussions]

## Acknowledgments

ReqStream is built with the help of these open-source projects:

- [.NET][dotnet] - Cross-platform framework by Microsoft
- [YamlDotNet][yamldotnet] - YAML parser for .NET
- [xUnit.net][xunit] - Testing framework
- [GitHub Actions][github-actions] - CI/CD automation
- [SonarCloud][sonarcloud] - Code quality and security analysis

## Security

For information about reporting security vulnerabilities, please see our [Security Policy][security].

[forks-shield]: https://img.shields.io/github/forks/demaconsulting/ReqStream?style=plastic
[forks-url]: https://github.com/demaconsulting/ReqStream/network/members
[stars-shield]: https://img.shields.io/github/stars/demaconsulting/ReqStream?style=plastic
[stars-url]: https://github.com/demaconsulting/ReqStream/stargazers
[contributors-shield]: https://img.shields.io/github/contributors/demaconsulting/ReqStream
[contributors-url]: https://github.com/demaconsulting/ReqStream/graphs/contributors
[license-shield]: https://img.shields.io/github/license/demaconsulting/ReqStream
[license-url]: https://github.com/demaconsulting/ReqStream/blob/main/LICENSE
[build-shield]: https://img.shields.io/github/actions/workflow/status/demaconsulting/ReqStream/build_on_push.yaml
[build-url]: https://github.com/demaconsulting/ReqStream/actions/workflows/build_on_push.yaml
[quality-gate-shield]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_ReqStream&metric=alert_status
[quality-gate-url]: https://sonarcloud.io/dashboard?id=demaconsulting_ReqStream
[security-shield]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_ReqStream&metric=security_rating
[security-url]: https://sonarcloud.io/dashboard?id=demaconsulting_ReqStream
[nuget-shield]: https://img.shields.io/nuget/v/DemaConsulting.ReqStream
[nuget-url]: https://www.nuget.org/packages/DemaConsulting.ReqStream
[license]: https://github.com/demaconsulting/ReqStream/blob/main/LICENSE
[contributing]: https://github.com/demaconsulting/ReqStream/blob/main/CONTRIBUTING.md
[code-of-conduct]: https://github.com/demaconsulting/ReqStream/blob/main/CODE_OF_CONDUCT.md
[security]: https://github.com/demaconsulting/ReqStream/blob/main/SECURITY.md
[dotnet-sdk]: https://dotnet.microsoft.com/download
[issues]: https://github.com/demaconsulting/ReqStream/issues
[discussions]: https://github.com/demaconsulting/ReqStream/discussions
[dotnet]: https://dotnet.microsoft.com/
[yamldotnet]: https://github.com/aaubry/YamlDotNet
[xunit]: https://xunit.net/
[github-actions]: https://github.com/features/actions
[sonarcloud]: https://sonarcloud.io
[hero]: https://raw.githubusercontent.com/demaconsulting/ReqStream/main/docs/images/hero.png
[workflow]: https://raw.githubusercontent.com/demaconsulting/ReqStream/main/docs/images/workflow.png
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
[link-releases]: https://github.com/demaconsulting/ReqStream/releases
[link-guide]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md
[link-guide-install]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#installation
[link-guide-format]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#requirements-file-format
[link-guide-names]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#test-name-matching
[link-guide-source]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#source-specific-test-matching
[link-guide-options]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#command-line-options
[link-guide-help]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#built-in-help
[link-guide-lint]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#linting-requirements-files
[link-guide-tags]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#tag-filtering
[link-guide-export]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#exporting
[link-guide-enforce]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#requirements-enforcement
[link-guide-orphans]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#orphan-detection
[link-guide-ci]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#cicd-integration
[link-guide-validation]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#running-validation
[link-guide-faq]: https://github.com/demaconsulting/ReqStream/blob/main/docs/user_guide/introduction.md#faq

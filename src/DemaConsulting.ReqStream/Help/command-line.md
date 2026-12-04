---
title: Command-line options
summary: Every option, and how a run is dispatched.
aliases:
  - options
  - flags
  - cli
tags:
  - reference
order: 10
see-also:
  - command-line/self-validation
  - enforcement
examples:
  - name: version
    kind: command
    language: shell
    description: Print the version and exit.
    content: '{{tool}} --version'
  - name: usage
    kind: command
    language: shell
    description: Print the short usage text. The topics are listed by the help command.
    content: '{{tool}} --help'
---
Every operation is an option. The only subcommand is `{{tool}} help`,
which takes topic names. Common runs:

```shell
{{tool}} --requirements requirements.yaml --lint --enforce
{{tool}} --requirements requirements.yaml --tests results.trx --enforce
{{tool}} --requirements requirements.yaml --report requirements-report.md
```

## Options

- --requirements GLOB    Requirements files to load. Repeatable.
- --tests GLOB           Test result files, TRX or JUnit. Repeatable.
- --lint                 Check the files only; write no reports.
- --report FILE          Write the requirements report.
- --justifications FILE  Write the justifications report.
- --matrix FILE          Write the trace matrix. Needs --tests.
- --matrix-titles        Add a title column to the matrix.
- --depth N              First heading level of all reports; default 1.
- --report-depth N, --justifications-depth N, --matrix-depth N
                         Heading level of one report; overrides --depth.
- --filter TAGS          Keep requirements with any listed tag.
- --root-tags TAGS       Add root tags for the orphan check.
- --enforce              Fail on unproven or orphaned requirements.
- --silent               Hide console output. Errors still exit 1.
- --log FILE             Also write the output to a file. A missing folder
                         is created.
- --validate             Run the self-test.
- --results FILE         With --validate, save results as TRX or JUnit.
- -v, --version          Print the version.
- -?, -h, --help         Print the usage text.

TAGS is a comma-separated list without spaces. --requirements, --tests,
--filter, and --root-tags add up when given more than once.

## Dispatch and errors

The first matching mode wins: --version, --help, --validate, --lint, then
normal processing. So --lint ignores --report, --tests, and --matrix.

An unknown argument, positional ones included, stops the run with
`Unsupported argument`, and an option without its value prints
`Error: ...`; both exit 1. One of the tool's own options in place of a value
counts as missing, so --log --silent is an error. These errors, and a log
file that cannot be opened, come before --silent and --log take effect, so
they are always printed and never logged. Later errors, such as lint errors
or a failed gate, follow --silent and --log; a report that cannot be
written is printed like an argument error. All of these exit 1.

## Globs

Put every pattern in double quotes so the tool expands it: `**` crosses
folders, `*` matches within a name. Relative patterns start at the current
folder. A --requirements pattern that matches no file is not an error: the
run prints `No requirements files specified.` and exits 0. A --tests pattern
that matches no file is skipped, but --matrix then fails.
`Reading N requirements file(s)` and `Processing N test result file(s)`
count matched files, not included requirements files.

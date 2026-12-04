---
title: Troubleshooting
summary: Find the fix for a failing or silent run.
aliases:
  - errors
  - faq
  - fix
tags:
  - troubleshooting
order: 11
see-also:
  - troubleshooting/requirements-errors
  - troubleshooting/test-errors
  - enforcement
examples:
  - name: no-files
    kind: command
    language: shell
    description: A --requirements pattern that matches nothing is not an error. The run prints one line and exits 0.
    content: '{{tool}} --requirements "nothing/*.yaml" --report report.md'
    expect: 'No requirements files specified.'
  - name: unknown-option
    kind: command
    language: shell
    description: An unknown option stops the run with an error and exit code 1.
    content: '{{tool}} --lint-all'
    exit: 1
    expect: "Unsupported argument '--lint-all'"
---
Find the message you see, then apply the fix below it.

- `No requirements files specified.` with exit code 0
  --requirements matched no file. Check the path, run from the right folder,
  and quote the glob.
- `Unsupported argument 'x'`
  An unknown or misspelled option, a stray value, or an unquoted glob that
  the shell expanded into several arguments. Quote the glob.
- `--report requires a filename argument`
  An option that takes a value was last, or its value is missing.
- `Error:` with a report path
  The report file or its folder cannot be written, for example because a
  file has the folder's name. A missing folder is created.
- `path(line,col): error: ...`
  A requirements file problem
  ([[troubleshooting/requirements-errors]]).
- `Only N of M requirements are satisfied with tests.`
  A test is missing, failed, or does not match
  ([[troubleshooting/test-errors]]).
- `Cannot enforce requirements without test results or root tags`
  --enforce had nothing to check. Add --tests or root tags
  ([[enforcement]]).
- `N of M requirements orphaned`
  Requirements that no root reaches ([[orphans]]).

## Other symptoms

A run does nothing visible: --lint is silent when the files are clean, and
--silent hides almost all output; read the exit code. Exit code 0 means
success and 1 means
any error. A --requirements pattern that matches nothing is not an error
either. A --tests pattern that matches nothing is skipped, except with
--matrix, which then fails with
`No test result files were provided or matched` and exits 1.

A report is empty: a --filter that matches no tag, or requirements without
tags, give an empty report ([[reports/filter]]).

Anything else: run the failing command with --log run.log to keep a copy,
and fix the first error first; later errors are often caused by it.

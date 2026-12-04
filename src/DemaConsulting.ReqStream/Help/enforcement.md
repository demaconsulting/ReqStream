---
title: Enforcement and exit codes
summary: Fail the build on untested or orphaned requirements.
aliases:
  - enforce
  - exit-codes
tags:
  - reference
  - ci
order: 9
see-also:
  - test-linking
  - orphans
  - troubleshooting/test-errors
examples:
  - name: requirements
    kind: source
    language: yaml
    save-as: requirements.yaml
    description: A system requirement proven through two children.
    content: |
      root-tags:
        - system
      sections:
        - title: Shop Requirements
          requirements:
            - id: Shop-System-Checkout
              title: The shop shall let a customer check out a basket.
              tags:
                - system
              children:
                - Shop-Cart-Total
                - Shop-Payment-Charge
            - id: Shop-Cart-Total
              title: The cart shall total the prices of its items.
              tests:
                - Cart_Total_SumsItems
            - id: Shop-Payment-Charge
              title: The payment service shall charge the total once.
              tests:
                - Payment_Charge_ChargesOnce
  - name: enforce-pass
    kind: command
    language: shell
    description: results-pass.xml is a result file in which both tests passed. Every requirement is proven and none is orphaned. Exits 0.
    content: '{{tool}} --requirements requirements.yaml --tests results-pass.xml --enforce'
  - name: enforce-fail
    kind: command
    language: shell
    description: results-fail.xml is a result file in which Payment_Charge_ChargesOnce failed, so the requirement is unsatisfied. Prints the ids and exits 1.
    content: '{{tool}} --requirements requirements.yaml --tests results-fail.xml --enforce'
    exit: 1
    expect: 'Error: Only 1 of 3 requirements are satisfied with tests.'
  - name: enforce-orphans
    kind: command
    language: shell
    description: Without --tests, root tags alone make --enforce check for orphans only. Exits 0.
    content: '{{tool}} --requirements requirements.yaml --enforce'
  - name: plain
    kind: source
    language: yaml
    save-as: plain.yaml
    description: A file with no root tags.
    content: |
      sections:
        - title: Shop Requirements
          requirements:
            - id: Shop-Cart-Total
              title: The cart shall total the prices of its items.
  - name: enforce-nothing
    kind: command
    language: shell
    description: No tests and no root tags give --enforce nothing to check. This is an error and exits 1.
    content: '{{tool}} --requirements plain.yaml --enforce'
    exit: 1
    expect: 'Cannot enforce requirements without test results or root tags'
  - name: ci-lint
    kind: command
    language: shell
    description: CI step 1, before the tests run. Lints the files and checks orphans. Prints nothing and exits 0.
    content: '{{tool}} --requirements requirements.yaml --lint --enforce'
  - name: ci-report
    kind: command
    language: shell
    description: CI step 2, after the tests ran. Writes all three reports, then enforces coverage. Exits 0.
    content: '{{tool}} --requirements requirements.yaml --tests results-pass.xml --report requirements-report.md --justifications justifications.md --matrix matrix.md --enforce'
---
--enforce turns a report run into a gate. It checks two things, each only
when it has something to check:

- Test coverage, when --tests matches files: every requirement, after
  --filter, must be satisfied. A requirement is satisfied when it and its
  children have tests and all of them ran and passed
  ([[test-linking]]).
- Orphans, when root tags are set: no requirement may be unreachable from a
  root ([[orphans]]).

With neither, the run fails with
`Cannot enforce requirements without test results or root tags`. Without
--tests, root tags alone make --enforce check for orphans only.

## CI recipe

Two commands, because --lint ignores the report options. Run the first
before the tests, as a fast check that needs no results, and the second
after the tests have written their result files:

```shell
{{tool}} --requirements requirements.yaml --lint --enforce
{{tool}} --requirements requirements.yaml --tests "test-results/**/*.trx" --report r.md --matrix m.md --enforce
```

The second command writes the reports first and then enforces, so a failed
gate still leaves the reports to publish and the matrix to read
([[reports/matrix]]). Missing output folders are created. With a local
tool, run `dotnet tool restore` first and start each command with
`dotnet {{tool}}`.

## Exit codes

- 0: The run succeeded. Lint warnings and a clean enforcement both exit 0.
- 1: Any error, such as a lint error, a failed enforcement, a bad option, an unreadable result file, or a missing
  include file.

A report that cannot be written prints `Error: ...` and exits 1. An
`Unexpected error` message ends with the runtime's own non-zero crash code
instead of 1, so treat any non-zero exit as a failure. `{{tool}} help` has
its own codes: 0 on success, 2 for a wrong help argument or an unknown
topic. For --validate see [[command-line/self-validation]].

## Where the unsatisfied ids go

A test-coverage failure prints
`Error: Only N of M requirements are satisfied with tests.`, then
`Unsatisfied requirements:` and one `  - <id>` line per unsatisfied
requirement, in file order. An orphan failure prints
`Error: N of M requirements orphaned` and its own id lines instead
([[orphans]]); when both fail, both are printed. These lines go to the error
stream and to --log; --silent hides them on the console. The matrix file
does not list the ids ([[reports/matrix]]).

With the sample file (full file:
[[#requirements]]),
a result file in which both tests passed gives exit 0, and one in which
Payment_Charge_ChargesOnce failed prints the ids and gives exit 1:

```shell
{{tool}} --requirements requirements.yaml --tests results-pass.xml --enforce
{{tool}} --requirements requirements.yaml --tests results-fail.xml --enforce
```

The result files are what your test run writes: `dotnet test --logger trx`
writes a .trx file, and any JUnit XML works too ([[test-results]]).

## What --enforce does not check

Tests that are in a result file but that no requirement lists are ignored:
no warning, no failure ([[test-linking]]). Missing justifications are not
checked either; see [[lint]] for what lint checks.

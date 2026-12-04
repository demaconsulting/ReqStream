---
title: Test result files
summary: Read TRX and JUnit result files with --tests globs.
aliases:
  - trx
  - junit
  - results
tags:
  - reference
order: 5
see-also:
  - test-linking
  - reports/matrix
  - troubleshooting/test-errors
examples:
  - name: requirements
    kind: source
    language: yaml
    save-as: requirements.yaml
    description: Requirements whose tests appear in the result files that the matrix command reads.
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
  - name: matrix
    kind: command
    language: shell
    description: Read every TRX and every XML file below test-results, write the matrix, and enforce coverage. The folder holds the TRX file of a Windows run and the JUnit file of a Linux run, in which both linked tests passed and a failing test is linked by no requirement. Exits 0.
    content: '{{tool}} --requirements requirements.yaml --tests "test-results/**/*.trx" --tests "test-results/**/*.xml" --matrix matrix.md --enforce'
---
--tests GLOB names the result files that your test runs write. ReqStream
detects the format of each file from its content, whatever the extension, so
TRX and JUnit files can be mixed. Quote the pattern:

```shell
{{tool}} --requirements requirements.yaml --tests "results/**/*.trx" --enforce
```

Repeat --tests once per pattern, or use one pattern that matches several
files (TRX and JUnit in one run:
[[#matrix]]).

## Formats

- TRX is what `dotnet test --logger trx` or `--report-trx` writes. A test is
  a `UnitTestResult`, and its name comes from its `TestMethod`: the
  `className` and the `name`, joined as for JUnit below. The `testName` and
  display name are not used. Managed runners write the method name only as
  the `name`, so Cart_Total_SumsItems and
  Shop.Tests.CartTests.Cart_Total_SumsItems both match. Native C++
  (CppUnitTest) writes the full `MyNs::MyClass::MyMethod` as the `name`,
  which a link may spell in full or shorten to `MyClass::MyMethod` or
  `MyMethod` ([[test-linking]]).
- JUnit XML is written by many test runners. A test is a `testcase`, and
  `failure` or `error` marks it failed. Its `classname` and `name` are joined
  into one qualified name. Leading parts of the `name` that repeat the end of
  the `classname` count once: `classname` Shop.CartTests with `name`
  CartTests.Total is Shop.CartTests.Total.

## Patterns and quoting

Always put the pattern in double quotes, so the tool expands it and the same
command works in every shell: `--tests "test-results/**/*.trx"`. `**`
matches any folders, `*` matches any characters in a file name, and a
pattern can be absolute. A pattern is relative to the current folder.

PowerShell passes an unquoted `test-results/*.xml` to the tool, which
expands it, so that works there. bash, zsh, and sh expand it into several
arguments first, and the run fails with `Unsupported argument`. Quote globs
in scripts and CI files. A pattern such as `"results/**/*.*"` also matches
files that are not results, and one such file stops the run with
`Failed to parse test result file`.

## Facts to know

- Only tests that ran count. A skipped or not-run test is ignored, so a
  requirement that depends on it is unsatisfied.
- Tests that no requirement lists are ignored, passed, failed or skipped:
  they never change the matrix or the exit code, and nothing lists them
  ([[test-linking]]). The JUnit file of the sample run holds such a failing
  test, and the run still exits 0.
- Results with one method name from different classes are combined when a
  link names the method alone, and kept apart when a link names the class
  ([[test-linking]]).
- The name of the result file, without its extension, is what a source
  filter such as `windows@` matches ([[test-linking/source-filters]]).
- A file that is not a valid TRX or JUnit file stops the run with
  `Failed to parse test result file`.
- --matrix needs a matching file; with none it reports an error
  ([[troubleshooting/test-errors]]).
- --enforce checks coverage against the matching files and, when root tags
  are set, also checks orphans without any --tests ([[enforcement]]). With
  neither matching files nor root tags it fails, because it has nothing to
  check.

The trace matrix is described in [[reports/matrix]].

---
title: Link tests to requirements
summary: Name the tests that prove each requirement.
aliases:
  - link
  - tests-field
  - tests
tags:
  - reference
order: 4
see-also:
  - test-results
  - enforcement
  - troubleshooting/test-errors
examples:
  - name: requirements
    kind: source
    language: yaml
    save-as: requirements.yaml
    description: One requirement lists its tests inline; another gets its tests from a mappings entry.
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
      mappings:
        - id: Shop-Payment-Charge
          tests:
            - Shop.Tests.PaymentTests.Payment_Charge_ChargesOnce
  - name: matrix
    kind: command
    language: shell
    description: Link the tests, write the trace matrix, and fail if any requirement is not proven. results.xml is a result file of your test run (for example dotnet test --logger trx) that records both tests as passed. Exits 0 here.
    content: '{{tool}} --requirements requirements.yaml --tests results.xml --matrix matrix.md --enforce'
---
A requirement is proven by tests. List their names in one of two places ([[#requirements]]):

- `tests:` inside the requirement.
- `mappings:` at the top of any loaded file, with an `id` and `tests`, for tests maintained apart from
  the requirements. A mapping whose `id` is not a loaded requirement fails with `Mapping references unknown
  requirement id`.

**What a test name is.** A link matches when its parts equal the **last** parts of a result's qualified name, built from
the class and name that the test run records ([[test-results]]). `.` and `::` are the same, so they can be mixed.
[[#requirements]] links `Cart_Total_SumsItems` by method and `Shop.Tests.PaymentTests.Payment_Charge_ChargesOnce` by
namespace, class and method:

| Form | C# example | C++ example |
| :--- | :--- | :--- |
| `Method` | `Cart_Total_SumsItems` | `MyMethod` |
| `Class.Method` | `CartTests.Cart_Total_SumsItems` | `MyClass::MyMethod` |
| `Namespace.Class.Method` | `Shop.Tests.CartTests.Cart_Total_SumsItems` | `MyNs::MyClass::MyMethod` |

Native C++ (CppUnitTest) records `Ns::Class::Method`; copy it or a shorter ending. Rules:

- Whole parts only, case-sensitive: `CartTests.Method` does not match `MyCartTests.Method`.
- A link that matches several classes or files aggregates all of them, and all must pass. Qualify a link when two
  classes share a method name.
- Arguments (`Name(1,"a.b")`, pytest `name[a.b]`) belong to the last part and are never split; link them as recorded.
- The source filter ends at the **first** `@`; a link with `@` in its arguments needs an explicit `source@`.

For one platform only, prefix a source filter such as `windows@` ([[test-linking/source-filters]]).

**How a requirement is proven.** A requirement counts as satisfied when it has at least one test, counting the tests of
every requirement below it through `children`, and every one of those tests ran and passed. A test that is listed but
missing from the results, or skipped, counts as not executed and fails the requirement. A test name that appears in
several result files is aggregated; all its runs must pass.

**Tests that no requirement lists are ignored.** Every result file is read, but only the names a requirement lists are
looked up. An unlinked test, passed, failed or skipped, never changes the exit code and gets no warning. To audit,
compare the test names in the result files with the Testing table of the matrix ([[reports/matrix]]).

[[#matrix]] shows the whole flow. The ids of unsatisfied requirements are printed only by `--enforce`
([[enforcement]]).

---
title: Filter by tag
summary: Limit reports and enforcement to requirements with certain tags.
aliases:
  - tags
  - tag-filter
tags:
  - reference
see-also:
  - requirements-file/requirement
  - enforcement
examples:
  - name: requirements
    kind: source
    language: yaml
    save-as: requirements.yaml
    description: Requirements with different tags. Only the payment requirement is tagged security.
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
              tags:
                - performance
              tests:
                - Cart_Total_SumsItems
            - id: Shop-Payment-Charge
              title: The payment service shall charge the total once.
              tags:
                - security
              tests:
                - Payment_Charge_ChargesOnce
  - name: report
    kind: command
    language: shell
    description: Report only the requirements tagged security.
    content: '{{tool}} --requirements requirements.yaml --filter security --report security-report.md'
  - name: filter-either
    kind: command
    language: shell
    description: A comma-separated list matches any of its tags.
    content: '{{tool}} --requirements requirements.yaml --filter security,performance --report report.md'
  - name: enforce-filtered
    kind: command
    language: shell
    description: Enforce only the security requirements. results.xml is a result file of your test run that records only Payment_Charge_ChargesOnce, as passed, so they are all proven and this exits 0.
    content: '{{tool}} --requirements requirements.yaml --tests results.xml --filter security --enforce'
  - name: enforce-all
    kind: command
    language: shell
    description: Without the filter the cart requirement has no passing test, so this exits 1.
    content: '{{tool}} --requirements requirements.yaml --tests results.xml --enforce'
    exit: 1
    expect: 'Error: Only 1 of 3 requirements are satisfied with tests.'
---
--filter TAGS keeps the requirements that carry any of the comma-separated
tags. Repeat the option to add more tags:

```shell
{{tool}} --requirements requirements.yaml --filter security --report security-report.md
{{tool}} --requirements requirements.yaml --filter security,performance --report report.md
```

Tags are matched exactly, and a requirement with no tags is dropped whenever
a filter is active. The filter applies to all three reports (--report,
--justifications, --matrix) and to the coverage count of --enforce. A
section whose requirements are all filtered out is left out of the report. A
filter that matches nothing is not an error: the reports are empty and
coverage has nothing to check. When root tags are set, the orphan check
still covers every requirement, so --enforce can still fail on an orphan.

## What the filter does not change

- Proof through children. A kept requirement is still proven or not by its
  own tests and those of its children, filtered or not.
- Orphan checks. They always run on the whole graph, so --enforce can fail
  on an orphan that the filter hides ([[orphans]]).

## One concern at a time

Filtering is how a pipeline checks one concern at a time. In the sample only
the payment requirement is tagged `security` (full file:
[[#requirements]]).
With a results.xml that records only Payment_Charge_ChargesOnce, as passed,
the first command exits 0. The second enforces everything and exits 1 with
`Error: Only 1 of 3 requirements are satisfied with tests.`, because the
cart requirement has no passing test in that result file.

```shell
{{tool}} --requirements requirements.yaml --tests results.xml --filter security --enforce
{{tool}} --requirements requirements.yaml --tests results.xml --enforce
```

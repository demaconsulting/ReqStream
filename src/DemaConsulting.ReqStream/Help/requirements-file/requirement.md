---
title: Requirement fields
summary: The fields of one requirement and which are required.
aliases:
  - fields
tags:
  - reference
see-also:
  - requirements-file/ids
  - test-linking
  - reports/justifications
examples:
  - name: full
    kind: source
    language: yaml
    save-as: requirement.yaml
    description: One requirement that uses every field.
    content: |
      root-tags:
        - system
      sections:
        - title: Shop Requirements
          requirements:
            - id: Shop-System-Checkout
              title: The shop shall let a customer check out a basket.
              justification: |
                Checkout is the purpose of the shop.
                Regulators ask for proof that it works.
              tags:
                - system
                - critical
              children:
                - Shop-Cart-Total
            - id: Shop-Cart-Total
              title: The cart shall total the prices of its items.
              justification: A customer must see what they will pay.
              tests:
                - Cart_Total_SumsItems
  - name: lint
    kind: command
    language: shell
    description: Check the fields. An unknown field name fails with an unknown-field error.
    content: '{{tool}} --requirements requirement.yaml --lint'
---
A requirement has two required fields, one recommended field, and three
optional ones (full file with every field:
[[#full]]):

- id             Required. Unique across every loaded file and used as
                 written in all reports.
- title          Required. One sentence, usually "The X shall Y." Neither
                 id nor title may be blank.
- justification  Recommended. Why the requirement exists. Give every
                 requirement one: it feeds the --justifications report that
                 reviewers read ([[reports/justifications]]). Lint does not
                 require it. Write several lines as a YAML literal block.
- tags           Free-form words for --filter ([[reports/filter]]) and for
                 root tags ([[orphans]]).
- children       Ids of the lower-level requirements that decompose this
                 one. They must exist and must not loop.
- tests          Names of the tests that prove it ([[test-linking]]).

## Rules that trip people up

- A field name that is not in the list is an error, for example
  `Unknown field 'priority' in requirement`.
- `children` point down, from the broad requirement to the narrow one, never
  back up.
- A requirement counts as proven when it, or any requirement below it
  through `children`, has tests and they all pass ([[enforcement]]). A
  parent needs no tests of its own when its children have them.
- Quote an `id` or `title` that contains a colon followed by a space, or
  that starts with a character such as `*`.

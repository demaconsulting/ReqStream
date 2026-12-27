---
title: Requirements file errors
summary: Lint messages and how to fix each one.
aliases:
  - yaml-errors
tags:
  - troubleshooting
see-also:
  - lint
  - requirements-file
examples:
  - name: broken
    kind: source
    language: yaml
    save-as: broken.yaml
    description: A file with an unknown field, a duplicate id, an unknown child, and a missing title.
    content: |
      sections:
        - title: Shop Requirements
          requirements:
            - id: Shop-Cart-Total
              title: The cart shall total the prices of its items.
              children:
                - Shop-Cart-Missing
            - id: Shop-Cart-Total
              title: The cart shall round totals.
            - id: Shop-Cart-Owner
              priority: high
  - name: lint-broken
    kind: command
    language: shell
    description: Lint prints every problem with its line and column, and exits 1.
    content: '{{tool}} --requirements broken.yaml --lint'
    exit: 1
    expect: "Duplicate requirement ID 'Shop-Cart-Total'"
  - name: loop-a
    kind: source
    language: yaml
    save-as: loop-a.yaml
    description: A file that includes loop-b.yaml.
    content: |
      includes:
        - loop-b.yaml
  - name: loop-b
    kind: source
    language: yaml
    save-as: loop-b.yaml
    description: A file that includes loop-a.yaml, which closes the loop.
    content: |
      includes:
        - loop-a.yaml
  - name: lint-loop
    kind: command
    language: shell
    description: The circular include is reported once, and the exit code is 1.
    content: '{{tool}} --requirements loop-a.yaml --lint'
    exit: 1
    expect: 'Circular include detected'
---
Lint prints each problem as `path(line,column): error: message` and exits 1.
Fix the first one first, then lint again:

```shell
{{tool}} --requirements broken.yaml --lint
```

The sample file has four problems at once (full file:
[[#broken]]).

## Messages

- `Unknown field 'x' in requirement` (or in section, in mapping): A key the tool does not know, often a typo. Allowed
  requirement keys: `id`, `title`, `justification`, `tests`, `children`, `tags`.
- `Unknown field 'x'` at the top of a file: Only `sections`, `mappings`, `includes`, and `root-tags` are allowed. A
  YAML file that is not a requirements file probably matched your glob.
- `requirement missing required field 'title'`: Add a `title`. The same holds for a missing `id` and for a section
  `title`.
- `Duplicate requirement ID 'x' (first seen at ...)`: Ids are unique across all files. Rename one or delete the copy.
- `Requirement 'a' references unknown child 'b'`: A `children` entry is not an existing id. Fix the typo.
- `Circular requirement reference detected: a -> b -> a`: `children` point back up. Remove the upward link.
- `Circular include detected`: Two files include each other (example:
  [[#lint-loop]]).
- `File not found`: An `includes` path does not exist. Paths are relative to the including
  file.
- `Invalid 'includes' path`: The path leaves the folder of the including file, for example ../x.yaml.
- `Mapping references unknown requirement id 'x'`: A `mappings` entry names an id that is not loaded.
- `Malformed YAML: ...`: A YAML syntax error at the given line and column. Check indentation, and
  quote text that contains a colon and a space. The same message reports a key repeated in one mapping, an alias
  with no anchor before it, a control character, a document nested deeper than 64 levels, and aliases that expand to
  more than 100,000 nodes.
- `Document root must be a mapping`: The file is a list or a single value. Start with `sections:`.
- `Field 'x' must be a sequence`: The value is not a list. Write each entry on its own line with a dash.

A requirement that has no `id` or no `title` is not loaded, so other errors
that depend on it can appear after you fix it.

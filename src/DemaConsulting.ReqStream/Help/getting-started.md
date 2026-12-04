---
title: Getting started
summary: Install the tool, write a first requirements file, lint it, and report.
aliases:
  - start
  - quickstart
  - examples
tags:
  - tutorial
order: 1
see-also:
  - requirements-file
  - test-linking
  - enforcement
examples:
  - name: install-local
    kind: snippet
    language: shell
    save-as: install-local.sh
    description: Add the tool to the tool manifest of a repository.
    content: |
      dotnet new tool-manifest
      dotnet tool install --local DemaConsulting.ReqStream
  - name: run-in-ci
    kind: snippet
    language: shell
    save-as: run-in-ci.sh
    description: Restore the manifest tools in CI, then run the tool.
    content: |
      dotnet tool restore
      dotnet {{tool}} --version
  - name: requirements
    kind: source
    language: yaml
    save-as: requirements.yaml
    description: A small requirements file with one system requirement and one tested requirement.
    content: |
      root-tags:
        - system
      sections:
        - title: Shop Requirements
          requirements:
            - id: Shop-System-Checkout
              title: The shop shall let a customer check out a basket.
              justification: Checkout is the purpose of the shop.
              tags:
                - system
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
    description: Check the file. Prints nothing and exits 0 when it is clean.
    content: '{{tool}} --requirements requirements.yaml --lint'
  - name: report
    kind: command
    language: shell
    description: Write the requirements as a Markdown table per section.
    content: '{{tool}} --requirements requirements.yaml --report requirements-report.md'
  - name: justifications
    kind: command
    language: shell
    description: Write the reason each requirement exists.
    content: '{{tool}} --requirements requirements.yaml --justifications justifications.md'
---
{{tool}} reads requirements from YAML files, links them to the tests that
prove them, and writes Markdown reports. It reads only your files and writes
only the report files you name.

1. Install it in your repository as a local tool (needs the .NET 10 SDK or
   later). A local tool runs as `dotnet {{tool}}`, as in every command below:

   ```shell
   dotnet new tool-manifest
   dotnet tool install --local DemaConsulting.ReqStream
   ```

2. Write a requirements file named requirements.yaml (full file:
   [[#requirements]]).
   Each requirement needs an `id` and a `title`, and should have a
   `justification` that says why it exists. Every field is in
   [[requirements-file]].

3. Lint it. A clean file prints nothing and exits 0; an error prints a line
   such as `path(line,column): error: message` and exits 1 (more in
   [[lint]]):

   ```shell
   dotnet {{tool}} --requirements requirements.yaml --lint
   ```

4. Write the requirements report and the reasons each one exists (more in
   [[reports]]):

   ```shell
   dotnet {{tool}} --requirements requirements.yaml --report requirements-report.md
   dotnet {{tool}} --requirements requirements.yaml --justifications justifications.md
   ```

5. Prove the requirements. Name the tests in each requirement
   ([[test-linking]]),
   point --tests at the result files ([[test-results]]),
   and add --enforce in CI ([[enforcement]]).

The other topics write commands as `{{tool}} ...`, the global form; with a
local tool, start them with `dotnet {{tool}}`. A --requirements pattern that
matches no file is not an error: the tool prints
`No requirements files specified.` and exits 0, so check the path when a run
does nothing.

## Install details

Skip `dotnet new tool-manifest` when .config/dotnet-tools.json already
exists, and commit that file. In CI, set up .NET 10 first when the runner
has an older one (for example actions/setup-dotnet with
`dotnet-version: 10.x`), then restore the tools and run them with the
`dotnet` prefix:

```shell
dotnet tool restore
dotnet {{tool}} --version
```

For one machine, install it globally with
`dotnet tool install -g DemaConsulting.ReqStream` and run it as {{tool}},
without the `dotnet` prefix. A global {{tool}} and a local one can be
different versions.
This help describes {{tool}} {{version}}.

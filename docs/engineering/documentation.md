# Documentation ownership

Date: 2026-12-22

The public repository must explain its current behavior and accepted decisions without requiring access to a private archive. Give each current fact one owner. Other documents can briefly describe the fact for their reader and link to its owner; they must not become a second place to maintain the rule.

| Question | Current owner |
| --- | --- |
| What is the product, and when is it done? | [Vision](../VISION.md); only the maintainer changes it |
| How do contributors change code, select assertions and review a diff? | [Coding style](coding-style.md), [testing style](testing-style.md), [workflow](workflow.md) and [slop review](slop-review.md) |
| What does the core session do, and how is a service mapped? | [Client runtime](../architecture/client-runtime.md) |
| How does application configuration choose a LocalStack or ordinary AWS client? | [Extensions and composition](../architecture/extensions-and-composition.md) |
| How does each client's endpoint, signing and region behave, and what changed from 3.0? | [Endpoint behavior reference](../reference/endpoint-behavior.md), indexing [ADR 0005](../adr/0005-endpoint-precedence-and-signing-region.md) |
| What is shipped, on which frameworks, and what is the Native AOT boundary? | [Platform and packaging](../architecture/platform-and-packaging.md) |
| Which words distinguish the library, emulator, service identity, and client? | [Root glossary](../../GLOSSARY.md) |
| What checks and safety constraints apply to builds and tests? | [Quality gates](quality-gates.md); actual commands in the [build tasks](../../build/LocalStack.Build/CakeTasks/) and [workflows](../../.github/workflows/) |
| How does a maintainer refresh dependencies, mappings, images, releases, and consumers? | [Maintenance playbook](maintenance-playbook.md) |
| What happens when a current document conflicts with source or another rule? | [Deviation protocol](deviation-protocol.md) |
| Why is a hard-to-reverse, surprising trade-off the current accepted choice? | [Decision records](../adr/README.md) |
| How does a consumer install and configure the packages? | [Root README](../../README.md), also copied into both NuGet packages |
| What changed in a release? | [Changelog](../../CHANGELOG.md) |
| Which releases receive security patches, and how are vulnerabilities reported? | [Security policy](../../.github/SECURITY.md) |
| How does a contributor submit a change? | [Contribution guide](../../.github/CONTRIBUTING.md) and GitHub forms |
| Which package, SDK, framework, and CI values apply now? | `Directory.Build.props`, `Directory.Packages.props`, `global.json`, each `.csproj`, `BannedSymbols.txt`, and the relevant workflow—not a copied prose value |

## Lifecycles

- **Current architecture and engineering** describe the checked-in behavior. They change when the behavior changes. A `Date:` on these living documents is the latest substantive update, not a claim that the source was verified today by a live test.
- **ADRs** are evergreen descriptions of current accepted decisions and their rationale. When a decision changes, rewrite its existing ADR in place; Git retains the history. The [ADR guide](../adr/README.md) owns the format and eligibility rules, including the one exception for an accepted decision whose implementation has not shipped.
- **Release history** belongs to `CHANGELOG.md`. An announced future release or a tag is not a test result or proof of a package feed upload.
- **Research, temporary plans, handoffs, and ledgers** are dated evidence, not current policy. An organization-wide private archive now retains individually reviewed historical copies; its access and retention rules live there, while this public repository remains complete without it. Locally ignored `artifacts/` files remain local unless individually admitted and are not a canonical source. Classify and validate each one before considering transfer; never treat a title such as “APPROVED” as acceptance without the corresponding decision event.
- **Open work** lives in the [organization roadmap](https://github.com/localstack-dotnet/.github/blob/main/ROADMAP.md), not in this repository. GitHub issues and the relevant source are leads; do not create a roadmap by copying checkboxes from an ignored plan.

Write short, plain sentences that describe the current state, not its history. Keep a table cell to a phrase; a paragraph belongs below the table. Documents may cite code, but code never cites a document: comments and XML docs explain the current state on their own, without a plan, task code, or document path. Two exceptions: code and tests may name a row of the [endpoint behavior reference](../reference/endpoint-behavior.md), and `expected-differences.json` names the task a row waits for.

Useful information survives a documentation move: verify each unique claim, put it under its correct owner or retain it as dated evidence outside the ADR, then replace old current-text copies with short pointers. Shortening alone is not a reason to discard rationale. Public ADRs state the current decision and reason in full without depending on private evidence. `AGENTS.md` routes agents to the relevant public owner rather than repeating its contents.

## Companion repositories

Documentation is part of the change, not follow-up work. The client's documentation spans three repositories, and a change keeps each of them current:

- **This repository** holds current canon and consumer documentation, complete for a reader without access to the private archive.
- **`localstack-dotnet/localstack-internal`** (private) holds individually reviewed dated evidence under `products/localstack-dotnet-client/`. New research, plans, and handoffs that are worth keeping go there under its ingestion policy, in the same working session as the change they support; archived text is never current policy or approval.
- **`localstack-dotnet/.github`** holds the [organization roadmap](https://github.com/localstack-dotnet/.github/blob/main/ROADMAP.md). When work starts, lands, or is deferred, update it in a companion pull request.

Cite private evidence from public canon by date and title, never by a private path.

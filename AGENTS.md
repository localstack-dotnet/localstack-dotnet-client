# LocalStack .NET Client — agent guide

**Existing AWS SDK for .NET code runs against LocalStack, Floci or real AWS by changing only configuration.** [The vision](docs/VISION.md) owns this sentence. Every design, plan, and brief starts from it.

This public repository owns its current behavior, terminology, and accepted decisions. Read the document for the task; avoid loading historical plans or a full tool inventory for every change.

## Always

- Check Git status before editing. Preserve changes and deletions you did not make.
- Build nothing that nobody asked for. An example in a request points at a goal; it is not the scope.
- Before asking the maintainer, look in the code, the pinned AWS SDK source, and the accepted decisions. Ask once, in plain words, with the options and your recommendation.
- A test protects product behavior or a failure that happened. If nobody can name the defect that would go unnoticed without it, do not write it ([testing style](docs/engineering/testing-style.md#a-test-protects-the-product)).
- The maintainer decides each new suppression, and any change to `docs/VISION.md`.
- Tests that shipped in a published release stay; they are many years of the maintainer's work, and only the maintainer decides about one. [Gardening](docs/engineering/slop-review.md#gardening) works only on tests added since then, and needs no question to the maintainer.
- Every review also answers "what can be deleted?" for the code, tests, prose, and configuration in the diff.
- Write "the AWS SDK, LocalStack, or Floci cannot do this" only after you checked the pinned source, the configuration, and a real run. Until then, say where you looked.
- Fix a problem you find inside your change. Record only what you truly leave open.
- Use the checked-in source, projects, workflows, and their pinned versions for implementation facts. Treat locally ignored `artifacts/` files and unmerged branches as dated leads, not current policy.
- Keep the [root README](README.md) and the two tracked package README copies consistent; both packages include that text. Check the actual package feed before claiming a declared version is published.
- Preserve intentional Extensions consumer minimums during routine dependency refreshes; follow the [maintenance policy](docs/engineering/maintenance-playbook.md#1-refresh-dependencies-deliberately) and [platform contract](docs/architecture/platform-and-packaging.md) for their ownership and evidence.
- After code, project or test changes, run the [completion gate](docs/engineering/quality-gates.md#completion-gate).
- Before running Cake packaging tasks, read [quality gates](docs/engineering/quality-gates.md): Extensions package preparation edits a tracked project file.
- Docs are first-class: a change is not complete until its documentation is. In the same change, update the owner of every fact it alters, here or in a [companion repository](docs/engineering/documentation.md#companion-repositories): dated research, plans, and handoffs go to the private `localstack-dotnet/localstack-internal` archive under `products/localstack-dotnet-client/`, and open work to the [organization roadmap](https://github.com/localstack-dotnet/.github/blob/main/ROADMAP.md) in `localstack-dotnet/.github`. Public canon stays complete without the archive.
- If sources conflict, follow the [deviation protocol](docs/engineering/deviation-protocol.md). Make a public support claim only as far as the evidence reaches, and say what you did not verify.

## Task routing

| Task | Read first |
| --- | --- |
| What to build next, whether something belongs here, or any design, plan, or brief | [Vision](docs/VISION.md) |
| Writing or reviewing a change | [Coding style](docs/engineering/coding-style.md), [testing style](docs/engineering/testing-style.md), [workflow](docs/engineering/workflow.md), and [slop review](docs/engineering/slop-review.md) |
| Core session, AWS client creation, endpoint catalog, or service-support wording | [Client runtime](docs/architecture/client-runtime.md) and [glossary](GLOSSARY.md) |
| `AddLocalStack`, DI, AWS-mode factory, or Extensions | [Extensions and composition](docs/architecture/extensions-and-composition.md) |
| Target frameworks, package versions, packaging, or Native AOT claims | [Platform and packaging](docs/architecture/platform-and-packaging.md); verify values in the linked project/configuration files |
| Tests, build scripts, Docker, CI, or release-task safety | [Quality gates](docs/engineering/quality-gates.md) and the relevant task/workflow source |
| Routine maintenance, catalog refreshes, image selection, or consumer dogfooding | [Maintenance playbook](docs/engineering/maintenance-playbook.md) |
| Document placement, dates, relays, or historical evidence | [Documentation ownership](docs/engineering/documentation.md) |
| Open work, priorities, or proposals | [Organization roadmap](https://github.com/localstack-dotnet/.github/blob/main/ROADMAP.md) |
| An accepted, hard-to-reverse design choice | [ADR eligibility and records](docs/adr/README.md) |
| Consumer setup and package installation | [README](README.md) |
| Contributions and PRs | [Contribution guide](.github/CONTRIBUTING.md) |
| Release changes | [Changelog](CHANGELOG.md) |
| Security disclosure or support window | [Security policy](.github/SECURITY.md) |

The [platform boundary](docs/architecture/platform-and-packaging.md#native-aot-and-trimming) documents Native AOT support, qualified by the [Native AOT test lane](docs/engineering/quality-gates.md).

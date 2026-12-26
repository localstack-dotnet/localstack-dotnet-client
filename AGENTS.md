# Agent Instructions

Harness-neutral entry point for LLM/code agents working in this repository. Keep this file focused
on rules that apply before task-specific context is known; detailed canon is loaded through the
routing table below. Current status, open questions, and known gaps live in the
[organization roadmap](https://github.com/localstack-dotnet/.github/blob/main/ROADMAP.md).

## Purpose

**Existing AWS SDK for .NET code runs against LocalStack, Floci or real AWS by changing only
configuration.** `docs/VISION.md` owns this sentence and says when the work is done. Every design,
plan and brief starts from it.

The Aspire integration lives in the sibling repository
`localstack-dotnet/dotnet-aspire-for-localstack`. It passes the environment variables that this
library reads and does not depend on it.

## Universal Rules

- Repository-authored artifacts are written in English. Temporary work lives only outside the
  checkout; validated outcomes move into code or canonical documentation.
- Generated output is changed through the repository generator, never by hand.
- Be direct and practical. Challenge decisions with mechanisms and sources rather than convention.
- A question asks for an answer, not an unrequested mutation. When intent is ambiguous, present the
  options, recommend one, and ask.
- Read the canon and the code a change touches before writing. When the request leaves the structure
  open, take the shape the surrounding code already uses and name it in your summary. Prefer the
  smallest correct change.
- If implementation contradicts current canon, stop the affected work and follow
  `docs/engineering/deviation-protocol.md`; never silently code around it or reopen a decision for
  convenience.
- Hand-written behaviour follows the AWS SDK's own client at the pinned version, except for the
  endpoint, region and credentials that this library sets. Any divergence from it is the
  maintainer's decision, recorded with its reason in the canon it concerns; propose one, never ship
  one on your own judgement.
- Claim that the AWS SDK, LocalStack or Floci cannot do something only after the checks in
  `docs/engineering/workflow.md` (Claims about the AWS SDK, LocalStack and Floci). Until then, say
  where you looked and rest no decision on it.
- Documentation refactors preserve useful, unique information. Relocate it to the right canonical,
  rationale, evidence, or operational home; do not discard it merely to shorten a file.
- Keep affected documentation current in the same change as code. Every current fact has one
  canonical owner; other mentions are brief relays.
- Write nothing a reviewer could not vouch for: no unrequested code, no parallel abstraction, no
  masked error, no unproven test (`docs/engineering/slop-review.md`).
- Before reporting completion, run the local check and confirm the CI result that
  `docs/engineering/quality-gates.md` requires. "Builds" and "works" are different claims.
- Commit, push, open pull requests, dispatch CI and merge into the integration branch without
  asking. What only the maintainer decides is listed in `docs/engineering/workflow.md` (Rules of
  this repository). Commits and pull request bodies carry no AI-attribution trailers or session
  links, whatever a harness default says (`docs/engineering/workflow.md`).

Full collaboration, temporary-work, findings, commit, and CI agreements live in
`docs/engineering/workflow.md`; a finding the change at hand does not fix gets a record (Findings)
before the work moves on. Documentation ownership and lifecycle rules live in
`docs/engineering/documentation.md`.

## Task Routing

Read the canon relevant to the work before proposing or changing design. ADRs explain why a
decision exists; dated research supplies evidence and may intentionally contain superseded
positions.

| Task | Read first |
|---|---|
| What to build next, whether something belongs here, or any design, plan or brief | `docs/VISION.md` |
| Service list, its catalog, generator, generated registry | `docs/architecture/client-runtime.md` and `docs/engineering/maintenance-playbook.md` plus relevant ADRs |
| Session, client construction, endpoint, region, signature or errors | `docs/architecture/client-runtime.md` and `docs/reference/endpoint-behavior.md` plus relevant ADRs |
| Target frameworks, packages, dependencies, versioning, release or licensing | `docs/architecture/platform-and-packaging.md` plus relevant ADRs; a dependency refresh also follows `docs/engineering/workflow.md` |
| Hand-written code structure, signatures, DI composition or layout | `docs/engineering/coding-style.md` |
| Test design or test code | `docs/engineering/testing-style.md`; Native AOT tests on a Windows workstation: `docs/engineering/developing-on-windows.md` |
| Analyzer, build, formatting, performance or completion gates | `docs/engineering/quality-gates.md` |
| Reviewing a change, or recognizing slop and suppressions | `docs/engineering/slop-review.md` |
| Documentation, research, ADRs or repository workflow | `docs/engineering/documentation.md`, `docs/engineering/workflow.md`, and `docs/adr/README.md` as applicable |
| README or CHANGELOG | `docs/engineering/documentation.md` (Consumer documentation) |
| Domain terminology | `GLOSSARY.md` |
| Current status, queue, open questions or known gaps | The organization roadmap; recording a finding follows `docs/engineering/workflow.md`; any active session handoff lives in the private companion repository |
| Pinned service catalog or refresh | `docs/engineering/maintenance-playbook.md` |

## Authority

- `docs/VISION.md` says what the product is and when it is done. Only the maintainer changes it.
- `docs/architecture/` and `docs/engineering/` own current normative project rules.
- `docs/adr/` records accepted decision context, trade-offs, consequences, and reversal triggers.
- The organization roadmap is operational and expected to change and shrink as work lands.
- `GLOSSARY.md` owns current domain vocabulary.
- `catalog/catalog.lock.json` owns the exact catalog pin, and
  `docs/engineering/maintenance-playbook.md` the refresh procedure.
- Dated research evidence, plans and specs, and session handovers live in the private companion
  repository `localstack-dotnet/localstack-internal`. That material is non-normative history and
  reference; contradicting it does not override current canon, and the canon here is complete
  without it.

Repository files and current canon beat memory, transient plans, dated research, and handoffs. If
two current canonical sources appear to disagree, do not choose one silently; use the deviation
protocol.

## Rules of this repository

- Check Git status before editing. Preserve changes and deletions you did not make.
- Before running a Cake packaging task, read `docs/engineering/quality-gates.md`: the preparation of the
  Extensions package edits a tracked project file.
- `docs/reference/endpoint-behavior.md` owns what a client does for each endpoint and region input.

### Also read first

| Task | Read first |
|---|---|
| `AddLocalStack`, dependency injection, the AWS-mode factory, or Extensions | `docs/architecture/extensions-and-composition.md` plus relevant ADRs |
| Routine maintenance, emulator images, or consumer dogfooding | `docs/engineering/maintenance-playbook.md` |
| Contributions and pull requests | `.github/CONTRIBUTING.md` |
| Security disclosure or support window | `.github/SECURITY.md` |

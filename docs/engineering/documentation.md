# Documentation

Date: 2026-12-26

Canonical rules for documentation ownership, authority, lifecycle, references, and lossless
maintenance.

## Document roles

| Role | Homes | Meaning |
|---|---|---|
| Agent entry point | `AGENTS.md` | Universal operating rules and task-to-canon routing only |
| Vision | `docs/VISION.md` | What the product is, who it is for and when it is done; only the maintainer changes it |
| Current architecture | `docs/architecture/` | Normative current technical decisions |
| Current engineering practice | `docs/engineering/` | Normative current authoring, quality, workflow, and documentation rules |
| Decision rationale | `docs/adr/` | Accepted decision context, trade-offs, consequences, and reversal triggers |
| Domain vocabulary | `GLOSSARY.md` | Current terms and explicitly avoided synonyms |
| Operational state | The [organization roadmap](https://github.com/localstack-dotnet/.github/blob/main/ROADMAP.md) | What is done, next, open, and known to be incomplete; shrinks as work lands |
| Catalog provenance | `catalog/catalog.lock.json`, `docs/engineering/maintenance-playbook.md` | Exact upstream pin and refresh procedure |
| Consumer documentation | `README.md`, `CHANGELOG.md` | How to use the shipped packages, complete on its own (Consumer documentation, below) |

Dated research evidence and session operations live in a private companion repository
(`localstack-dotnet/localstack-internal`); the canonical documentation here is complete without it.

Repository files and current canonical documents beat memory, dated research, transient plans, and
handoffs. If two current canonical sources appear to disagree, do not pick a winner silently; use
the deviation protocol.

## One canonical home

Every current fact has one canonical owner. Other appearances are short relays that link to the
owner instead of restating the full rule. Change-prone values are read from their mechanical source
instead of copied into prose.

Documentation refactors are lossless relocations, not summarization exercises. Preserve useful,
unique information in an appropriate canonical, rationale, evidence, or operational home. Delete a
passage only after proving it is an exact duplicate, obsolete without historical value, or retained
in a more authoritative source. Git history is not a substitute for accessible, useful canon.

Current-state documents describe the status quo rather than narrating their amendment history.
Dated research preserves the history and may state decisions later superseded; it must never be
used as current policy without following its links to current canon. ADRs record decision rationale,
not work-queue state.

## Dates and lifecycle

Every hand-written document under `docs/` carries a `Date:` line.

- In current-state and operational documents, `Date:` is the latest substantive update.
- In ADRs, `Date:` is the date of the decision represented by the current record; a material
  decision revision moves it, while an editorial link correction does not.
- Where a `Date:` records a historical snapshot rather than a current state, an editorial
  correction does not rewrite it.

A sentence that must change when a task completes belongs in the roadmap or a temporary handoff, not
in evergreen architecture or engineering canon. Keep affected documentation current in the same
change as code; documentation is not follow-up work.

## References

References point one way: documentation may cite code, but code artifacts never cite documentation.
Comments in source, project files, `.editorconfig`, workflows, and generated files explain the
status quo locally; they do not point to movable prose or narrate decision history. Artifacts that
cite documentation are open debt.

Canonical documents — architecture, engineering, ADRs, and `GLOSSARY.md` — never point at the
private companion repository's paths or numbering (sessions, document numbers) or at the roadmap's
content, which moves as work lands. Dated evidence is cited inline by date and title, for example:
internal research, 2026-11-29, "Endpoint precedence design". Naming the roadmap as the home of
operational state, as the table above and `AGENTS.md` do, is routing, not a reference.

Audience decides placement. Knowledge for consumers of the packages belongs in the consumer
documentation; knowledge shared by maintainers and agents belongs in architecture, engineering,
ADR, domain, or operational documents; guidance needed only by coding agents belongs in
`AGENTS.md` or the private companion repository.

ADRs are created lazily under the criteria in `docs/adr/README.md`. Handovers are consumed against
live Git and GitHub, then deleted when the follow-up ships or a newer handoff supersedes them.

## Consumer documentation

`README.md` and `CHANGELOG.md` speak to people using the packages.

- A change that alters what a consumer sees updates the README section that describes it, in the
  same pull request.
- Every `csharp` fence in `README.md` compiles in CI (`ReadmeExamplesTests`). One without `using`
  lines is compiled as the next lines of the quick start, so there is no example that nothing
  checks.
- `CHANGELOG.md` gets an entry under `Unreleased` for every user-facing change, in the same pull
  request. A released section is the delta from the previous published package: it states the status
  quo a consumer upgrading from that package meets, never the order of intermediate commits or
  previews.
- The README shows its status through BadgeSmith (`api.localstackfor.net`): one test-result badge
  per CI operating system, and one nuget.org badge and one GitHub Packages badge per package a
  consumer installs, each with `?prerelease=true` while its feed carries only prereleases. CI posts
  each operating system's test counts from `master` pushes through BadgeSmith's pinned
  `update-test-badge` action, and a failed post never fails CI; the workflow's comments own the
  mechanics. Each badge URL is checked live before it is committed.
- Consumer documentation names the AWS SDK or an emulator where its behaviour matters, but never
  sends a reader to upstream's code, issues or documentation to learn how this library behaves; what
  a consumer needs is stated here.

## Rules of this repository

These roles stand beside those of [Document roles](#document-roles):

| Role | Homes | Meaning |
|---|---|---|
| Behavior reference | `docs/reference/endpoint-behavior.md` | Which endpoint, region and signature a client gets for each input |
| Package, SDK, framework and CI values | `Directory.Build.props`, `Directory.Packages.props`, `global.json`, the project files, the workflows | The value itself. Prose names one only where the reader needs it to act, and changes with it |
| Security support | `.github/SECURITY.md` | Which releases receive security patches, and how to report a vulnerability |

- A change that makes the roadmap untrue corrects it there, in the same working session.
- In `CHANGELOG.md` a break stands under "Breaking changes" and nowhere else.
- Both packages ship the README of the root. It has no second copy in the repository.
- A merged change is not a published package. Check the actual package feed before claiming that a
  version is published.

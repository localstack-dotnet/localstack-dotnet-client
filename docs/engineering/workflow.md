# Repository Workflow

Date: 2026-12-26

Canonical working agreements for research, implementation, temporary work, verification, and Git
history.

## Collaboration

- Be direct, practical, and clear. Challenge decisions with mechanisms and sources rather than
  convention; do not agree your way into a weaker architecture.
- A question asks for an answer, not an unrequested mutation. When a request is ambiguous, present
  the options, recommend one, and ask.
- Read the canon and the code a change touches before writing. When the request leaves the structure
  open, take the shape the surrounding code already uses and name it in your summary. Prefer the
  smallest correct change over a broad refactor.
- When implementation contradicts current canon, stop the affected work and follow
  `deviation-protocol.md`; never silently code around the contradiction.

## Claims about the AWS SDK, LocalStack and Floci

This rule covers every new claim that the AWS SDK, LocalStack or Floci cannot do something, in any
words and in any text: a design, a plan, an issue, a pull request, a review, a message. It does not
cover the limits of .NET, of a target framework or of this library.

What one part of them does not offer, another part often does. Check all of these places:

1. the AWS SDK's public API: client configurations, constructors, static factories and the runtime
   pipeline customizers;
2. the configuration: environment variables, the profile files, and the emulator's own settings;
3. the service packages and `AWSSDK.Extensions.NETCore.Setup`, which can solve it for one service or
   for registration only;
4. the emulator's own API beside the AWS API, and its other images and editions;
5. the vendors' own clients and tools, such as the LocalStack Python client: how they meet the same
   need;
6. a real run against the emulator: try it. If the other places gave nothing to try, say so.

Read the source of the one that the claim is about, at the version that the repository pins:
`Directory.Packages.props` for the AWS SDK, where a version can differ by project, and
[`TestConstants`](../../tests/LocalStack.Client.Functional.Tests/TestConstants.cs) for the images of
LocalStack and Floci. Where a source is not public, a run at the pin takes its place.

Where the claim is first made, write the result of each place. Later text links to that record
instead of repeating it. Until every place is checked, write only where you looked, for example "not
found in the public API", and rest no decision on it.

## Repository artifacts and temporary work

All repository-authored artifacts are written in English.

Everything temporary - prototypes, scratch scripts, generated probes, and working notes - lives
outside the checkout. Nothing permanent references it. Validated outcomes move into code or
canonical documentation.

## Verification and generated output

Verification requirements live in `quality-gates.md`, including the local check a change needs
before its pull request and the full gate CI runs on it. Run the local check, confirm the CI result
before claiming completion, and state honestly what was not run. Generated output changes through
the generator and is reviewed as a complete diff; it is never hand-edited.

## Findings

A finding that the change at hand does not fix gets a record before the work moves on. Where the
record lives depends on who uses it:

- Work an outside person can act on or follow, and work scheduled for a release, is a public issue.
- Other backlog is a row in the
  [organization roadmap](https://github.com/localstack-dotnet/.github/blob/main/ROADMAP.md).
- A finding about process alone, and process records such as plans, handoffs and ledgers, live in
  the private companion repository.

A declined finding gets one line with its reason in the pull request, and only when a later reader
would find the same thing again. A reading without a pull request puts that line where the reading
was asked for. Scratch notes, session messages, and review reports are evidence, not records.

## Dependency refresh

Versions live in `Directory.Packages.props`, the SDK in `global.json`, and repository tools in
`.config/dotnet-tools.json`. A refresh takes the latest stable versions, except for four that stay
behind on purpose
([maintenance playbook](maintenance-playbook.md#1-refresh-dependencies-deliberately)):
`AWSSDK.Core`, the minimums of the two packages, the S3 that `LocalStack.Client` compiles against,
and the Roslyn of the generator; a prerelease arrives only with the work that needs it. It lands as
one pull request with one commit per class, in this order, so a class can be reverted alone, and the
pull request passes the full completion gate:

1. **Servicing and shipped dependencies** — the SDK feature band, the runtime's servicing packages,
   and the AWS SDK. The CHANGELOG names every raised dependency floor of a shipped package and the
   security fixes it carries; the gaps in `../architecture/platform-and-packaging.md` are read
   again: one may close now.
2. **Generator and tooling** — `check-catalog` stays green, and the generated registry stays
   byte-identical.
3. **Analyzers** — every new diagnostic is decided per rule under the analyzer policy in
   `quality-gates.md`, never by a blanket suppression.
4. **Test stack** — last, so a test-host regression is the last commit; a snapshot format change is
   reviewed as a complete diff.

## Documentation sessions

Research and decision sessions end with a documentation pass. Current canon or ADR updates when a
decision changes land here as one coherent commit; operational state goes to the roadmap. The
question, the finding, the decision and topic evidence go to the private companion repository, and
canon cites them by date and title (`documentation.md`).

Documentation maintenance follows `documentation.md`, especially its lossless-relocation and
single-owner rules.

## Commits and CI

- Commit on a feature branch, push, open pull requests and merge into the integration branch without
  asking.
- Use Conventional Commits: `feat`, `fix`, `perf`, `docs`, `test`, `refactor`, `build`, `ci`, or
  `chore`. Commits and pull request descriptions carry no AI-attribution trailers or footers
  (session links, co-author lines, "generated with" notes), even when a tool adds them by default.
- `perf` is distinct from `refactor` because performance work requires before/after benchmark
  evidence.
- A pull request opens once its change is reviewed and, where `quality-gates.md` asks for the local
  check, has passed it, so the CI the pull request triggers runs on finished work.
- Everything lands on the integration branch of the next release, `release/4.0`. `master` holds the
  last release, and only the maintainer moves it. The changelog cut and the post-publish note are
  Markdown-only pull requests, on the maintainer's go for that release. A NuGet.org release is the
  maintainer's own step.
- A pull request merges once the `CI result` check of its own head is green and an independent
  reviewer has read the complete diff and found nothing blocking. When GitHub had no macOS runner,
  the tests run on a Mac first ([what CI runs](quality-gates.md#what-ci-runs)). A green result from
  an older base is not enough: there is no merge queue, so only the run of the merge commit tests
  the code as it was merged. After the merge, the work is done when that run is green, and a red one
  is fixed or reverted before the next merge. A merge of only Markdown and `LICENSE` triggers none,
  and its pull request result stands.
- CI runs on every pull request to `master`, `release/**` and `feature/*`. A change whose paths are
  all Markdown or `LICENSE` passes without the build and test jobs, unless it touches the root
  `README.md`, whose examples a test compiles. A push that starts CI is never classified: only a
  full run covers the code it holds. Never put `[skip ci]` in a pull request's commits: the
  `CI result` check would not report, and the pull request could not merge.

## Rules of this repository

- Only the maintainer decides: a stable release and a publication on NuGet.org; anything on `master`; a force-push of a
  shared branch; repository settings, secrets and workflow permissions; a post outside the `localstack-dotnet`
  organization; the [vision](../VISION.md); a new suppression; a test that shipped in a published release; a consumer
  minimum; and what the [deviation protocol](deviation-protocol.md) leaves to the maintainer at level 2 and 3.
- Cake Frosting owns the reusable build, test and package logic. GitHub Actions owns event selection, runners,
  permissions, credential delivery and artifact transport. A workflow step that builds, checks or runs the managed tests calls a
  Cake target. The Native AOT job, the package consumer and the comparison of the test runs are steps of the workflow itself.
- The minimums that a consumer gets do not move with a refresh. Raising one is a decision of the maintainer, and the
  changelog then names it.
- The [maintenance playbook](maintenance-playbook.md) owns the selection of the AWS SDK versions, the service catalog and
  the emulator images.

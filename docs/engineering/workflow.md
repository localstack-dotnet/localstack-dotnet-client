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
- When implementation contradicts current canon, stop the affected work and follow the
  [deviation protocol](deviation-protocol.md); never silently code around the contradiction.

## Claims about the AWS SDK, LocalStack and Floci

This rule covers every new claim that the AWS SDK, LocalStack or Floci cannot do something, in any words
and in any text: a design, a plan, an issue, a pull request, a review, a message. It does not cover the
limits of .NET, of a target framework or of this library.

What one part of them does not offer, another part often does. Check all of these places:

1. the AWS SDK's public API: client configurations, constructors, static factories and the runtime
   pipeline customizers;
2. the configuration: environment variables, the profile files, and the emulator's own settings;
3. the service packages and `AWSSDK.Extensions.NETCore.Setup`, which can solve it for one service or for
   registration only;
4. the emulator's own API beside the AWS API, and its other images and editions;
5. the vendors' own clients and tools, such as the LocalStack Python client: how they meet the same need;
6. a real run against the emulator: try it. If the other places gave nothing to try, say so.

Read the AWS SDK's source at the version that `Directory.Packages.props` pins.

Where the claim is first made, write the result of each place. Later text links to that record instead of
repeating it. Until every place is checked, write only where you looked, for example "not found in the
public API", and rest no decision on it.

## Repository artifacts and temporary work

All repository-authored artifacts are written in English.

Everything temporary - prototypes, scratch scripts, generated probes, and working notes - lives outside
the tracked tree, in a folder that Git ignores. Nothing permanent references it. Validated outcomes move
into code or canonical documentation.

## Verification and generated output

Verification requirements live in [quality gates](quality-gates.md), including the local check a change
needs before its pull request and the full gate CI runs on it. Run the local check, confirm the CI result
before claiming completion, and state honestly what was not run. Generated output changes through its
generator and is reviewed as a complete diff; it is never hand-edited.

Cake Frosting owns the reusable build, test and package logic. GitHub Actions owns event selection,
runners, permissions, credential delivery and artifact transport. A workflow step calls a Cake target.

## Findings

A finding that the change at hand does not fix gets a record before the work moves on. Where the
record lives depends on who uses it:

- Work an outside person can act on or follow, and work scheduled for a release, is a public
  [issue](https://github.com/localstack-dotnet/localstack-dotnet-client/issues).
- Other backlog is a row in the
  [organization roadmap](https://github.com/localstack-dotnet/.github/blob/main/ROADMAP.md).
- A finding about process alone, and process records such as plans, handoffs and ledgers, live in
  the private companion repository.

A declined finding gets one line with its reason in the pull request, and only when a later reader
would find the same thing again. A reading without a pull request puts that line where the reading
was asked for. Scratch notes, session messages, and review reports are evidence, not records.

## Dependency refresh

Versions live in `Directory.Packages.props`, the SDK in `global.json`, and repository tools in
`.config/dotnet-tools.json`. A refresh takes the latest stable versions; a prerelease arrives only with
the work that needs it. It lands as one pull request with one commit per class, in this order, so a
class can be reverted alone, and the pull request passes the full completion gate:

1. **Servicing and shipped dependencies** — the SDK feature band, the runtime's servicing packages, and
   the AWS SDK packages. The minimums that a consumer gets do not move with a refresh; raising one is a
   decision of the maintainer, and the CHANGELOG then names it and the security fixes it carries. The
   gaps in [platform and packaging](../architecture/platform-and-packaging.md) are read again: one may
   close now.
2. **Generator and tooling** — the generated output stays byte-identical.
3. **Analyzers** — every new diagnostic is decided per rule under the
   [analyzer policy](quality-gates.md#analyzer-policy), never by a blanket suppression.
4. **Test stack** — last, so a test-host regression is the last commit.

The [maintenance playbook](maintenance-playbook.md) owns the selection of the AWS SDK versions, the
service catalog and the emulator images.

## Documentation sessions

Research and decision sessions end with a documentation pass. Current canon or ADR updates when a
decision changes land here as one coherent commit; operational state goes to the organization roadmap.
The chronological research log (question -> finding -> decision) and topic evidence go to the private
companion repository, and canon cites them by date and title ([documentation](documentation.md)).

Documentation maintenance follows [documentation](documentation.md), especially its lossless-relocation
and single-owner rules.

## Commits and CI

- Commit on a feature branch, push, open pull requests and dispatch CI without asking.
- Use Conventional Commits: `feat`, `fix`, `perf`, `docs`, `test`, `refactor`, `build`, `ci`, or
  `chore`. Commits and pull request descriptions carry no AI-attribution trailers or footers
  (session links, co-author lines, "generated with" notes), even when a tool adds them by default.
- `perf` is distinct from `refactor` because performance work requires before/after benchmark
  evidence.
- A pull request opens once its change is reviewed and, where [quality gates](quality-gates.md) asks for
  the local check, has passed it, so the CI the pull request triggers runs on finished work.
- New work goes to the integration branch of the next release (`release/4.0`). `master` holds the last
  release, and only the maintainer moves it.
- A pull request may be merged into the integration branch once the `CI result` check of its own head is
  green and an independent reviewer has read the complete diff and found nothing blocking. The push
  publishes a preview to GitHub Packages only ([ADR
  0008](../adr/0008-release-branch-preview-publication.md)). After the merge, the work is done when the CI
  the merge commit triggers is green: a green result from an older base is not enough. There is no merge
  queue, so only that run tests the code as it was merged. A red one is fixed or reverted before the next
  merge. A merge of only Markdown and `LICENSE` triggers no run, and its pull request result stands.
- CI runs on every pull request to `master`, `release/**` or `feature/*`. A change whose paths are all
  Markdown or `LICENSE` skips the build and test jobs. A push to `master` or `release/**` that starts CI is
  never classified: only a full run covers the code it holds. Never put `[skip ci]` in a pull request's
  commits: the `CI result` check would not report.

The maintainer decides: a stable release and a publication on NuGet.org; anything on `master`; a
force-push of a shared branch; repository settings, secrets and workflow permissions; a post outside the
`localstack-dotnet` organization; the [vision](../VISION.md); a new suppression; a test that shipped in a
published release; a consumer minimum; and every level 2 and 3 question of the
[deviation protocol](deviation-protocol.md).

## Where this repository differs from its model

The rules in `docs/engineering/`, `docs/adr/README.md`, `AGENTS.md` and the contribution guide are those of
the [OpenCode SDK for .NET](https://github.com/opencode-dotnet/opencode-sdk-dotnet), with this
repository's names, tools and examples. The maintainer decided four differences:

- The tests use xUnit, not TUnit.
- Cake Frosting is the build tool, not a tools project of our own.
- Agents commit without asking.
- Tests that shipped in a published release stay outside gardening.

# Run CI on `release/**` and publish preview packages from it

Status: accepted (3.1, implementation pending)

`release/**` is a declared integration-branch convention: pull requests into and pushes to any `release/**` branch run the CI and dependency-review workflows, and a push to such a branch publishes preview packages to GitHub Packages after the same gates a `master` push passes. A minor release that changes behavior in several steps is built and consumed on that branch, and `master` stays on the last release until the owner merges the branch.

**Current and pending.** The [CI workflow](../../.github/workflows/ci-cd.yml) triggers on `master` and `feature/*` only, so a pull request into a `release/**` branch gets no CI and no development package. The dependency-review workflow has the same gap. 3.1 closes it.

## Decision

- Every change of a release goes through a pull request into its integration branch (`release/3.1` for 3.1), with the same review as any other change. Nothing from the release reaches `master` until the owner merges the integration branch.
- The workflows name the pattern `release/**`, never a branch. The next release branch needs no workflow edit, and there are no temporary workflow changes to make or remember to revert.
- A push to `release/**` publishes preview packages to the GitHub Packages feed, and only there: the preview is gated exactly like a `master` push, and its version identity is owned by the workflow and the [build properties](../../Directory.Build.props). NuGet.org stays the manually dispatched [publication workflow](../../.github/workflows/publish-nuget.yml).

## Why

The 3.1 changes (endpoint precedence, removal of the legacy ports, the test-runner move) are individually reviewable and jointly breaking; they should neither land on `master` piecemeal nor be reviewed without CI. A preview feed lets the Aspire hosting repository and other consumers exercise the unreleased line before it ships, which is the point of building 3.1 beside the hosting 17.0 work.

## Alternatives

- **CI only, no publication.** Cheaper to reason about, but consumers cannot try the breaking changes before release.
- **Develop on `master`.** Rejected: `master` is the shipped line, and the release must not be mixed with its own half-finished breaking changes.
- **Name the branch in the workflows, or edit them for the duration.** Rejected: a hard-coded name is a recurring manual edit and leaves release branches without CI whenever it is forgotten.
- **Publish previews from `feature/*` only.** The existing pattern is for eligible pull requests of short-lived work; an integration branch needs push triggers and a convention that outlives one feature.

## Trade-offs

- A push from a branch now reaches a package feed, so preview publication carries the same credentials and trust as a `master` push; the gate, not the branch name, is the protection, and the workflow remains the only owner of what runs.
- A preview is not a release: a green run, or an announced version, says nothing about NuGet.org. Consult the actual feed before claiming either.
- Consumers must opt into the GitHub Packages feed, which keeps previews out of ordinary restores.

The [platform boundary](../architecture/platform-and-packaging.md#consumer-readme-and-release-channels) describes the publication channels as implemented today.

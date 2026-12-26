# Run CI on `release/**` and publish preview packages from it

Date: 2026-11-29

`release/**` is a declared integration-branch convention: pull requests into any `release/**` branch run the CI and dependency-review workflows, and a push to such a branch runs CI and publishes preview packages to GitHub Packages after the same gates a `master` push passes. A release that changes behavior in several steps is built and consumed on that branch, and `master` stays on the last release until the owner merges the branch.

## Decision

- Every change of a release goes through a pull request into its integration branch (`release/4.0` for 4.0), with the same review as any other change. Nothing from the release reaches `master` until the owner merges the integration branch.
- The workflows name the pattern `release/**`, never a specific release branch. The next release branch needs no workflow edit, and there are no temporary workflow changes to make or remember to revert.
- A push to `release/**` publishes preview packages to the GitHub Packages feed, and only there: the preview is gated exactly like a `master` push, and its version identity comes from the [build properties](../../Directory.Build.props) and the Cake [build context](../../build/LocalStack.Build/BuildContext.cs), not from the workflow. NuGet.org stays the manually dispatched [publication workflow](../../.github/workflows/publish-nuget.yml).

## Why

The 4.0 changes (endpoint precedence, removal of the legacy ports, the test-runner move) are individually reviewable and jointly breaking; they should neither land on `master` piecemeal nor be reviewed without CI. A preview feed lets the Aspire hosting repository and other consumers exercise the unreleased line before it ships, which is the point of building 4.0 beside the hosting 17.0 work.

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

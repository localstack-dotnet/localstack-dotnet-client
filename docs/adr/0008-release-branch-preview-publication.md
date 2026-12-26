# Run CI on `release/**` and publish preview packages from it

Date: 2026-11-29

A release that changes behavior in several steps is built on an integration branch, `release/<version>`, while `master` stays on the last release until the owner merges. Pull requests into such a branch get the same CI as those into `master`, and a push to it publishes preview packages to GitHub Packages after the same gates.

The steps of such a release are reviewed one by one and break consumers together, so they can neither land on `master` piece by piece nor wait without CI. The preview feed lets the Aspire hosting integration and other consumers use the next version before it ships.

## Alternatives

- **CI without publication.** Consumers could not try a breaking change before its release.
- **Develop on `master`.** It is the shipped line.
- **Name the release branch in the workflows.** A manual edit for every release, and no CI when somebody forgets it. The workflows name the pattern.

## Consequences

- A push from a branch reaches a package feed, with the same credentials and trust as a push to `master`. The gate protects it, not the branch name.
- A preview is not a release. NuGet.org gets only what the manual publication workflow sends.
- Consumers opt into the GitHub Packages feed, so a preview never appears in an ordinary restore.

The [platform boundary](../architecture/platform-and-packaging.md#consumer-readme-and-release-channels) describes the channels.

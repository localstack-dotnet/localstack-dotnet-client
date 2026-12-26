# Change workflow

State the consumer-visible behavior or engineering problem and the proof expected at its boundary. Keep independently reviewable changes in separate PRs. Use [documentation ownership](documentation.md) to update each affected owner and [quality gates](quality-gates.md) to select checks. A documented contradiction follows the existing [deviation protocol](deviation-protocol.md).

Cake Frosting owns reusable build, test and package logic. GitHub Actions owns event selection, runners, permissions, credential delivery and artifact transport. When moving a command into Cake, compare evaluated frameworks, test identities, exit behavior and artifact contents on the old and new paths. Never infer publication from a successful local pack.

Use Conventional Commits without attribution trailers. Request review with the head revision, actual gates, failures and missing evidence. Agents commit on feature branches, push, open pull requests and dispatch CI without asking. An agent may merge a pull request into the integration branch (`release/4.0`) once CI is green and an independent reviewer has checked the complete diff and found nothing blocking; the push publishes a preview to GitHub Packages only, as [ADR 0008](../adr/0008-release-branch-preview-publication.md) describes. The maintainer decides NuGet.org publication and releases, anything on `master`, force-pushes to shared branches, repository settings, secrets and workflow permissions, posts outside the `localstack-dotnet` organization, the [vision](../VISION.md), new suppressions, tests that shipped in a published release ([gardening](slop-review.md#gardening)), consumer minimums, and the product policy the [deviation protocol](deviation-protocol.md) reserves.

## How the reference standards apply to Client

The table compares Client with the [OpenCode .NET SDK documentation](https://github.com/opencode-dotnet/opencode-sdk-dotnet/tree/936b62d6dfdcbb220630494675edfa2c5ffbb718/docs) and the engineering guidance from [LocalStack Aspire Hosting](https://github.com/localstack-dotnet/dotnet-aspire-for-localstack).

| Disposition | Rule and reason |
| --- | --- |
| Adopt | Single documentation owner, evidence at the consumer boundary, deliberate API evolution, per-finding suppression review, full-diff review. These protect a shipped package independently of its host. |
| Adapt | LocalStack Aspire Hosting tests its AppHost model and lifecycle. Client tests client construction, emulator operations and packed consumers; xUnit collections own fixture lifetimes. The repository build entry point is Cake, not a second tools project. |
| Adapt | Keep the language policy in the shared project settings, but qualify it against the Client's legacy reference assemblies as well as its modern assets. |
| Skip | AppHost resource composition, TUnit-specific hooks, and the OpenCode .NET SDK's protocol generator and merge-queue process do not describe this repository. |

# Change workflow

State the consumer-visible behavior or engineering problem and the proof expected at its boundary. Keep independently reviewable changes in separate PRs. Use [documentation ownership](documentation.md) to update each affected owner and [quality gates](quality-gates.md) to select checks. A documented contradiction follows the existing [deviation protocol](deviation-protocol.md).

Cake Frosting owns reusable build, test and package logic. GitHub Actions owns event selection, runners, permissions, credential delivery and artifact transport. When moving a command into Cake, compare evaluated frameworks, test identities, exit behavior and artifact contents on the old and new paths. Never infer publication from a successful local pack.

Use Conventional Commits without attribution trailers. Request review with the head revision, actual gates, failures and missing evidence. The maintainer reviews the complete diff before merging. Issue comments or closures, repository settings and releases need explicit authorization.

## How the sibling standards apply here

| Disposition | Rule and reason |
| --- | --- |
| Adopt | Single documentation owner, evidence at the consumer boundary, deliberate API evolution, per-finding suppression review, full-diff review. These protect a shipped package independently of its host. |
| Adapt | Aspire's model and lifecycle tests become Client construction, emulator operation and packed-consumer tests; xUnit collections own fixture lifetimes. The repository build entry point is Cake, not a second tools project. |
| Adapt | Keep the language policy in the shared project settings, but qualify it against the Client's legacy reference assemblies as well as its modern assets. |
| Skip | AppHost resource composition, TUnit-specific hooks, the SDK project's protocol generator and its merge-queue process do not describe this repository. |

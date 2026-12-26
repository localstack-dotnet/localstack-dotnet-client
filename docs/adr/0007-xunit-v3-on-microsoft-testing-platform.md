# Run every test project on xUnit v3 over Microsoft.Testing.Platform

Date: 2026-11-29

All test projects use xUnit v3 and run through Microsoft.Testing.Platform (MTP): `global.json` selects the MTP runner for `dotnet test`, and the projects reference the plain `xunit.v3` package. The one exception, explained below, is the Native AOT project, which references xUnit's AOT package `xunit.v3.aot`; that is a separate package for Native AOT, not a runner variant. No project references an `mtp-v1`, `mtp-v2` or `mtp-off` package variant directly. The repository has one test framework generation, one analyzer set and the runner both xUnit and Microsoft are moving to, instead of two xUnit generations on two runners.

## Decision

- **Runner.** The SDK's `dotnet test` mode is chosen repository-wide by `global.json`, and MTP mode requires every test project to be an MTP project: one project left on VSTest makes the whole run fail. That is why the move was all-or-nothing and one change. Trait filters such as `LocalStackAuth!=Required` keep working through xUnit's support for the VSTest filter syntax. VSTest-only switches (`--blame`, `--logger trx`) are replaced by MTP's options: Cake writes xUnit's own TRX report, and hang or crash dumps would need explicit MTP extensions, which the projects do not reference.
- **One package, one documented exception.** Plain `xunit.v3` applies everywhere it works; it selects xUnit's default MTP variant itself. The Native AOT project uses xUnit's unsuffixed AOT package, `xunit.v3.aot`, because the plain package does not support Native AOT. The AOT package cannot serve every project: its [4.0.3 nuspec](https://api.nuget.org/v3-flatcontainer/xunit.v3.aot/4.0.3/xunit.v3.aot.nuspec) declares only a `net9.0` dependency group, so it cannot serve the projects that also target `net472`.
- **Windows `net472`.** The tests that target `net472` run on Windows only. The Microsoft and xUnit documentation reviewed does not say whether the `dotnet test` MTP mode runs a `net472` test executable, and it cannot be run off Windows, so it was verified rather than assumed: at this change, a Windows development machine ran the `net472` tests under MTP with the same counts and test identities as under VSTest. The CI `windows-latest` job runs them for each pull request the main CI workflow builds; its `paths-ignore` skips changes that touch only Markdown.
- **No silent fallback.** If the plain package does not work under the SDK's MTP mode, or `net472` cannot run under it, the work stops and goes to the owner. It does not switch to a variant that keeps the old runner.

## Alternatives

| Alternative | Why not |
| --- | --- |
| **Stay on xUnit v2** | The v2 framework is in maintenance mode, with critical fixes only and all new features on v3; the repository would keep two xUnit dialects (the Native AOT project was already v3) and miss the cancellation analyzer. |
| **xUnit v3 on VSTest (`xunit.v3.mtp-off`)** | Works with the earlier Cake and CI unchanged, and was measured as a safe stepping stone. Rejected as a destination: it keeps the runner Microsoft labels legacy, and a variant package is a second configuration to carry. Plain `xunit.v3` on VSTest does not run at all on the .NET 10 and later SDKs. |
| **xUnit v2 on MTP through a third-party adapter** | Not supported by xUnit or Microsoft. |
| **Move the tests to another framework** | A rewrite with no product benefit; out of scope. |

## Trade-offs and consequences

- **Repository-wide effect.** The `global.json` opt-in changes `dotnet test` for everyone, including IDEs. `dotnet test` takes the project through `--project`, and an empty filter selection fails the assembly instead of passing, which is stricter than VSTest.
- **Cancellation.** xUnit v3's analyzer requires test code to pass the test's cancellation token to calls that accept one. Fixing the call sites, instead of suppressing the analyzer, also makes a test's AWS SDK calls, polling waits and probe-container waits cancel when the test is cancelled, including calls inside the scenario helpers, which the analyzer does not inspect; the log read that diagnoses a failed probe start stays bounded at 10 seconds instead. That is a real behavior change that needs review rather than a mechanical edit. Teardown that must run after a cancelled test, and the emulator containers and probe network that a collection fixture shares across tests, do not take the test token.
- **Identity is preserved.** Test identities and counts per project and target framework must survive the runner change, so a smaller or different suite is a regression, not a cleanup. Differences in how the runner formats a display name are normalized before the comparison.
- **Native AOT lane stays outside `dotnet test`.** It is published and run as an executable; see the [platform boundary](../architecture/platform-and-packaging.md#native-aot-and-trimming).
- The runner, filter and command details are owned by [quality gates](../engineering/quality-gates.md) and [testing style](../engineering/testing-style.md).

**References:** [xUnit v3 on MTP](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform), [xUnit v3 migration guide](https://xunit.net/docs/getting-started/v3/migration), Microsoft's [VSTest to MTP migration table](https://learn.microsoft.com/en-us/dotnet/core/testing/migrating-vstest-microsoft-testing-platform), and the [`xunit.v3.aot` 4.0.3 nuspec](https://api.nuget.org/v3-flatcontainer/xunit.v3.aot/4.0.3/xunit.v3.aot.nuspec) on nuget.org.

# Run every test project on xUnit v3 over Microsoft.Testing.Platform

Status: accepted (3.1, implementation pending)

All test projects use the plain `xunit.v3` package and run through Microsoft.Testing.Platform (MTP): `global.json` selects the MTP runner for `dotnet test`, and no `mtp-v1`, `mtp-v2` or `mtp-off` package variant is used; the Native AOT project's AOT package is the one exception below. The repository then has one test framework generation, one analyzer set and the runner both xUnit and Microsoft are moving to, instead of two xUnit generations on two runners.

**Current and pending.** Today five test projects use xUnit v2 on VSTest and the Native AOT project already uses an xUnit v3 AOT package on MTP. 3.1 moves the five. The change touches only tests, build scripts and documentation, so it cannot alter a shipped package.

## Decision

- **Runner.** The SDK's `dotnet test` mode is chosen repository-wide by `global.json`, and MTP mode requires every test project to be an MTP project: one project left on VSTest makes the whole run fail. That is why the move is all-or-nothing and one change. Trait filters such as `LocalStackAuth!=Required` keep working; VSTest-only switches (`--blame`, `--logger trx`) are replaced by MTP's options, with xUnit's own TRX report (the CI test reporter must be shown to accept it), and hang or crash dumps become explicit extensions.
- **One package, one documented exception.** Plain `xunit.v3` applies everywhere it works. The Native AOT project uses xUnit's unsuffixed AOT package, `xunit.v3.aot`, in place of today's `xunit.v3.aot.mtp-v2`, because the plain package does not support Native AOT; the change states the evidence. Whether the AOT package could serve every project is evaluated and offered to the owner as an option, not assumed.
- **Windows `net472`.** The tests that target `net472` run on Windows only. The CI `windows-latest` job must run them under MTP; a development machine on Windows verifies the same before CI. The Microsoft and xUnit documentation reviewed does not say whether the `dotnet test` MTP mode runs a `net472` test executable, and a spike could not run it off Windows, so this is the unproven part of the decision, not an assumption.
- **No silent fallback.** If the plain package does not work under the SDK's MTP mode, or `net472` cannot run under it, the work stops and goes to the owner. It does not switch to a variant that keeps the old runner.

## Alternatives

| Alternative | Why not |
| --- | --- |
| **Stay on xUnit v2** | The v2 framework is in maintenance mode, with critical fixes only and all new features on v3; the repository would keep two xUnit dialects (the Native AOT project is already v3) and miss the cancellation analyzer. |
| **xUnit v3 on VSTest (`xunit.v3.mtp-off`)** | Works with the current Cake and CI unchanged, and was measured as a safe stepping stone. Rejected as a destination: it keeps the runner Microsoft labels legacy, and a variant package is a second configuration to carry. Plain `xunit.v3` on VSTest does not run at all on the .NET 10 and later SDKs. |
| **xUnit v2 on MTP through a third-party adapter** | Not supported by xUnit or Microsoft. |
| **Move the tests to another framework** | A rewrite with no product benefit; out of scope. |

## Trade-offs and consequences

- **Repository-wide effect.** The `global.json` opt-in changes `dotnet test` for everyone, including IDEs. `dotnet test` takes the project through `--project`, and an empty filter selection fails the assembly instead of passing, which is stricter than VSTest.
- **Cancellation.** xUnit v3's analyzer requires test code to pass the test's cancellation token to calls that accept one. Fixing the call sites, instead of suppressing the analyzer, also makes container waits and AWS SDK calls cancel when a test is cancelled, a real behavior change that needs review rather than a mechanical edit.
- **Identity is preserved.** The migration must keep test identities and counts per project and target framework, so a smaller or different suite is a regression, not a cleanup.
- **Native AOT lane stays outside `dotnet test`.** It is published and run as an executable; see the [platform boundary](../architecture/platform-and-packaging.md#native-aot-and-trimming).
- The runner, filter and command details are owned by [quality gates](../engineering/quality-gates.md) and [testing style](../engineering/testing-style.md), which describe VSTest until the change lands.

**References:** [xUnit v3 on MTP](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform), [xUnit v3 migration guide](https://xunit.net/docs/getting-started/v3/migration), and Microsoft's [VSTest to MTP migration table](https://learn.microsoft.com/en-us/dotnet/core/testing/migrating-vstest-microsoft-testing-platform).

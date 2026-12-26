# Run every test project on xUnit v3 over Microsoft.Testing.Platform

Date: 2026-11-29

All test projects use xUnit v3 and run through Microsoft.Testing.Platform (MTP), which `global.json` selects for the whole repository. It is the runner that xUnit and Microsoft both develop, and one project left on VSTest would make every `dotnet test` run fail.

The projects reference the plain `xunit.v3` package. The Native AOT project uses xUnit's AOT package, `xunit.v3.aot`, because the plain one does not support Native AOT, and the AOT package does not support `net472`. No project uses a variant package that selects another runner.

## Alternatives

| Alternative | Why not |
| --- | --- |
| Stay on xUnit v2 | It gets critical fixes only, and the Native AOT project needs v3 anyway |
| xUnit v3 on VSTest (`xunit.v3.mtp-off`) | Keeps the runner that Microsoft calls legacy, with a second package configuration |
| xUnit v2 on MTP through an adapter of a third party | Neither xUnit nor Microsoft supports it |
| Another test framework | A rewrite of published tests without a gain for the product |

## Consequences

- `dotnet test` takes the project through `--project`, and a filter that selects no test fails.
- The `net472` tests run on Windows only.
- xUnit's analyzer asks test code to pass the test's cancellation token on. Cleanup that must run after a cancelled test does not take it.
- The Native AOT project is published and run as an executable, outside `dotnet test`.

The [quality gates](../engineering/quality-gates.md) own the commands.

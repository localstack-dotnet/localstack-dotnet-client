# Testing style

Choose the test by what could go wrong:

| Risk | Evidence |
| --- | --- |
| Incorrect option binding or registration | Exercise the public entry point; assert the chosen client configuration, lifetime or error. |
| Incorrect SDK construction | Construct the service through both applicable interface and implementation paths. This does not send an API request. |
| Wrong endpoint or region | Use a fixture-owned local emulator. Distinguish the configured endpoint, request destination, signature region and returned service identity. A correct `ServiceURL` alone is insufficient. |
| Broken generated code or package wiring | Check the generator against a representative consumer compilation. For packaging and AOT claims, publish and execute the independent consumer against the packed libraries. |

Use the repository's xUnit v3 projects and collection fixtures. The SDK contract tests pin the culture to invariant themselves, for their own duration. Pass `TestContext.Current.CancellationToken` to each call that accepts a token, as analyzer `xUnit1051` requires, so a cancelled test also stops its AWS SDK calls and waits; a failure-diagnostic log read stays bounded at 10 seconds instead. The analyzer inspects test methods, not the helpers they call, so give a helper a `CancellationToken` parameter and pass it to every call inside. Teardown that must still remove resources after a cancellation, and emulator containers that a collection fixture shares, do not take the test token. Keep scenario bodies shared across runtime profiles for a common operation. Keep a backend-specific capability in its own test; do not relax a common assertion for a backend. Name the backend, framework and scenario in the run evidence.

Fixtures own resources, readiness, allocated ports and cleanup. Set test credentials explicitly. Isolate ambient AWS settings when testing precedence; a test runner with real credentials must never be able to send a service request to AWS. Derive expected results independently of the client under test. Assert an observable outcome rather than a fixed delay or a non-empty response.

For a regression, run the named test before the fix and confirm it fails on the contract assertion. Run it again with the fix. A failure during restore, discovery or container startup is not the red half of that proof.

## Intended 3.0 to 3.1 differences

The [differential compatibility test](quality-gates.md) compares this source with the published 3.0.0 packages and fails on any difference that [`expected-differences.json`](../../tests/LocalStack.Client.Compatibility.Tests/expected-differences.json) does not list for the scenario's behavior-table row. A pull request that changes behavior adds, changes or removes its row's deltas in the same pull request; a pull request that changes no behavior leaves the file alone. To record a change:

1. Run `dotnet test --project tests/LocalStack.Client.Compatibility.Tests/LocalStack.Client.Compatibility.Tests.csproj -c Release -f net10.0`. Each failure names the scenario, the row and the field, with the 3.0 and 3.1 values.
2. Check each value against the behavior table. A difference the table does not describe is a defect or a table change, not an expectation to copy.
3. Add one delta per field and value pair under the row: `{ "field": …, "from": <3.0 value>, "to": <3.1 value> }`, with `<absent>` for a field the version did not observe because its client creation failed. Values match exactly; there are no wildcards. Remove a delta that no longer happens and drop the row's `pendingTask` when that task lands.
4. A new kind of usage gets its scenario group in [`tests/compat/scenarios.json`](../../tests/compat/scenarios.json), filed under the row it exercises. Both harnesses map it onto their own API in [`LibraryAdapter`](../../tests/compat/Shared/LibraryAdapter.cs); `unlisted` holds scenarios no row describes, which must stay unchanged.

# Testing style

## A test protects the product

A test protects product behavior or a failure that happened. If nobody can name the defect that would go unnoticed without it, do not write it.

This rule decides about new tests and about tests added since the last published release. Tests that shipped in a release stay ([gardening](slop-review.md#gardening)).

Prove every change, but do not keep every proof as a test. A new test stays only when it catches a real defect that nothing else catches: not the compiler, an analyzer, package validation, the differential compatibility test, or another test. "No new test" is a valid result when the pull request says how the change was proven. When a test is needed, extend an existing one before writing a new one, and test a behavior at one layer, the cheapest one that shows the defect.

The last check for one of these always stays:

- the public API and the package contents;
- the endpoint, region, credentials and signing scope of a client, on each creation path and target framework;
- compatibility with the previous release;
- that a test run cannot reach real AWS;
- an SDK change that would break this library, which the scheduled canary watches;
- a refusal with a message for the user.

In new tests, cover many services with one test over the catalog. The scenarios against a real emulator show that the library works in practice: keep at least one per service family and backend. Test a test helper only if it could silently give a wrong result.

## Choose the test

Choose the test by what could go wrong:

| Risk | Evidence |
| --- | --- |
| Incorrect option binding or registration | Exercise the public entry point; assert the chosen client configuration, lifetime or error. |
| Incorrect SDK construction | Construct the service through both applicable interface and implementation paths. This does not send an API request. |
| Wrong endpoint or region | Use a fixture-owned local emulator. Distinguish the configured endpoint, request destination, signature region and returned service identity. A correct `ServiceURL` alone is insufficient. |
| Broken generated code or package wiring | Check the generator against a representative consumer compilation. For packaging and AOT claims, publish and execute the independent consumer against the packed libraries. |

Use the repository's xUnit v3 projects and collection fixtures. The SDK contract tests pin the culture to invariant themselves, for their own duration. Pass `TestContext.Current.CancellationToken` to each call that accepts a token, as analyzer `xUnit1051` requires, so a cancelled test also stops its AWS SDK calls and waits; a failure-diagnostic log read stays bounded at 10 seconds instead. The analyzer inspects test methods, not the helpers they call, so give a helper a `CancellationToken` parameter and pass it to every call inside. Teardown that must still remove resources after a cancellation, and emulator containers that a collection fixture shares, do not take the test token. Keep scenario bodies shared across runtime profiles for a common operation. Keep a backend-specific capability in its own test; do not relax a common assertion for a backend. Name the backend, framework and scenario in the run evidence.

Fixtures own resources, readiness, allocated ports and cleanup. Set test credentials explicitly. Isolate ambient AWS settings when testing precedence; a test runner with real credentials must never be able to send a service request to AWS. Derive expected results independently of the client under test. Assert an observable outcome, not a non-empty response. The event decides the result, never the clock. Give each wait a hang guard that only a hang reaches. Never retry, skip, or widen a bound to make a flaky test pass; find the cause.

For a regression, run the named test before the fix and confirm it fails on the contract assertion. Run it again with the fix. A failure during restore, discovery or container startup is not the red half of that proof. The proof belongs in the pull request; only a test that the first section justifies stays.

## Intended 3.0 to 3.1 differences

The [differential compatibility test](quality-gates.md) compares this source with the published 3.0.0 packages and fails on any difference that [`expected-differences.json`](../../tests/LocalStack.Client.Compatibility.Tests/expected-differences.json) does not list for the scenario's row of the [endpoint behavior table](../reference/endpoint-behavior.md). A pull request that changes behavior adds, changes or removes its row's deltas in the same pull request; a pull request that changes no behavior leaves the file alone. To record a change:

1. Run `dotnet test --project tests/LocalStack.Client.Compatibility.Tests/LocalStack.Client.Compatibility.Tests.csproj -c Release -f net10.0`. Each failure names the scenario, the row and the field, with the 3.0 and 3.1 values.
2. Check each value against the [endpoint behavior table](../reference/endpoint-behavior.md). A difference the table does not describe is a defect or a table change, not an expectation to copy.
3. Add one delta per field and value pair under the row: `{ "field": …, "from": <3.0 value>, "to": <3.1 value> }`, with `<absent>` for a field the version did not observe because its client creation failed. Values match exactly; there are no wildcards. Remove a delta that no longer happens. When a value differs only by runtime (a BCL message, for example), add one delta per lane with `"targetFramework": "<short TFM>"` (`net10.0`, `net472`); the property is compared exactly, and it limits both acceptance and the must-occur check to that lane, so do not list both lanes' values unscoped.
4. A new kind of usage gets its scenario group in [`tests/compat/scenarios.json`](../../tests/compat/scenarios.json), filed under the row it exercises. Both harnesses map it onto their own API in [`LibraryAdapter`](../../tests/compat/Shared/LibraryAdapter.cs); `unlisted` holds scenarios no row describes, which must stay unchanged.
5. A row whose 3.1 behavior waits for a task that has not landed gets `"pendingTask": "<task>: <reason>"`, the task being `T<n>`, `D<n>`, `O-<n>` or `Catalog PR <letter>`; open research gets `"pendingResearch": "<KL-n or O-n>: <reason>"`. Such a row pins today's behavior, not the table's 3.1 column, so a green run certifies the table except the pending rows, which the run lists. The pull request that lands the task replaces the row's deltas with the table's 3.1 column and removes the marker. A test rejects a marker without a task and reason, a row without a summary, and any unknown row property.

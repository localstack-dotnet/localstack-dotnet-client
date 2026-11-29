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

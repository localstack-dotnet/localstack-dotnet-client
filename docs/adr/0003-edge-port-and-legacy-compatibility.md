# Use the LocalStack edge port and remove legacy per-service ports

Status: accepted (3.1, implementation pending)

Decision date: 2026-11-29. This decision replaces the earlier decision of this record; both stay below until the 3.1 implementation ships, as the [ADR guide](README.md) requires for a pending decision.

**Earlier decision (the behavior of 3.0.x, and of any build until 3.1 ships).** `ConfigOptions` defaults to the shared edge endpoint on port 4566 with `UseLegacyPorts=false`, and `UseLegacyPorts` stays as an explicit opt-in for consumers who need the per-service port mappings of the endpoint catalog.

**Current decision (3.1).** The edge port is the only port model. The library removes `UseLegacyPorts`, the matching `ConfigOptions` constructor parameter, `Constants.UseLegacyPorts`, the per-service port metadata of the endpoint catalog, and every code path that existed only to select those ports; the exact list of removed public members is stated in the change and the changelog. `EdgePort` stays, because the host port of a container is often remapped. The service catalog itself (service IDs, CLI names and catalog keys) stays.

## Why

LocalStack removed per-service ports in [v0.11.6 (2020-10-02)](https://github.com/localstack/localstack/releases/tag/v0.11.6) and serves every service through the edge port; the per-service `<SERVICE>_PORT_EXTERNAL` settings went in LocalStack 3.0. The README already restricts `UseLegacyPorts` to LocalStack before 0.11.5, so the option has had no working use against a supported emulator for years. Floci, the second tested backend, has one port and no per-service ports. Keeping the option costs a second port table that must be maintained alongside the catalog, dead branches in endpoint creation, and a configuration key that suggests a capability the emulators no longer have ([#26](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/26)).

## Alternatives

- **Keep the option indefinitely.** Rejected: no supported emulator needs it, and every catalog refresh would still have to carry its port column.
- **Mark it `[Obsolete]` in 3.1 and remove it in a later major version.** Rejected: no major version is planned, a warning would only precede the removal of an option with no working use, and the compile-time break is the same either way.
- **Remove only the documentation.** Rejected: it leaves the dead code and the compile-time surface that misleads.

## Consequences

- **A deliberate break in a minor release.** A caller that passes the removed constructor parameter, or reads the removed members, no longer compiles. The owner accepts this risk; the changelog lists it as a breaking change, and the intentional breaks are recorded in the package-validation compatibility suppressions while the 3.0.0 baseline stays.
- **Old configuration still loads.** The options binder ignores a leftover `LocalStack:Config:UseLegacyPorts` key without failing; this is ordinary options-binding behavior, and the changelog says so. A configuration that set it to `true` now silently uses the edge port, which is the only port a supported emulator serves.
- **The Aspire hosting integration** stops emitting that key. The [identical-value contract](0005-endpoint-precedence-and-signing-region.md) never included it.
- **`EDGE_PORT`, `USE_SSL` and `LOCALSTACK_HOST` are not read.** The library reads no environment variable of its own and takes only `LocalStack:*` configuration. LocalStack removed `EDGE_PORT` in 3.0, `USE_SSL` no longer toggles TLS there, and `LOCALSTACK_HOST` is a container setting that shapes URLs the emulator returns, not a client discovery variable ([#25](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/25) closes as obsolete). A user who needs the AWS-standard endpoint variables gets them through [endpoint precedence](0005-endpoint-precedence-and-signing-region.md).
- Current mapping behavior is owned by the [client runtime](../architecture/client-runtime.md), which describes the legacy catalog ports until the change lands.

**References:** [Configuration options](../../src/LocalStack.Client/Options/ConfigOptions.cs), [endpoint configuration](../../src/LocalStack.Client/Config.cs), [endpoint catalog](../../src/LocalStack.Client/Enums/AwsServiceEndpointMetadata.cs), and the [earlier maintainer explanation](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/5#issuecomment-775340238).

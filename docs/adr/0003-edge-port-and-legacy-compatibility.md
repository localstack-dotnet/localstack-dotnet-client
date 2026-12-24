# Use the LocalStack edge port and remove legacy per-service ports

The edge port is the only port model. The library removes `UseLegacyPorts` and the per-service port APIs and metadata listed in the [changelog](../../CHANGELOG.md#breaking-changes). `EdgePort` stays, because the host port of a container is often remapped. The service catalog itself (service IDs, CLI names and catalog keys) stays.

## Why

LocalStack removed per-service ports in [v0.11.6 (2020-10-02)](https://github.com/localstack/localstack/releases/tag/v0.11.6) and serves every service through the edge port; the per-service `<SERVICE>_PORT_EXTERNAL` settings went in LocalStack 3.0. Floci, also a tested backend, has one port and no per-service ports. Keeping the option costs a second port table that must be maintained alongside the catalog, dead branches in endpoint creation, and a configuration key that suggests a capability the emulators no longer have ([#26](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/26)).

## Alternatives

- **Keep the option indefinitely.** Rejected: no supported emulator needs it, and every catalog refresh would still have to carry its port column.
- **Mark it `[Obsolete]` in 3.1 and remove it in a later major version.** Rejected: no major version is planned, a warning would only precede the removal of an option with no working use, and the compile-time break is the same either way.
- **Remove only the documentation.** Rejected: it leaves the dead code and the compile-time surface that misleads.

## Consequences

- **A deliberate break in 3.1.** Callers using the removed constructor or members must migrate and recompile. The intentional breaks are recorded in the package-validation compatibility suppressions against the 3.0.0 baseline.
- **Old configuration still loads.** The options binder ignores a leftover `LocalStack:Config:UseLegacyPorts` key for any value and uses `EdgePort`.
- **The Aspire hosting integration** does not need to emit that key. The [identical-value contract](0005-endpoint-precedence-and-signing-region.md) never included it.
- **`EDGE_PORT`, `USE_SSL` and `LOCALSTACK_HOST` are not read.** The library reads no environment variable of its own and takes only `LocalStack:*` configuration. LocalStack removed `EDGE_PORT` in 3.0, `USE_SSL` no longer toggles TLS there, and `LOCALSTACK_HOST` is a container setting that shapes URLs the emulator returns, not a client discovery variable ([#25](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/25) closes as obsolete). A user who needs the AWS-standard endpoint variables gets them through [endpoint precedence](0005-endpoint-precedence-and-signing-region.md).
- The [client runtime](../architecture/client-runtime.md) describes how the library configures a cataloged service.

**References:** [Configuration options](../../src/LocalStack.Client/Options/ConfigOptions.cs), [endpoint configuration](../../src/LocalStack.Client/Config.cs), [endpoint catalog](../../src/LocalStack.Client/Enums/AwsServiceEndpointMetadata.cs), and the [earlier maintainer explanation](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/5#issuecomment-775340238).

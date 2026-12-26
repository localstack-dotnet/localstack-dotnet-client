# Use the LocalStack edge port and remove legacy per-service ports

Date: 2026-11-29

The edge port is the only port model. The library has no per-service ports, and no option for them. `EdgePort` stays, because the host port of a container is often remapped.

LocalStack removed per-service ports in [v0.11.6](https://github.com/localstack/localstack/releases/tag/v0.11.6), and Floci never had them. The old option needed a second port table beside the service list and suggested a capability that no emulator has ([#26](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/26)).

## Alternatives

- **Keep the option.** Every refresh of the service list would still have to carry its ports.
- **Mark it `[Obsolete]` for one major version.** The option had no working use, and the compile-time break is the same one version later.

## Consequences

- The options binder ignores a leftover `LocalStack:Config:UseLegacyPorts` key, so an old configuration still loads.
- The library reads no environment variable of its own. `EDGE_PORT`, `USE_SSL` and `LOCALSTACK_HOST` belong to the container ([#25](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/25)). The AWS-standard endpoint variables work through the AWS SDK, as [endpoint precedence](0005-endpoint-precedence-and-signing-region.md) decides.

# Client runtime and service mapping

Date: 2026-12-31

The core package creates AWS SDK service clients that talk to a local emulator. The [glossary](../../GLOSSARY.md) tells an AWS service, an SDK client and a configured endpoint apart.

## Endpoint catalog

[`AwsServiceEndpointMetadata.All`](../../src/LocalStack.Client/Enums/AwsServiceEndpointMetadata.cs) is the list of service IDs, CLI names, catalog keys and lifecycles. The two `.g.cs` files in that folder hold the list itself: the Cake target `generate-catalog` writes them from the pinned [`catalog/ledger.json`](../../catalog/ledger.json). [`Config`](../../src/LocalStack.Client/Config.cs) makes an endpoint of an entry and `ConfigOptions`: the host, HTTP or HTTPS, and the shared `EdgePort`. The lookup needs the exact service ID of the AWS SDK's metadata; a CLI name or an enum name does not match.

The list does not limit which clients `Session` creates. For a service without an entry `GetAwsServiceEndpoint` returns null, and the session uses the configured host, scheme and edge port with the same [endpoint rules](#client-creation). The emulator says what it does not support. See [ADR 0009](../adr/0009-service-catalog.md).

An entry in the list, a client that can be created and an operation that works are three different claims. The [functional scenarios](../engineering/quality-gates.md#shared-functional-scenario-matrix) are the only evidence for the third.

## Client creation

[`Session`](../../src/LocalStack.Client/Session.cs) does the same steps for every client. What differs between the ways to create one stands in a factory for each, in [`Clients/`](../../src/LocalStack.Client/Clients/):

| Call | Factory |
| --- | --- |
| `CreateClientByInterface<TClient>()` on `net10.0` and `net11.0` with exactly the default `SessionReflection` | The static factories that AWS SDK v4 declares on the service interface. No reflection and no generated code, so it also works in F# and Visual Basic |
| `CreateClientByInterface` in every other case | Finds the implementation by the SDK's naming convention, then as below |
| `CreateClientByImplementation` | The [generated registry](#generated-registry-and-reflection), then reflection, through the injected `ISessionReflection` |

The steps:

1. Read `IConfig.GetConfigOptions()` once. A blank `RegionName` throws `MisconfiguredClientException` unless `UseServiceUrl` is on. That setting is read only from a `ConfigOptions`, so a custom `IConfigOptions` keeps it off.
2. Find the endpoint and create the configuration with S3 path style. The credentials always come from the session.
3. Apply the [endpoint policy](#endpoint-policy).
4. Run the callback of the caller, when there is one, and set the S3 path style again.
5. Construct the client.

**The callback** belongs to [`IConfigurableSession`](../../src/LocalStack.Client/Contracts/IConfigurableSession.cs). It gets the real configuration once. [`ClientRoute`](../../src/LocalStack.Client/Utils/ClientRoute.cs) then rejects a change to the route or the signature: the URL, the region, the signing region set and service, the endpoint settings and providers, the profile, the service ID, the scheme, the proxy and, with a proxy, the HTTP factory. The exception names the field and not its value. Timeouts, retries and other settings stay. This checks the configuration at creation, not what the application does with it later. See [ADR 0010](../adr/0010-registration-callbacks.md).

[`SessionStandalone`](../../src/LocalStack.Client/SessionStandalone.cs) creates a session without dependency injection. The choice between an emulator and AWS belongs to [Extensions](extensions-and-composition.md).

## Endpoint policy

[`EndpointPolicy`](../../src/LocalStack.Client/Endpoints/EndpointPolicy.cs) chooses the **Client mode** of one client. [ADR 0005](../adr/0005-endpoint-precedence-and-signing-region.md) says why, and the [endpoint reference](../reference/endpoint-behavior.md) lists the result for each input. The order of the steps is the SDK's:

1. Set `RegionEndpoint` from `RegionName`, or `ServiceURL` to null when it is blank. Either setter drops a `ServiceURL` that an injected helper set before, and the second one also stops the SDK from probing a default region later.
2. Read `ServiceURL` once. This makes the SDK resolve its standard endpoint settings.
3. A value is **standard-endpoint mode**. The client keeps `RegionEndpoint`, except when its configuration rejects one.
4. No value, and `UseServiceUrl` or `UseSsl` is on or the configuration rejects a region: **service-URL mode**. The SDK clears `RegionEndpoint` when `ServiceURL` is set. Except on .NET Framework, the client gets a `WebProxy` without an address, which bypasses the default proxy of the machine.
5. Otherwise **proxy mode**. An empty value, from an empty `AWS_ENDPOINT_URL`, is cleared first. `ProxyHost` and `ProxyPort` are set only here, because they cannot be undone on every target.

A client with a `ServiceURL` also gets `AuthenticationRegion`, and has host prefixes, FIPS and dual-stack off. The signing region is the one that the `RegionEndpoint` setter keeps, which maps a `fips-` name to its base region.

**Clients that reject a region.** [`RegionEndpointRejection`](../../src/LocalStack.Client/Utils/RegionEndpointRejection.cs) calls `ClientConfig.Validate()` on a new configuration of the same type with only the region set. It never validates the configuration of the client itself, because `Validate()` can change it. The answer is kept for each configuration type and region, with weak keys, so a type can still unload. When no new configuration can be created, the constructor of the client decides.

**Region change after creation.** [`SessionReflection.SetClientRegion`](../../src/LocalStack.Client/Utils/SessionReflection.cs) keeps the endpoint of a client with a `ServiceURL` and moves only `AuthenticationRegion`. A client in proxy mode gets the new `RegionEndpoint` and keeps its proxy. The [endpoint reference](../reference/endpoint-behavior.md#known-limit-the-exception-shape-of-an-invalid-region-change) describes what an invalid name throws.

**S3 bucket region.** For a client with a `ServiceURL`, [`S3BucketRegion`](../../src/LocalStack.Client/Utils/S3BucketRegion.cs) gives `PutBucket` the library's region as `BucketRegionName` and turns off `DeleteBucket`'s `UseClientRegion`, unless the request chose a region or opted out. It is an outermost pipeline handler, registered once for the process before the first such client is constructed, and it passes every other S3 client through. The project compiles against `AWSSDK.S3`; the package does not depend on it.

**S3 in proxy mode.** [`EmulatorEndpointProvider`](../../src/LocalStack.Client/Endpoints/EmulatorEndpointProvider.cs) wraps the `EndpointProvider` of an S3 configuration and gives the URL of the emulator to the SDK's endpoint rules as their custom endpoint. `ServiceURL` stays empty, so the client keeps `RegionEndpoint` and the proxy. The wrapper turns FIPS and dual-stack off in the parameters of the rules, not in the configuration. It stands there before the callback of the caller, and [`ClientRoute`](../../src/LocalStack.Client/Utils/ClientRoute.cs) lets no callback replace it. [ADR 0005](../adr/0005-endpoint-precedence-and-signing-region.md) says why S3 needs it.

**SDK code that reads `RegionEndpoint` fails in service-URL mode**, because it is null there. The README lists the operations of RDS, Neptune and DocumentDB under [known issues](../../README.md#known-issues).

## Generated registry and reflection

The [source generator](../../src/LocalStack.Client.Generators/AwsRegistryGenerator.cs) that ships in Core finds the AWS clients that a C# project declares or references, and emits direct operations for them: metadata, configuration, constructors, the S3 path style setter and whether the region setter is the plain one. The registry holds them as delegates by type; nothing runs before it is needed. The generator owns the exact rules for the shapes that it accepts.

A type that the registry does not know uses reflection, while [`ReflectionFallback.IsSupported`](../../src/LocalStack.Client/Utils/ReflectionFallback.cs) is true. Trimming and Native AOT remove that path; [platform and packaging](platform-and-packaging.md#native-aot-and-trimming) says what a miss does then. The `netstandard2.0` and `net472` assets always use reflection.

# AWS standard endpoint settings win for the endpoint; the signing region stays with the Client

Status: accepted (3.1, implementation pending)

When the AWS SDK resolves a standard endpoint for a client the library builds, that endpoint is used and the library's proxy stays out of that client. The signing region always comes from the library's configured region, never from ambient AWS region settings. Endpoint and region are one decision because both defects it fixes ([#27](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/27) and the region defects found with it) come from two SDK mechanisms running side by side, and the same rule closes the S3 presigned-URL report ([#50](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/50)) for explicit endpoints.

Terms are defined in the [glossary](../../GLOSSARY.md): *Client mode*, *standard endpoint setting*, *explicit endpoint*, *signing region*, *proxy*.

## Current behavior (3.0.x, until 3.1 ships)

- Every client built in LocalStack mode gets the proxy (`ProxyHost`/`ProxyPort`) pointing at the configured endpoint, including with `useServiceUrl: true`. Outside `useServiceUrl`, the region is set through `RegionEndpoint`; `AuthenticationRegion` is never set.
- The AWS SDK fills `ServiceURL` lazily from `AWS_ENDPOINT_URL_<SERVICE_ID>`, `AWS_ENDPOINT_URL` or the profile `endpoint_url` without clearing the `RegionEndpoint` the library set. The request is therefore addressed to the standard endpoint B while the never-bypassing proxy sends the bytes to the library's endpoint A. The SDK reports B and the emulator that answers is A, which is silent misrouting.
- When `ServiceURL` is non-empty the SigV4 signer parses the endpoint host for a region before it looks at `RegionEndpoint`; a host such as `localhost.localstack.cloud` carries none, so the signer falls back to `AWS_REGION`, the profile region, then `us-east-1`. `useServiceUrl: true` has the same effect, so `RegionName` is ignored for signing. The SDK property that wins is `AuthenticationRegion`.
- Presigning is a local computation that never touches the proxy. With no `ServiceURL`, the endpoint rules produce the real AWS host, so a presigned S3 URL points at AWS even though ordinary S3 calls reach the emulator.

## Decision (3.1)

For every client the library builds (through dependency injection, `SessionStandalone`, the generated registry and the JIT reflection fallback; all four share one rule), the Client mode is chosen per client in this order:

1. If `RegionName` is set, set `RegionEndpoint` from it first. The SDK's own mixed-state rules require this order before the next step.
2. Read `ServiceURL` from the new client configuration. This runs the SDK's own resolution once, in the SDK's order: `AWS_ENDPOINT_URL_<SERVICE_ID>`, then `AWS_ENDPOINT_URL`, then the service-specific `endpoint_url` of the profile, then the profile's global `endpoint_url`. `AWS_IGNORE_CONFIGURED_ENDPOINT_URLS` (or the profile's `ignore_configured_endpoint_urls`) switches all of them off. The library reads no endpoint variable itself, so the SDK's precedence, and any source AWS adds later, apply without a copy to maintain.
3. If a `ServiceURL` now exists, the AWS standard wins: no proxy, no change to the endpoint.
4. Otherwise, if `useServiceUrl` is true, set `ServiceURL` to the configured emulator endpoint (the SDK clears `RegionEndpoint` when this setter runs, as today).
5. Whenever a `ServiceURL` exists, from step 3 or 4, that is an *explicit endpoint*: set `AuthenticationRegion` to the library's region, disable host-prefix injection, keep the forced S3 path style, and turn off both FIPS and dual-stack. Prefix injection prepends a label to whatever host the user configured: `data-localstack:4566` for a container named `localstack`, or an invalid name for an IP address. Only some names, such as LocalStack's wildcard `*.localhost.localstack.cloud`, survive it, and AWS's own endpoint rules reject FIPS or dual-stack combined with a custom endpoint, so a user whose shell sets `AWS_USE_FIPS_ENDPOINT` must not start failing.
6. Only when no `ServiceURL` exists and `useServiceUrl` is false, set the proxy. This is today's default behavior and it is unchanged for a user who configures nothing AWS-standard.

The decision is per client: `AWS_ENDPOINT_URL_S3` alone moves only S3 clients, and a user can point one service at another emulator while the rest stay on the configured endpoint.

**Region.** The signing region is the library's region: an explicit `RegionName`, otherwise the library's existing default, unchanged. `AWS_REGION` and the profile region never choose it, so an ambient region variable cannot re-sign requests for a user with no conflict. In the explicit-endpoint branches this is `AuthenticationRegion`; in proxy mode `RegionEndpoint` already carries it and `AuthenticationRegion` only pins it. For a client configured from the environment, the client configuration's `RegionEndpoint` stays set to the region.

**Credentials.** In the standard-endpoint branch credentials still come from the library's session. `UseLocalStack=true` means a local emulator, so a developer's real AWS profile never mixes into emulator traffic; real AWS uses `UseLocalStack=false`.

**S3.** Path style stays forced in every branch. An explicit endpoint, whether an AWS-standard setting or `useServiceUrl: true`, makes presigned URLs, including asynchronous ones and presigned POST, point at the emulator host with the library's region as credential scope. The scheme of a presigned URL follows `GetPreSignedUrlRequest.Protocol`, which defaults to HTTPS and does not follow the endpoint; that is SDK behavior, so a user of an HTTP-only emulator sets `Protocol = HTTP`. Default proxy mode keeps today's presign behavior (the real AWS host), which the README documents with this change; its supported way to correct presigned URLs is one of the two explicit endpoints. The companion Aspire hosting integration sets the AWS-standard endpoint for .NET projects, so its users get the explicit-endpoint behavior, and correct presigned URLs, without code changes.

**Disabled mode.** With `UseLocalStack=false` the library delegates to the ordinary AWS client factory and none of this applies; the SDK's endpoint settings behave exactly as they do without the library.

**Nothing is deprecated.** Proxy mode and `useServiceUrl` remain supported, with no `[Obsolete]`.

## Alternatives

| Alternative | Why not |
| --- | --- |
| **Remove the proxy; one explicit endpoint for every client** (a major-version change) | Closes every case, including default-mode presign, but changes the default transport for every user whose behavior has worked for years, leaves the client configuration's `RegionEndpoint` null for every built client, and needs the existing proxy assertions rewritten. Rejected for this release. |
| **The same rule plus S3 always on an explicit endpoint, even in default mode** | Would also close default-mode presign, but gives S3 a transport rule different from every other service, makes the client configuration's `RegionEndpoint` null for S3, and changes the region `UseClientRegion` picks for bucket operations, so it can change the region of a bucket. Rejected: two transport rules in one library for a smaller, documented problem. |
| **The library's endpoint always wins and AWS settings are ignored** | Rejects the expectation in #27 that the standard variable is honored, discards per-service routing, and leaves the library inconsistent with every AWS-standard tool that shares the environment. |
| **The library reads `AWS_ENDPOINT_URL*` itself** | Duplicates a precedence the SDK owns and will lag when AWS adds a source or changes a rule. |
| **The region defers to AWS settings as well** | A partial configuration (endpoint set, region not) silently signs with the profile region or `us-east-1` and ignores the region the user typed. It would also re-sign requests for every user whose shell happens to export `AWS_REGION`. The endpoint family expresses the same intent as the library's endpoint; the region family does not. |

## Consequences

- **A deliberate behavior change.** When an AWS-standard endpoint differs from the library's endpoint, traffic now goes where the SDK says. Users in that state were silently misrouted or mis-signed, so no working behavior moves; the changelog states it. The changelog also states that `useServiceUrl: true` no longer sets the proxy, that `useServiceUrl: true` now signs with the library's region, and that the client configuration's `RegionEndpoint` stays set for environment-configured clients. The old workaround of setting `AWS_ENDPOINT_URL` to an empty string becomes unnecessary and harmless, and the migration notes say so.
- **The identical-value contract is preserved.** When the library's configuration and the AWS-standard settings name the same endpoint and region, both factories reach the same recipient with the same signing region. The Aspire hosting integration relies on this. It does not rely on the `UseLegacyPorts` key, which [leaves with the legacy ports](0003-edge-port-and-legacy-compatibility.md). The [identical dual configuration scenarios](../../tests/LocalStack.Client.Functional.Tests/Scenarios/IdenticalDualConfiguration/) must stay green on every [tested backend](0006-tested-floci-without-vendor-specific-code.md).
- **Default proxy mode keeps its limits.** It still depends on the emulator answering absolute-form proxy requests itself (verified for LocalStack and Floci, not a documented promise of Floci), and default-mode presigned URLs still carry the AWS host. They are documented limits of a mode that stays supported, not defects this decision hides.
- **Native AOT and trimming are unaffected.** Every property involved is a member of the SDK's base client configuration, so the generated registry, the static-factory path and the JIT fallback need no new reflection; the [Native AOT lane](../architecture/platform-and-packaging.md#native-aot-and-trimming) keeps guarding this.
- **Not yet proven, and decided only after proof.** Disabling host-prefix injection is assumed safe on every tested emulator; the tested S3 and SNS operations use no host prefix, so no test yet exercises an operation that does. The endpoint behavior must also be re-checked at the declared consumer minimums and the pinned S3 package, not only at the pinned development versions. If a declared floor behaves differently, raising that floor is an owner decision, not a side effect of this one.
- The architecture documents describe the current behavior until the change lands; the [client runtime](../architecture/client-runtime.md) will own the implemented detail.

**References:** [session](../../src/LocalStack.Client/Session.cs), the AWS [standard endpoint settings](https://docs.aws.amazon.com/sdkref/latest/guide/feature-ss-endpoints.html), the SDK's [`ClientConfig`](https://github.com/aws/aws-sdk-net/blob/4.1.4.0/sdk/src/Core/Amazon.Runtime/ClientConfig.cs) (lazy `ServiceURL` resolution) and [`AWS4Signer`](https://github.com/aws/aws-sdk-net/blob/4.1.4.0/sdk/src/Core/Amazon.Runtime/Internal/Auth/AWS4Signer.cs) (signing-region order), and the [LocalStack .NET guide](https://docs.localstack.cloud/aws/connecting/aws-sdks/dotnet/), which asks for `AuthenticationRegion` rather than `RegionEndpoint`.

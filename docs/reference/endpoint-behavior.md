# Endpoint behavior reference

Date: 2026-11-30

This table lists the endpoint, signing and region behaviors of clients that `LocalStack.Client` builds with `UseLocalStack: true`, and how each one changed from 3.0.x to 3.1. The rules behind it are in [ADR 0005](../adr/0005-endpoint-precedence-and-signing-region.md) and the README's [endpoint precedence](../../README.md#endpoint-precedence) section; this page is their row-by-row index. The [differential compatibility test](../engineering/quality-gates.md) compares this source with the published 3.0.0 packages per row: [`expected-differences.json`](../../tests/LocalStack.Client.Compatibility.Tests/expected-differences.json) is keyed by the ids below and lists each row's exact field differences, so a row with no differences there must behave identically.

Terms:

- **Proxy mode**: the default. The client keeps `RegionEndpoint` and reaches the configured emulator through `ProxyHost`/`ProxyPort`.
- **Service-URL mode**: `LocalStack:Config:UseServiceUrl` is on (in 3.0, `useServiceUrl: true` on the call). The client's `ServiceURL` is the emulator.
- **Auto-detected**: a data-plane client whose configuration rejects `RegionEndpoint` (IoT Data Plane, IoT Jobs Data Plane, MediaStore Data) gets service-URL mode without the setting.
- **AWS-standard endpoint**: `AWS_ENDPOINT_URL_<SERVICE>`, `AWS_ENDPOINT_URL` or a profile `endpoint_url`, resolved by the AWS SDK.
- **Explicit endpoint**: any of the last three: a client with a `ServiceURL`.
- A row id with a suffix (`B4/blank-region`) is a variant of its row. `IR`, `KL` and `unlisted` ids are rows of their own, defined here like the others.

| Id | Input | 3.0.x | 3.1 | Rule | Pinned by |
| --- | --- | --- | --- | --- | --- |
| B4 | Service-URL mode, nothing AWS-standard | `ServiceURL` is the emulator, plus a proxy to it; signs with the ambient region or `us-east-1` | `ServiceURL` is the emulator, no proxy; `AuthenticationRegion` and signing are `RegionName`, presigned URLs too; host-prefix injection off | Explicit endpoints never get a proxy and sign for `RegionName` | Differential `B4`; `SessionEndpointPrecedenceTests` |
| B4/blank-region | B4 with `RegionName` set to blank | As B4 | No signing region is set, so the SDK's own fallback signs, as in 3.0; only the proxy and host-prefix flag change | A blank `RegionName`, accepted only in service-URL mode, leaves signing to the SDK | Differential `B4/blank-region` |
| B4/use-ssl | B4 with `UseSsl` on | As B4, over `https` | As B4, over `https` | As B4 | Differential `B4/use-ssl` |
| B10 | Blank `RegionName`, proxy mode | Throws `MisconfiguredClientException` | Throws `MisconfiguredClientException`; the message names `ConfigOptions.UseServiceUrl` | Proxy mode needs a region | Differential `B10` |
| B11 | Service-URL mode, `RegionName` that is not a host label (`bad_region`) | Accepted; signed `us-east-1` | Throws `AmazonClientException` at creation | `RegionName` is the signing region in every mode, so it must be valid | Differential `B11` |
| B11/auto-detected | Auto-detected client, invalid `RegionName` | Throws the same exception at creation | Throws the SDK's hostname-component `AmazonClientException` at creation | As B11 | Differential `B11/auto-detected` |
| B11/unknown-valid-region | Service-URL mode, unknown but valid `RegionName` (`my-region`) | Accepted; signed `us-east-1` | Accepted; signs `my-region` | As B11 | Differential `B11/unknown-valid-region` |
| IR-2 | Proxy mode, invalid `RegionName` | Throws the SDK's hostname-component `AmazonClientException` at creation | Unchanged | Unchanged | Differential `IR-2` |
| B12 | Auto-detected client, setting off | Throws at creation (needed `useServiceUrl: true`) | Created in service-URL mode, no proxy, signs `RegionName` | A client that rejects a region gets the service URL automatically | Differential `B12`; `CatalogEndpointPrecedenceTests` |
| B14 | Proxy mode, nothing set | Proxy to the emulator, `RegionEndpoint` is `RegionName`, presigned host `s3.<region>.amazonaws.com` | Unchanged | Proxy mode stays the default | Differential `B14` (every 3.0.0 catalog service and creation path) |
| B18 | An injected `ISessionReflection` presets `ServiceURL` | Discarded | Discarded | The library's precedence decides, not a preset | Differential `B18`; `SessionEndpointPrecedenceTests` |
| B19 | `UseLocalStack: false` | AWS's own client factory | Unchanged | The library does nothing | Differential `B19` |
| B20 | A leftover `LocalStack:Config:UseLegacyPorts` key | Per-service legacy ports; a value such as `yes` fails binding | Unchanged for now | Legacy ports are still supported | Differential `B20` (pending: legacy-port removal changes this row) |
| B24 | The service catalog rows (CLI name, `AwsService` member and value) | 3.0.0 catalog | Unchanged for the 3.0.0 services | The catalog is the supported-service list | Differential `B24` (pending: the catalog refresh adds rows) |
| B25 | CLI names of ElasticSearch and EventBridge | As in 3.0.0 | Unchanged for now | As B24 | Differential `B25` (pending: the catalog refresh renames them) |
| B26 | `ISessionReflection.SetClientRegion` on a service-URL client | `ServiceURL` cleared; the proxy carried the request to the emulator, signed for the new region | `ServiceURL` kept; the request goes to the emulator directly and signs for the new region (`AuthenticationRegion`) | A region change keeps an explicit endpoint, in every explicit mode | Differential `B26`; `SetClientRegionTests`; functional SNS region scenario |
| B26/auto-detected | `SetClientRegion` on an auto-detected client | Not creatable | `ServiceURL` kept, emulator, new signing region | As B26 | Differential `B26/auto-detected`; `SetClientRegionTests` |
| B27 | S3 `PutBucket` without a bucket region, service-URL mode, `RegionName` `eu-central-1`, no ambient region | No location constraint; signed `us-east-1` | Location constraint and signing `eu-central-1` (`us-east-1` gives no constraint, `eu-west-1` gives `EU`) | With an explicit endpoint, S3 bucket requests use `RegionName`, as in proxy mode | Differential `B27`; `S3BucketRegionTests`; functional S3 scenarios |
| B28 | S3 `DeleteBucket`, explicit endpoint, ambient `AWS_REGION` set | Signed with the ambient region | Signs `RegionName` | The ambient region never signs | `S3BucketRegionTests` |
| B28/no-ambient-region | B28 without an ambient region | Signed `us-east-1` | Signs `RegionName` | As B28 | Differential `B28/no-ambient-region` |
| B29 | RDS `CopyDBSnapshot` with `SourceRegion` and no `PreSignedUrl`, service-URL mode | `NullReferenceException` in the SDK before sending | Unchanged: the SDK's presign step reads the `RegionEndpoint` a service URL clears; the README lists the nine affected RDS, Neptune and DocumentDB operations and the workarounds | Known limit | Differential `B29`; `RdsFamilyPresignLimitTests` |
| KL-1 | User code assigns `Config.RegionEndpoint` directly on a service-URL client | The SDK cleared `ServiceURL`; the proxy still carried the request to the emulator, signed for the new region | The SDK clears `ServiceURL`; with no proxy the request names the regional AWS host and leaves the emulator; it still signs the creation region | Known limit: use `SetClientRegion`, or set `RegionName` before creation | Differential `KL-1`; `SetClientRegionTests` |
| KL-1/auto-detected | The same assignment on an auto-detected client | Not creatable | Targets the regional AWS data-plane host, no proxy | As KL-1 | Differential `KL-1/auto-detected`; `SetClientRegionTests` |
| KL-15 | Proxy mode with `UseSsl` on | `https` target through the `http` proxy | Unchanged | Under research; this row may change | Differential `KL-15` (pending) |
| unlisted | Usage no row above describes: `SetClientRegion` and a direct `RegionEndpoint` assignment on a proxy-mode client | Proxy kept; new `RegionEndpoint` | Unchanged | Must not change | Differential `unlisted` |

## Known limit: the exception shape of an invalid region change

`ISessionReflection.SetClientRegion` with a region name that is not a valid host label, such as `bad_region`, throws the AWS SDK's `AmazonClientException` ("The specified 'bad_region' region is not a valid hostname component."). How it reaches you depends on the target framework, as it did in 3.0.0:

- On `net10.0` and `net11.0`, for clients the library's generated code knows, it is wrapped in a `TargetInvocationException`, with the `AmazonClientException` as its inner exception.
- On `net472`, through the `netstandard2.0` asset (for example on .NET 8 or 9), and on `net10.0`+ for client types only the reflection fallback handles, it is thrown unwrapped.

Every mode behaves the same within one framework. Catch `AmazonClientException` and also check `TargetInvocationException.InnerException` if your code runs on more than one framework. `SetClientRegionTests.SetClientRegion_Should_Keep_The_3_0_Exception_Shape_Of_This_Framework_In_Every_Mode` pins both shapes, so a future unification will be a visible change.

A row marked pending pins today's behavior until the named work lands; the differential run lists those rows on every run. Rows without a differential id are covered by the offline tests named in the last column.

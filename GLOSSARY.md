# LocalStack .NET Client

This glossary distinguishes the library's concepts from the LocalStack emulator and the AWS SDK. It describes language, not package configuration or a service-compatibility matrix.

## Language

**Cataloged AWS service**:
An AWS service with a LocalStack endpoint mapping in this library. Its presence in the catalog does not assert that the emulator implements every operation.
_Avoid_: Supported service, when only catalog membership is known.

**LocalStack-configured AWS service client**:
An AWS SDK service client created through this library's LocalStack session. It is not the emulator service or a guarantee that every later request reaches a particular destination.
_Avoid_: LocalStack service, when referring to the client object.

**AWS service ID**:
The AWS SDK service identifier used to match a service to this library's endpoint catalog. It is distinct from the service's CLI name and the `AwsService` catalog key.
_Avoid_: CLI name, enum name, or an unqualified service name for this identifier.

**Configured LocalStack endpoint**:
The host, scheme, and shared edge port this library gives an AWS service client, with or without a catalog entry. The configured endpoint alone does not establish which operations the emulator supports.
_Avoid_: AWS region or service ID as synonyms for an endpoint.

**LocalStack mode / AWS mode**:
The application-level choice between creating an AWS service client through this library's LocalStack session and creating it through the ordinary AWS SDK factory. This choice describes client creation, not an unconditional promise about subsequent network requests.
_Avoid_: LocalStack mode for the endpoint branch the library applies to one client; that is **Client mode**.

**LocalStack.NET version line**:
A major-version family of this library's packages: v1.x targets AWS SDK v3; v2.x and v3.x target AWS SDK v4. The current line is v3.x; v2.x is superseded and v1.x is unmaintained. It is separate from the LocalStack emulator image version and the version of an individual AWS SDK package.
_Avoid_: An unqualified “LocalStack version” when referring to the library.

## Emulators and backends

**Cloud**:
The platform whose resources an application uses. This library concerns AWS.
_Avoid_: Vendor, backend.

**Emulator**:
A local stand-in for AWS APIs that a client can be pointed at, such as LocalStack or Floci. The library builds AWS SDK clients for an emulator; it does not start or configure one.
_Avoid_: Mock, fake AWS, local cloud.

**Vendor**:
The project that supplies an emulator, such as LocalStack or Floci.
_Avoid_: Provider, flavor.

**Backend**:
One vendor's emulator for one cloud. LocalStack for AWS and Floci for AWS are distinct backends.
_Avoid_: Runtime profile, engine.

**Runtime**:
The particular version of a backend in use.
_Avoid_: Backend, runtime profile.

**Runtime profile**:
A category of runtime used for qualification. Legacy and current are two profiles of the same LocalStack AWS backend.
_Avoid_: Separate backend, edition.

**Capability**:
A specific behavior verified on a backend under stated conditions, such as sending and receiving an SQS message. Catalog membership alone does not establish it.
_Avoid_: Blanket service support.

**Tested backend**:
A backend on which the named scenarios passed for the stated runtime profile. The claim extends only to those scenarios.
_Avoid_: Supported emulator, when only a scenario subset is tested.

**Legacy runtime / Authenticated runtime**:
A legacy runtime is a LocalStack container version that starts without a platform authentication token; an authenticated runtime requires one. Both describe a runtime choice, not a separate product edition, and neither names a particular image version.
_Avoid_: Free, Hobby, Pro, Community, as names for a runtime.

## Endpoint and region

**Standard endpoint setting**:
A configuration the AWS SDK itself reads to choose a service endpoint: `AWS_ENDPOINT_URL_<SERVICE_ID>`, `AWS_ENDPOINT_URL`, the service-specific or global `endpoint_url` of the active profile, and the switch `AWS_IGNORE_CONFIGURED_ENDPOINT_URLS` that turns them off. The library asks the SDK for the result instead of reading these settings itself.
_Also_: *AWS-standard endpoint*, in prose, for the endpoint such a setting names.
_Avoid_: Endpoint override, ambient endpoint, environment endpoint.

**Explicit endpoint**:
A `ServiceURL` on a client, whether it comes from a standard endpoint setting, from `LocalStack:Config:UseServiceUrl` or `LocalStack:Config:UseSsl`, or from automatic detection for a client whose configuration rejects a region. An explicit endpoint is the address in the request, is used to build a presigned URL, and is never combined with a proxy.
_Avoid_: Custom endpoint, direct mode, as a synonym for either source alone.

**Endpoint precedence**:
The rule that decides which endpoint a client built by this library uses: a standard endpoint setting wins, then the configured service URL when `UseServiceUrl` or `UseSsl` is on or the client rejects a region, then the configured endpoint through the HTTP proxy. It governs the endpoint only; the signing region, the credentials and the FIPS and dual-stack flags stay with the library.
_Avoid_: Override order, when the region or credentials are meant.

**Signing region**:
The region a SigV4 signature, and the credential scope of a presigned URL, is computed for. The library takes it from its own `RegionName`, never from `AWS_REGION` or a profile; only a `RegionName` set to blank, which is accepted only when `UseServiceUrl` is on or the hidden 3.0 compatibility overload is called with `true`, leaves it to the SDK. It can differ from the region in an endpoint's host name.
_Avoid_: Region, when the signed region and the endpoint host's region could differ.

**Identical-value contract**:
The guarantee that when the library's own configuration and the AWS standard endpoint settings name the same endpoint and region, both client factories reach the same recipient and sign for the same region. A host that emits both configurations relies on it.
_Avoid_: Dual-configuration support, as a promise about conflicting values.

**Presigned URL**:
A URL the SDK computes locally, without a network request and therefore without the proxy, so its host comes from the client's endpoint configuration, not from where ordinary calls travel.
_Avoid_: Signed endpoint.

## Client mode, connection style and proxy

These three terms describe different decisions made by different parties and are not interchangeable with each other or with **LocalStack mode / AWS mode**.

**Client mode**:
Which of three endpoint branches the library applies to one client it builds: *standard-endpoint mode* (the SDK resolved an explicit endpoint), *service-URL mode* (the library set one, because `UseServiceUrl` or `UseSsl` is on or the client's configuration rejects a region), or *proxy mode* (the default: the configured endpoint is reached through the proxy). The library chooses it per client, from the SDK's resolution, the settings and the client's configuration.
_Avoid_: LocalStack mode / AWS mode, which is the application's choice of factory, and connection style.

**Connection style**:
The AWS configuration a host selects for a workload: LocalStack.Client with matching standard endpoint and region settings, AWS SDK, or contained. Contained supplies a local identity without an emulator endpoint or a grant of real AWS access.
_Avoid_: Client mode, for the host's choice; mode, profile, lane.

**Proxy**:
The HTTP forward proxy, configured through the SDK's proxy host and port, that sends requests addressed to the regional AWS host to the emulator. It is the transport of proxy mode only, and it never applies to an explicit endpoint.
_Avoid_: Gateway, tunnel, or the edge port, for the proxy; proxy mode, for any use of an emulator.

## Release

**Integration branch**:
A `release/<version>` branch that gathers every change of one release through pull requests while `master` stays on the last release. A push to it runs CI and publishes preview packages.
_Avoid_: Release candidate, when no candidate was cut.

**Preview package**:
A development build of a package published to GitHub Packages from a `master` push, an eligible pull request or an integration branch push. It is not a NuGet.org release.
_Avoid_: Pre-release version, when only the feed channel is meant.

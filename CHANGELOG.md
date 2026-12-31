# Changelog

## Unreleased

> The next major release of **both packages**: `LocalStack.Client` 4.0.0 and `LocalStack.Client.Extensions` 4.0.0. The entries compare with 3.0.0.

### Breaking changes

**API**

- **Update both packages together, and recompile.** `LocalStack.Client.Extensions` 3.0.x does not run with `LocalStack.Client` 4.0. An assembly that was compiled against 3.0 and calls a method or constructor changed below fails with `MissingMethodException`, also when its code left the optional arguments out.
- **`useServiceUrl` is a setting now, not a parameter.** The `bool useServiceUrl` overloads are gone from `Session`, `ISession` and the eight registration methods of Extensions. Set `LocalStack:Config:UseServiceUrl` (`ConfigOptions.UseServiceUrl`, default `false`); it applies to every client of the session or service collection. A custom `ISession` implements the four creation members without the parameter. In Visual Basic a call to `AddAwsService` can now bind to the AWS SDK's `AddAWSService`; call `AddAWSServiceLocalStack` there.
- **The legacy per-service ports are gone.** Every endpoint uses `EdgePort`. Removed: `UseLegacyPorts` on `IConfigOptions`, `ConfigOptions` and `Constants`; `AwsServiceEndpointMetadata.Port` (also from its `ToString()`) and `ByPort(int)`; `GetAwsServicePorts()` and `GetAwsServicePort(AwsService)` on `IConfig` and `Config`. The constructor `ConfigOptions(string, bool, bool, int)` is now `ConfigOptions(string, bool, int, bool useServiceUrl)`. A leftover `LocalStack:Config:UseLegacyPorts` key is ignored.
- **`AwsServiceEndpointMetadata.GetServiceUrl` without a port uses 4566**, not the former port of the service (4572 for S3).
- **`NotSupportedClientException` is gone**, because the library no longer refuses a service. Remove the `catch` block or the reference and recompile: an assembly that was compiled against 3.0 and names the type fails with `TypeLoadException`.
- **Two CLI names are the ones of the AWS CLI:** `AwsServiceEndpointMetadata.ElasticSearch.CliName` is `es` and `EventBridge.CliName` is `events`. Both names now occur twice in `All`, so `All.ToDictionary(x => x.CliName)` throws, and `All` is in the order of `AwsService`.
- **C# 12 and older: a positional `null` is ambiguous.** `AddAwsService<T>` and `TryAddAwsService<T>` give CS0121 for `(null)`, `(null, lifetime)` and `(default, lifetime)`. Write `options: null` or leave the argument out.

**Clients with `UseLocalStack: true`** (with `false`, nothing changes; the README explains the [endpoint precedence](README.md#endpoint-precedence))

- **An AWS-standard endpoint wins.** When the AWS SDK finds `AWS_ENDPOINT_URL_<SERVICE>`, `AWS_ENDPOINT_URL` or a profile's `endpoint_url` for a client, that client sends its requests there, and not through the library's proxy. 3.0 named that endpoint in the request and still sent it to the configured emulator ([#27](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/27)); with `useServiceUrl: true` it ignored the setting. An empty variable now selects the configured emulator, and an empty `AWS_ENDPOINT_URL_<SERVICE>` does so even when `AWS_ENDPOINT_URL` names another endpoint. In 3.0 an empty value broke every request.
- **`RegionName` signs every request.** 3.0 signed the requests of a client with a `ServiceURL` for `AWS_REGION`, the region of the profile or `us-east-1`. Only a blank `RegionName`, which needs `UseServiceUrl`, leaves the region to the SDK.
- **Bedrock works when the environment has an API key.** With `AWS_BEARER_TOKEN_BEDROCK` set, the AWS SDK preferred that real key to the session credentials. In 3.0 every call over HTTP failed for that reason. Now the client signs with the session credentials and never sends the key.
- **An invalid `RegionName` throws in every mode.** A name that is not a valid host label, such as `bad_region`, gives an `AmazonClientException` when the client is created. 3.0 accepted it with `useServiceUrl: true`. An unknown but valid name is still accepted.
- **S3 creates and deletes buckets in `RegionName` when the client has a `ServiceURL`.** 3.0 used `us-east-1` or the region of the environment. A request that chooses its own region is not changed.
- **Service-URL mode has no proxy.** The client uses only its `ServiceURL`. On .NET Framework, a proxy of the machine can get these requests, although loopback addresses normally bypass it ([README](README.md#endpoint-precedence)); in 3.0 it did not.
- **S3 requests in default proxy mode name the emulator.** They still go through the proxy, and the client keeps its `RegionEndpoint`. So the AWS SDK no longer asks real AWS for the region of a bucket after an error 400, except in the cases under [known issues](README.md#known-issues). It also does not repeat a call for another region that the emulator names. FIPS and dual-stack have no effect on these requests.
- **A presigned S3 URL names the emulator in default proxy mode, too** ([#50](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/50)). 3.0 named the AWS host there. The URL begins with `https` unless the request sets `Protocol = Protocol.HTTP`, which an emulator without TLS needs.
- **`UseSsl: true` connects directly over HTTPS**, not through the proxy, which could not carry it. The emulator needs a TLS listener and a certificate that the client process trusts. See [HTTPS and certificate trust](README.md#https-and-certificate-trust). The cross-region operations of RDS, Neptune and DocumentDB under [known issues](README.md#known-issues) now throw in this mode before they send.
- **FIPS, dual-stack and host prefixes are off for a client with a `ServiceURL`**, because the AWS SDK rejects or changes a custom endpoint with them.
- **A custom `IConfig` that returns null from `GetAwsServiceEndpoint` no longer refuses the service.** The client uses the host of `GetConfigOptions()`. To refuse a service, throw there.
- **`ISessionReflection.SetClientRegion` keeps the endpoint of a client with a `ServiceURL`** and changes only the signing region. In 3.0 the client lost its `ServiceURL`.
- **Assigning `Config.RegionEndpoint` on a client with a `ServiceURL` sends its requests to real AWS.** The AWS SDK then clears `ServiceURL`. In 3.0 the proxy still carried such a request to the emulator; now the client has no proxy. Use `ISessionReflection.SetClientRegion`, or set `RegionName` before the client is created.

### Migrating from 3.0

- `useServiceUrl: true` on a call: set `LocalStack:Config:UseServiceUrl` to `true`, or pass `new ConfigOptions(localStackHost, useSsl, edgePort, useServiceUrl: true)` to `SessionStandalone`.
- The third positional argument of `ConfigOptions` is now `edgePort`. A literal `true` or `false` there no longer compiles, but `new ConfigOptions("h", false, default)` compiles and sets the port to `0`.

### Added

- A client for every service that the AWS SDK for .NET has a client for. One that this library does not list uses the configured host, scheme and port; 3.0 threw. An emulator without the service answers with an HTTP error. `AWSSDK.Signin` has a [known issue](README.md#known-issues), and Native AOT has a [limit](README.md#native-aot-and-trimming) for the `Type` overloads.
- 56 more services in the list, 189 in total, from the [AWS Service Ledger](https://github.com/localstack-dotnet/aws-service-ledger/releases/tag/v1.1.0) v1.1.0. The text of each entry says which emulator lists the service. `AwsServiceEndpointMetadata.Lifecycle` says whether the AWS SDK for .NET still has a client for it (`Active` or `RemovedFromAwsSdk`). Existing names, numbers and service IDs stay.
- A callback for each client (`IConfigurableSession` and the registration methods), factories for AWS options, `TryAddDefaultAwsOptions`, and keyed registrations on .NET 10 and 11. See [registering clients](README.md#registering-clients).
- Clients that reject a region (IoT Data Plane, IoT Jobs Data Plane and MediaStore Data) get the service URL without a setting. 3.0 threw without `useServiceUrl: true`.
- Both packages contain the XML texts of the public API, so an editor shows them.
- Floci for AWS is a tested emulator: the same functional scenarios run on it and on LocalStack. See [emulators](README.md#emulators).

### Fixed

- A client type that is read by reflection and whose private `serviceMetadata` field is null gives an `InvalidOperationException` that names the type. 3.0 returned null.
- A presigned S3 URL of a client that the library builds is signed with the session credentials with every `AWSSDK.S3` 4.x. In 3.0.0 an old `AWSSDK.S3` could take the credentials of the machine; [known issues](README.md#known-issues) names the versions.
- `LocalStack.Client.Extensions` installs on .NET 8 and .NET 9 again. With 3.0.0 the restore of an application that did not name a newer `Microsoft.Extensions.DependencyInjection.Abstractions` itself failed with `NU1605` ([#144](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/144)).

### Dependencies

- The minimum versions of both packages are the ones of 3.0.0. On .NET 8 and .NET 9, `Microsoft.Extensions.DependencyInjection.Abstractions` is at least 8.0.0, as the AWS SDK's own package requires there.
- From 4.0 on, both packages are always released together, with the same version.

## [v3.0.0](https://github.com/localstack-dotnet/localstack-dotnet-client/releases/tag/v3.0.0)

> Major release of **both packages**: `LocalStack.Client` 3.0.0 and `LocalStack.Client.Extensions` 3.0.0.

### Breaking changes

- Dropped the `net8.0` and `net9.0` assets. .NET 8 and .NET 9 apps still install both packages and use `netstandard2.0` under JIT, without Native AOT; both runtimes reach end of support on November 10, 2026.
- `TryAddAwsService<TService>(lifetime, useServiceUrl)` now honors `useServiceUrl`. Callers that passed `true` now get `ServiceURL` instead of a region endpoint ([#63](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/63)).

### Added

- Added endpoint catalog entries (endpoint mapping and client construction) for DSQL, S3 Tables, Bedrock Runtime, CodeArtifact, Database Migration Service, Identity Store, Managed Blockchain, SSO Admin, Textract, Lambda Web, and S3 Files. Inputs: [LocalStack Python client `localstack/localstack-python-client@75fd327`](https://github.com/localstack/localstack-python-client/blob/75fd327/localstack_client/config.py) for DSQL and S3 Tables, and the [LocalStack service documentation](https://docs.localstack.cloud/aws/services/) for the rest. Most require a LocalStack license tier per that documentation; catalog membership does not establish operation coverage.
- Added `net10.0` and `net11.0` assets to Core (`LocalStack.Client`) and Extensions (`LocalStack.Client.Extensions`). .NET 11 is not generally available yet; the `net11.0` assets are built with the .NET 11 RC2 SDK pinned in `global.json`.
- Both packages support Native AOT and trimming on these targets with zero trim/AOT warnings, no suppressions, and no consumer code changes. This includes `AddLocalStack(configuration)`, all Add/TryAdd/alias registration overloads, Core `Session` / `SessionStandalone`, and the `Type`-based APIs.
- On `net10.0` and `net11.0`, both packages use no runtime reflection for AWS SDK service clients and configs, or for accessible, concrete, non-generic custom clients/configs with constructors and properties eligible for the [generated registry](docs/architecture/platform-and-packaging.md#native-aot-and-trimming). The generic interface APIs (`AddAwsService<T>` and every overload, `CreateClientByInterface<T>()`) use the AWS SDK v4 static factories when the injected helper is exactly the default `SessionReflection` and do not depend on source generation, so they also work in F# and Visual Basic; custom or mocked helpers retain the previous calls and ordering. The `Type`-based APIs and generic implementation API use a build-time source generator that ships in Core and turns itself on for net10-compatible C# projects, with no setup or extra package. Other client shapes (private or generic custom clients, F# and Visual Basic projects for the `Type`-based APIs, assemblies loaded at run time, unusual constructors or properties) keep the previous behavior through a reflection fallback that runs only under JIT; trimmed and Native AOT apps do not include it. These claims cover LocalStack.NET's own code; the AWS SDK, dependency injection and BCL internals have their own AOT status, and LocalStack determines its own service coverage.
- Both packages declare `IsAotCompatible` on `net10.0` and `net11.0`.

### Changed

- With `UseLocalStack: false`, Extensions now creates clients through the AWS SDK's public `AddAWSService<T>` factory instead of private SDK reflection. No consumer code changes are needed.

### Fixed

- With `UseLegacyPorts: true`, Account, ACM PCA, Bedrock, CloudControl, CodeBuild, CodeConnections, CodeDeploy, CodePipeline, Elastic Transcoder, MemoryDB, Shield and Verified Permissions now use port 4566, matching the LocalStack Python client. They used 4567, the legacy API Gateway port. The default edge-port mode is unchanged.

### Documentation

- The README states that LocalStack images from 2026.03.0 on, including `latest`, need `LOCALSTACK_AUTH_TOKEN`, and links the official [auth-token](https://docs.localstack.cloud/aws/getting-started/auth-token/) and [CI documentation](https://docs.localstack.cloud/aws/ci-pipelines/). It names 4.14.0 as the last token-free release, which gets no further updates ([#51](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/51)).
- Known issues now states that the SNS fix first shipped in LocalStack v4.0.0. Removed the LocalStack v2 routing, AWS SDK v3 `AWSSDK.SQS` and untracked `IAmazonLambda` notes.
- The security policy, contribution guide and templates list 3.x as the only supported line.
- Rewrote the README for 3.0.0 with package selection, configuration defaults, registration APIs, standalone usage, and upgrade guidance; moved contributor instructions to the contribution guide.

### Dependencies

- Core: `AWSSDK.Core` >= 4.0.102.6.
- Extensions: `AWSSDK.Extensions.NETCore.Setup` >= 4.0.102.4, which itself needs `AWSSDK.Core` >= 4.0.102.11, so Extensions apps resolve at least that Core version.
- Projects that pin `AWSSDK.Core` or `AWSSDK.Extensions.NETCore.Setup` below these versions (for example in `Directory.Packages.props`) get `NU1605` (package downgrade) on restore and must raise the pins. This showed up when upgrading three consumer repositories; no code changes were needed.
- Extensions: `Microsoft.Extensions.Configuration.Abstractions`, `Microsoft.Extensions.Configuration.Binder`, `Microsoft.Extensions.Logging.Abstractions`, and `Microsoft.Extensions.Options.ConfigurationExtensions` >= 3.1.32 on all targets.
- Extensions: `Microsoft.Extensions.DependencyInjection.Abstractions` >= 3.1.32 on `netstandard2.0` and >= 8.0.0 on `net10.0`/`net11.0`.
- Extensions: `Microsoft.Extensions.Options` >= 8.0.2 on `net10.0`/`net11.0` only.

### Build, tests and CI

- The repository now builds with the .NET 11 SDK pinned in `global.json`; test projects and CI cover `net10.0` and `net11.0`.
- Added the xUnit v3 `LocalStack.Client.NativeAot.Tests` lane and the `native-aot-tests` CI job, which publish with `PublishAot` and run native executables on Windows and Linux for both modern targets; Linux also runs live S3/SQS round trips against LocalStack 4.14.0. Cake skips this project. The same job packs both libraries and publishes `LocalStack.Client.PackageConsumer.Tests` from those packages with Native AOT on both operating systems.
- With the .NET 11 SDK, .NET Framework (`net472`) tests run on Windows only; Cake skips them elsewhere with a warning, and CI no longer installs Mono on macOS.
- Refreshed build, test, and analyzer dependencies, including Cake.Frosting 6.3.0, NuGet.Versioning 7.9.0, SourceLink 10.0.402, Testcontainers and Testcontainers.LocalStack 4.16.0, and `System.Security.Cryptography.Pkcs` 10.0.13. Restore resolves Microsoft.Build.Tasks.Git 10.0.402 and SSH.NET 2026.0.0; repository-wide `NuGetAuditMode=all` remains enabled.
- Test and sandbox consumers use centrally managed Microsoft.Extensions 10.0.13. Refreshed 112 AWS service SDK pins and retained six already-latest entries, with no catalog additions or removals. Core-only projects resolve 4.0.102.6; Extensions and service-package consumers resolve 4.0.102.11 under their dependency ranges.
- Cake no longer changes global Git `core.autocrlf` on Unix; `.gitattributes` normalizes line endings. The test task no longer deletes every Docker container; Testcontainers removes the containers each run starts. Removed `Cake.Docker`.
- Functional tests now use LocalStack 4.14.0 and 2026.10.2 instead of 3.7.1 and 4.6.0. The 2026.10.2 tests require `LOCALSTACK_AUTH_TOKEN` and fail with a message naming it when absent; `--filter "LocalStackAuth!=Required"` or Cake's `--skipAuthenticatedFunctionalTest true` excludes them. CI passes the Actions secret to the Linux functional run and skips those tests with a warning on pull requests that cannot read it.

## [v2.0.1](https://github.com/localstack-dotnet/localstack-dotnet-client/releases/tag/v2.0.1)

> Maintenance release for **`LocalStack.Client.Extensions` only**. `LocalStack.Client` stays at 2.0.0.

### 🐞 Fixes

- **Fixed `LocalStackClientConfigurationException` when `UseLocalStack` is `false`
  ([#52](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/52)).**
  `AWSSDK.Extensions.NETCore.Setup` 4.0.4 added an optional parameter to the internal
  `ClientFactory<T>` constructor, which broke our exact-signature reflection lookup. Resolution now
  matches on the `AWSOptions` parameter and defaults any trailing ones.
- Failure messages now list the constructor signatures actually discovered.

### 🛠️ General

- **Minimum `AWSSDK.Extensions.NETCore.Setup` is now 4.0.100.5** (was 4.0.2). No other dependency
  floor changed.
- **Internal dependency refresh:** `AWSSDK.Core` → 4.0.100.6, 120 AWSSDK service packages, and the
  analyzer/test toolchain. Clears the `NU1901` advisory (GHSA-9cvc-h2w8-phrp) on `AWSSDK.Core`
  4.0.0.15.
- **Added a scheduled AWS SDK canary** that builds against the newest `AWSSDK.Core` and
  `AWSSDK.Extensions.NETCore.Setup`, so upstream changes surface before they reach users.
- **Public API unchanged.**

---

## [v2.0.0](https://github.com/localstack-dotnet/localstack-dotnet-client/releases/tag/v2.0.0)

> **Heads‑up**: Native AOT is not yet supported in GA.  
> Follow  [draft PR #49](https://github.com/localstack-dotnet/localstack-dotnet-client/pull/49) for the reflection‑free path planned for v2.1.

### ✨ New features (since `v2.0.0‑preview1`)

- **Added Endpoints from [Localstack Python Client](https://github.com/localstack/localstack-python-client) v2.9:**
  - **Account Management**
  - **Certificate Manager Private Certificate Authority (ACMPCA)**
  - **Bedrock**
  - **Cloud Control API**
  - **Code Build**
  - **Code Connections**
  - **Code Deploy**
  - **Code Pipeline**
  - **Elastic Transcoder**
  - **MemoryDB for Redis**
  - **Shield**
  - **Verified Permissions**

### 🛠️ General

- **Testing Compatibility:**
  - Successfully tested against LocalStack versions:
    - **v3.7.1**
    - **v4.6.0**

*See [`v2.0.0-preview1`](#v200-preview1) for the complete migration from v1.x and the AWS SDK v4 overhaul.*

---

## [v2.0.0-preview1](https://github.com/localstack-dotnet/localstack-dotnet-client/releases/tag/v2.0.0-preview1)

### 1. Breaking Changes

- **Framework Support Updates:**
  - **Deprecated** support for **.NET Framework 4.6.2**.
  - **Added** support for **.NET Framework 4.7.2** (required for AWS SDK v4 compatibility).

### 2. General

- **AWS SDK v4 Migration:**
  - **Complete migration** from AWS SDK for .NET v3 to v4.
  - **AWSSDK.Core** minimum version set to **4.0.0.15**.
  - **AWSSDK.Extensions.NETCore.Setup** updated to **4.0.2**.
  - All 70+ AWS SDK service packages updated to v4.x series.

- **Framework Support:**
  - **.NET 9**
  - **.NET 8**  
  - **.NET Standard 2.0**
  - **.NET Framework 4.7.2**

- **Testing Validation:**
  - **1,099 total tests** passing across all target frameworks.
  - Successfully tested with AWS SDK v4 across all supported .NET versions.
  - Tested against following LocalStack versions:
    - **v3.7.1**
    - **v4.3.0**

### 3. Important Notes

- **Preview Release**: This is a preview release for early adopters and testing. See the [v2.0.0 Roadmap & Migration Guide](https://github.com/localstack-dotnet/localstack-dotnet-client/discussions/45) for the complete migration plan.
- **No API Changes**: LocalStack.NET public APIs remain unchanged. All changes are internal to support AWS SDK v4 compatibility.
- **Feedback Welcome**: Please report issues or feedback on [GitHub Issues](https://github.com/localstack-dotnet/localstack-dotnet-client/issues).
- **v2.x series requires AWS SDK v4**: This version is only compatible with AWS SDK for .NET v4.x packages.
- **Migration from v1.x**: Users upgrading from v1.x should ensure their projects reference AWS SDK v4 packages.
- **Framework Requirement**: .NET Framework 4.7.2 or higher is now required (upgrade from 4.6.2).

---

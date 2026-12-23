# Changelog

## Unreleased

- Added `IConfigurableSession` and per-client callbacks, AWS options factories and `TryAddDefaultAwsOptions`, plus keyed AWS service registrations on .NET 10 and 11. See [registering clients](README.md#registering-clients).
- Both packages now contain their XML documentation files, so an editor shows the texts of the public API. 3.0.x had none.
- Defined Floci runs of the shared S3, SQS FIFO/redrive configuration, SNS, DynamoDB, SNS-to-SQS, and CloudFormation scenarios alongside the two LocalStack runs. The existing identical dual-configuration cases share the Floci fixture. This test matrix is not a general emulator-support claim.
- The JIT reflection fallback now throws `InvalidOperationException` naming the client type if its private `serviceMetadata` field contains null. Previously callers could receive null despite the non-null return contract.
- Contributors build with the stable .NET 11 SDK and C# 15. Application projects keep their own language version; see the overload compatibility note below. Refreshed analyzers, build and test dependencies, and AWS service packages. Core retains its `AWSSDK.Core` minimum of 4.0.102.6, and Extensions' dependency minimums are unchanged from 3.0.0, including `AWSSDK.Extensions.NETCore.Setup` 4.0.102.4, which itself requires `AWSSDK.Core` 4.0.102.11.

### Breaking changes

- **EXT-11: positional options on C# 12 and older.** Both `AddAwsService<T>` and `TryAddAwsService<T>` can now produce CS0121 for `(null)`, `(null, lifetime)` and `(default, lifetime)`. Naming only `lifetime` does not fix the ambiguity. Use `options: null` or omit the options argument entirely. C# 13 and later prefer the existing options overload over the callback overload. The same guidance applies after the key in the new keyed forms.

- **Service-URL mode moves from `useServiceUrl` to configuration.** The `bool useServiceUrl` overloads are removed from `Session`, from the eight Extensions registration methods, and from `ISession` except for the hidden, obsolete generic `CreateClientByInterface<TClient>(bool)` overload. That one overload keeps published Extensions 3.0.x binaries working with Core 3.1; the other removals still break binaries that call them. Source calls that pass the bool to the retained overload get CS0618; calls to the removed overloads must change before recompiling. Use `LocalStack:Config:UseServiceUrl` (`bool`, default `false`), bound into `ConfigOptions.UseServiceUrl`, to enable service-URL mode for every client of the session or service collection. Visual Basic callers whose `AddAwsService` call now resolves to the AWS SDK's `AddAWSService` (VB names are case-insensitive) should call `AddAWSServiceLocalStack`. A custom `ISession` implementation must implement the four 3.1 creation members without `useServiceUrl` (generic and `Type`, by implementation and by interface) and must keep implementing the generic `CreateClientByInterface<TClient>(bool)` overload until 4.0.0.
- **Legacy per-service ports are removed.** Every configured LocalStack endpoint uses `EdgePort`. Removed `IConfigOptions.UseLegacyPorts`, `ConfigOptions.UseLegacyPorts`, `AwsServiceEndpointMetadata.Port` and `ByPort(int)`, and `GetAwsServicePorts()` and `GetAwsServicePort(AwsService)` from both `IConfig` and `Config`. The `ConfigOptions(string, bool, bool, int)` constructor is replaced by `ConfigOptions(string, bool, int, bool useServiceUrl)`; the parameterless constructor stays. This breaks 3.0-compiled callers of the removed constructor and members. Migrate and recompile. The removed `Constants.UseLegacyPorts` constant breaks recompilation, not already-compiled reads, which inlined `false`. A leftover `LocalStack:Config:UseLegacyPorts` key is ignored for any value, including `yes`.
- **`NotSupportedClientException` is removed.** The library threw it for a service outside its catalog. It now creates a client for every AWS service; see behavior change 13. Delete the `catch` block or the reference, and recompile. An assembly that was compiled against 3.0 and names this type in a `catch` fails with `TypeLoadException` when it runs that method, also for a service in the catalog.

### Deprecated

- `ISession.CreateClientByInterface<TClient>(bool)` is hidden and obsolete. It remains only to let published Extensions 3.0.x binaries run on Core 3.1 and will be removed in 4.0.0. Use `LocalStack:Config:UseServiceUrl` instead.

### Migrating from 3.0

- `useServiceUrl: true` on a registration or `Session` call: set `LocalStack:Config:UseServiceUrl` to `true` instead, or pass `new ConfigOptions(localStackHost, useSsl, edgePort, useServiceUrl: true)` to `SessionStandalone`. The setting covers every client of that session.
- The third positional `ConfigOptions` argument is now `edgePort`. Remove the old third argument, or pass the port as `edgePort:`. A literal `true` or `false` in that position no longer compiles, but `new ConfigOptions("h", false, default)` still compiles and now sets the port to `0` instead of using `4566`.
- IoT Data Plane, IoT Jobs Data Plane and MediaStore Data clients need nothing any more: they get their service URL automatically.
- A presigned S3 URL that should name LocalStack: use `UseServiceUrl: true`, `UseSsl: true` with a TLS listener, or an AWS-standard endpoint such as `AWS_ENDPOINT_URL_S3`.

### Behavior changes

Items 1–11 and 13 apply to clients built with `UseLocalStack: true`; with `UseLocalStack: false` the AWS factory behavior is unchanged. Item 12 is a direct metadata call that does not consult `UseLocalStack`, so it applies in either mode. The rule is documented in the README's [endpoint precedence](README.md#endpoint-precedence) section and in [ADR 0005](docs/adr/0005-endpoint-precedence-and-signing-region.md), and it fixes [#27](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/27) and, for explicit endpoints, [#50](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/50).

1. **An AWS-standard endpoint now wins**, so traffic goes where the AWS SDK says. When the SDK resolves `AWS_ENDPOINT_URL_<SERVICE>`, `AWS_ENDPOINT_URL` or a profile `endpoint_url` for a client, that client uses it and no proxy. Previously the proxy still sent the request to the configured LocalStack endpoint while the request named the other endpoint. The decision is per client: `AWS_ENDPOINT_URL_S3` alone moves only S3 clients.
2. **Signing uses `RegionName`.** A client with a `ServiceURL` now gets `AuthenticationRegion` set to the region `RegionName` names. A `fips-` pseudo region becomes its base region, as it already did for `RegionEndpoint` in proxy mode. Previously the signer took the region from `AWS_REGION`, the profile or `us-east-1`. A `RegionName` set to blank is allowed when `UseServiceUrl` is on or the compatibility overload is called with `true`: no signing region is set, and the SDK's own fallback still applies. Presigned S3 URLs for such a client point at the emulator and, with a non-blank `RegionName`, use it as the credential scope. Credentials still always come from the session.
3. **Service-URL mode no longer sets the proxy.** A client in service-URL mode uses only its `ServiceURL`, and an AWS-standard endpoint takes precedence over it.
4. **Clients configured from the environment keep `Config.RegionEndpoint`** set to `RegionName`. This was already true without service-URL mode; with it and an AWS-standard endpoint, `RegionEndpoint` used to be null. The exception is a client that rejects a region (see 8), which keeps the AWS-standard endpoint without one.
5. **FIPS and dual-stack are off, and host-prefix injection is disabled, whenever a client has a `ServiceURL`.** AWS's endpoint rules reject FIPS or dual-stack combined with a custom endpoint, so `AWS_USE_FIPS_ENDPOINT=true` or `AWS_USE_DUALSTACK_ENDPOINT=true` in the shell used to make every request of such a client fail. Default proxy mode leaves both flags as configured.
6. **An empty `AWS_ENDPOINT_URL` / `AWS_ENDPOINT_URL_<SERVICE>` no longer breaks the client**; it falls back to the configured endpoint: through the proxy in default mode, or through the service URL when `UseServiceUrl` or `UseSsl` is on or the client rejects a region. The SDK resolves an empty value to an empty `ServiceURL`, which its endpoint rules rejected on every request. Setting the variable to an empty string was a workaround for the old precedence and is no longer needed.
7. **An invalid `RegionName` now throws in every mode, including service-URL mode.** A `RegionName` that is not a valid host label, such as `bad_region` or `not a label`, throws `AmazonClientException` ("The specified '<name>' region is not a valid hostname component.") when the client is created: the library sets `RegionEndpoint` from it first in every mode, before an AWS-standard endpoint, the setting or automatic detection decides the endpoint, and it becomes the signing region of an explicit endpoint. In 3.0.x only `useServiceUrl: true` ignored `RegionName` and accepted any value; proxy mode, which every AWS-standard endpoint also went through, already threw. An unknown but valid name, such as `my-region`, is still accepted.
8. **Clients that reject a region get their service URL automatically.** A client whose configuration rejects `RegionEndpoint` (today IoT Data Plane, IoT Jobs Data Plane and MediaStore Data) gets the LocalStack service URL without any setting; 3.0.x threw `AmazonClientException` when such a client was created without `useServiceUrl: true`. With an AWS-standard endpoint such a client uses it without a region, where 3.0.x threw as well. Detection asks the AWS SDK's own `ClientConfig.Validate()`, with no list of services.
9. **With an explicit endpoint, S3 buckets get `RegionName` as their region.** `PutBucket` without `BucketRegion`, `BucketRegionName` or a `PutBucketConfiguration` location now creates the bucket in `RegionName` (no constraint for `us-east-1`, `EU` for `eu-west-1`), and `DeleteBucket` signs with `RegionName`, whatever `AWS_REGION` says. Without this, such a `PutBucket` failed on LocalStack and Floci outside `us-east-1`, because the AWS SDK took the bucket region from the endpoint host or the ambient region while it signed for `RegionName`. In 3.0.x, which also signed with the ambient region, such a bucket landed in `us-east-1` or the ambient region; it now lands in `RegionName`, as it always did in default proxy mode. A request that chooses its own region, or sets `UseClientRegion = false`, is unchanged.
10. **`ISessionReflection.SetClientRegion` keeps an explicit endpoint.** A client with a `ServiceURL` keeps it and signs for the new region through `AuthenticationRegion`; its `RegionEndpoint` is left as it was. 3.0.x assigned `RegionEndpoint`, which made the AWS SDK clear `ServiceURL`; with `useServiceUrl: true` the 3.0.x proxy then still carried the request to the emulator, but in 3.1 an explicit-endpoint client has no proxy, so it would have targeted the regional AWS host. A proxy-mode client is unchanged: it gets the new `RegionEndpoint` and keeps its proxy. Assigning `Config.RegionEndpoint` directly still clears `ServiceURL`, as the README notes.
11. **`UseSsl: true` selects a direct HTTPS endpoint** when no AWS-standard endpoint applies. In 3.0.x both the default path and `useServiceUrl: true` sent HTTPS through the emulator's proxy, which could not tunnel it. Set up the emulator's TLS listener and certificate trust for 3.1. See [HTTPS and certificate trust](README.md#https-and-certificate-trust).
12. **`GetServiceUrl` defaults to the edge port.** An already-compiled call such as `AwsServiceEndpointMetadata.S3.GetServiceUrl("http", "host")` still binds, but now uses port 4566 instead of the former per-service port (4572 for S3). An explicit port is unchanged.
13. **A service outside the catalog gets a client.** A client for an AWS service that this library does not list uses the configured host, scheme and edge port, with the same endpoint rules as every other client. 3.0.x threw `NotSupportedClientException` at creation. An emulator without that service answers the first request with an HTTP error (LocalStack 4.14.0 with 500, Floci 2.5.0 with 404), and the SDK throws. Two limits: `AWSSDK.Signin` ignores a configured endpoint for ten operations ([KL-17](docs/reference/endpoint-behavior.md)), and with Native AOT the `Type` overloads still need a client that the [source generator](README.md#native-aot-and-trimming) saw. `IConfig.GetAwsServiceEndpoint` still returns null for such a service. A custom `IConfig` that returns null no longer refuses it: the client goes to the host in `GetConfigOptions()`. To refuse a service, throw from `GetAwsServiceEndpoint`.

### Fixed

- The `net472` asset was compiled without the `TRACE` symbol from 3.0.0 on, because the project file replaced `DefineConstants` for that target, so the compiler removed `System.Diagnostics.Trace` calls from it. 3.0.0 made no such call, so it had no visible effect until now. It is fixed: the S3 bucket-region handler's one-time warning reaches trace listeners on .NET Framework too, and the build requires `TRACE` on every target framework and `LibraryAssetTraceTests` checks the asset loaded on each test framework.
- A custom configuration without an accessible parameterless constructor can still create a client. When the region probe cannot construct the configuration, the client's own validation applies.
- Automatic service-URL selection now caches region acceptance per configuration type and region, so a custom configuration can reject one region and accept another regardless of client creation order.
- S3 bucket requests continue with the AWS SDK's behavior if a trace listener throws while the library reports a missing SDK member.

### Build, tests and CI

- CI runs on and publishes GitHub Packages previews from `release/**` integration branches.
- Added endpoint precedence tests: fast `SessionEndpointPrecedenceTests` (profile endpoints through an injected helper, on both `Type` paths), an Integration test for a service-specific profile endpoint with real S3 and SNS clients, a JIT-fallback generator test, and functional scenarios that run a probe container for twelve cases against two emulators on each tested backend. The existing proxy assertions for `useServiceUrl: true` (Native AOT `AssertClient`, Integration `AssertClientConfiguration` and the Extensions DI test) now expect no proxy and `AuthenticationRegion`; the functional `GetScenarioClient` checks the `ServiceURL` when one is set, and the proxy otherwise.
- The shared functional scenarios also run in service-URL mode (`LocalStack:Config:UseServiceUrl=true`) on each tested backend, and every endpoint precedence case runs with the setting off and on. A new offline test creates every cataloged client with the proxy default, the setting, an AWS-standard endpoint from a profile, and both. Another one creates every referenced AWS SDK client on each creation path.
- Package validation now compares with 3.0.0 instead of 2.0.0. The removed `useServiceUrl` overloads are recorded in `CompatibilitySuppressions.xml` for both packages; the legacy-port API removals are recorded only for Core.
- Added S3 bucket-region tests (`S3BucketRegionTests`, offline) and SDK contract tests (`S3BucketRegionContractTests`) for every AWS SDK internal the new S3 handler relies on, including its removal condition. Offline Integration tests now stop requests after signing through a pipeline handler instead of a replaced `HttpClientFactory`, which the `net472` SDK lacks. The Native AOT lane creates, locates and deletes a bucket with the service-URL setting.
- Added read-order contract tests (`EndpointReadOrderContractTests`, in the Integration tests, run by the canary). Plain SDK rows pin that an AWS-standard endpoint survives client creation except when `ServiceURL` is read before the constructor with no explicit region, and library rows assert that every creation path (static factory, both interface and implementation overloads, `AddAwsService`, the reflection fallback and a data-plane client) keeps it, on the endpoint the client resolves.
- Added AWS SDK endpoint contract tests (`AwsStandardEndpointContractTests`, in the Integration tests). They exercise only the AWS SDK and pin how a plain client configuration resolves `ServiceURL` from the standard endpoint settings, which the endpoint precedence relies on: variable and profile order, both ignore switches, an empty value, and the service-specific variable name derived from the service ID. The scheduled AWS SDK canary runs them, so an SDK change to that resolution fails there first.
- The AWS SDK endpoint contract tests pin the current culture to invariant for their own duration and clear `AWS_CONFIG_FILE`, so they pass on any machine culture and with any shared config file. A parallel control test shows the culture does not leak into other tests.
- An egress guard in the functional tests and both probe executables stops any AWS SDK request that would leave the test emulators before it is sent: the target must be a loopback host or a registered emulator, or the SDK transport's proxy must be a registered emulator. It also turns off transport redirects, so a redirect cannot bypass it. Offline tests pin each rule.
- The functional probe launcher waits for the probe container to exit and requires both exit code 0 and the success line, so a failing probe reports at once instead of after its three-minute timeout.
- Every test project now runs on xUnit v3 over Microsoft.Testing.Platform, which `global.json` selects for `dotnet test`. Run a single project with `dotnet test --project <csproj>`; a filter that selects no test now fails with exit code 8. The Native AOT project uses `xunit.v3.aot` instead of `xunit.v3.aot.mtp-v2`. Removed the VSTest-era test packages (`xunit` 2.x, `xunit.abstractions`, `xunit.runner.console`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`, `Microsoft.TestPlatform.ObjectModel`) and the unused `coverlet.collector`. No shipped package changes.
- Cake's `tests` target writes xUnit's TRX report and fails, naming the project and target framework, when `dotnet test` fails or a run writes no result file. It no longer passes `--blame`.
- The Linux functional job traces the test process tree with `strace` and fails on IP connections outside loopback. Enable the check locally with Cake's `--functional-egress-check true` flag.
- The CI, canary, and publish workflows set `TESTINGPLATFORM_TELEMETRY_OPTOUT` for Microsoft.Testing.Platform.
- Functional scenario helpers now pass the test's cancellation token to their SDK calls and waits; cleanup still runs with `CancellationToken.None`.
- A generator test that relied on an earlier test having run a generated module initializer now runs that initializer itself; it failed when run alone, under xUnit v2 too.
- Cake's `--use-directory-props-version true` now requires `--default-branch` and `--branch-name`; `--branch-name` no longer defaults to `master`. A `release/` branch gets the `preview` label, the default branch `nightly`, and any other branch its sanitised name.
- The `AwsSetupTrack=latest` build track, which the scheduled AWS SDK canary uses, no longer fails restore with `NU1605` against Setup 4.1. Setup 4.1 needs `Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.0 on `net10.0`, and Extensions' fixed floors (Setup and the Microsoft.Extensions packages) now apply only on the pinned track, so the canary track floats them with the newest Setup. The packed minimums are unchanged.
- The scheduled AWS SDK canary now restores, builds and runs the tests. Its command passed `--exclusive` without a build step, so `dotnet test --no-build` ran against an unbuilt tree and exited 0 without testing anything. It now builds the solution on `AwsSetupTrack=latest` first, and Cake fails a test run that writes no result file.
- The shared CloudFormation scenario names its stack `stack-<guid>` instead of a bare GUID. AWS requires a stack name to start with a letter and LocalStack 2026.11.1 now enforces it, so a name that began with a digit failed on that image in about 62% of runs. No shipped package changes.
- The functional tests update the current LocalStack image from 2026.10.2 to 2026.11.1 and pin it, legacy LocalStack 4.14.0, and Floci 2.5.0 by version tag in `TestConstants`.
- Added a 3.0 to 3.1 differential compatibility test (`LocalStack.Client.Compatibility.Tests`). Two console harnesses run the same scenarios, one against the published `LocalStack.Client` and `LocalStack.Client.Extensions` 3.0.0 packages and one against this source, on the same AWS SDK packages and with every `AWS_*` variable removed: every 3.0.0 catalog service on every creation path in proxy and service-URL mode, plus region, `UseSsl`, `SetClientRegion`, S3 presign, path-style and bucket cases and the three data-plane clients. Each records the client configuration, the resolved endpoint and, for a representative set, the signed request, which it stops before sending. The test fails on any difference that `expected-differences.json` does not list for the scenario's behavior-table row, on a listed difference that does not happen, and on a request that gets past a harness's capture; it writes a per-row Markdown summary. Rows that wait for an unlanded task are marked pending, pin today's behavior, and are listed in every run. Cake's `tests` target runs it on `net10.0`, and on `net472` on Windows.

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

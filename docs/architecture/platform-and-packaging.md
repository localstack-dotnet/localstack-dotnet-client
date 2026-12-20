# Platform and packaging boundary

Date: 2026-12-19

The source of package versions, target frameworks, and dependencies is the project configuration, not a prose copy of their values:

| Question | Owning file |
| --- | --- |
| Core and Extensions package versions | [`Directory.Build.props`](../../Directory.Build.props) |
| AWS SDK and other package versions; pinned versus floating canary track | [`Directory.Packages.props`](../../Directory.Packages.props) |
| Target frameworks (`LocalStackModernTargetFrameworks`, `LocalStackModernMinimumTargetFramework`, the per-package lists) and the `IsLocalStackModernTarget` gate | [`Directory.Build.props`](../../Directory.Build.props) |
| Extensions dependency on Core | [`LocalStack.Client.Extensions.csproj`](../../src/LocalStack.Client.Extensions/LocalStack.Client.Extensions.csproj) |
| Development SDK selection | [`global.json`](../../global.json) |
| Publication triggers and credentials mechanism | [GitHub Actions workflows](../../.github/workflows/) |

For Extensions' three target frameworks (`netstandard2.0`, `net10.0`, and `net11.0`), one group in [LocalStack.Client.Extensions.csproj](../../src/LocalStack.Client.Extensions/LocalStack.Client.Extensions.csproj) owns their shipped consumer floors through `VersionOverride` metadata, and it applies on the default track only. Target-specific overrides apply to DI abstractions and Options, and the Options floor is modern-only:

| Package | Declared minimum | Target frameworks |
| --- | --- | --- |
| `AWSSDK.Extensions.NETCore.Setup` | 4.0.102.4 | All three |
| `Microsoft.Extensions.Configuration.Abstractions` | 3.1.32 | All three |
| `Microsoft.Extensions.Configuration.Binder` | 3.1.32 | All three |
| `Microsoft.Extensions.Logging.Abstractions` | 3.1.32 | All three |
| `Microsoft.Extensions.Options.ConfigurationExtensions` | 3.1.32 | All three |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | 3.1.32 | `netstandard2.0` |
| `Microsoft.Extensions.DependencyInjection.Abstractions` | 8.0.0 | `net10.0`, `net11.0` |
| `Microsoft.Extensions.Options` | 8.0.2 | `net10.0`, `net11.0` |

These are this package's consumer minimums, not a copy of the [`AWSSDK.Extensions.NETCore.Setup` 4.0.102.4 package ranges](https://www.nuget.org/packages/AWSSDK.Extensions.NETCore.Setup/4.0.102.4). Setup 4.0.102.4 permits older 2.x configuration, logging, and legacy dependency-injection packages, and a `net8.0` dependency-injection package at 8.0.0; those permissive ranges do not lower or define Extensions' own contract. The Setup floor implies `AWSSDK.Core` 4.0.102.11, the version Setup 4.0.102.4 itself requires, so an Extensions consumer resolves at least that Core version.

The floor applies to the packed package. Repository test and sandbox projects that use Setup reference it directly, so the central version in [Directory.Packages.props](../../Directory.Packages.props) applies to them, not the floor. A project that reached Setup only through the Extensions project would restore the floor instead, as the independent [`LocalStack.Client.PackageConsumer.Tests`](../../tests/LocalStack.Client.PackageConsumer.Tests/) does by design when it restores the packed package. This describes the pinned track (`AwsSetupTrack=current`, the default). On `AwsSetupTrack=latest`, the canary track, every floor override is absent: the repository's projects, Extensions included, float Core and Setup to the central `4.*` versions, and Extensions takes the central version of each Microsoft.Extensions package, because a floor the newest Setup outgrows fails restore (Setup 4.1 needs `Microsoft.Extensions.DependencyInjection.Abstractions` 10.0.0 on `net10.0`, above the 8.0.0 floor). A consumer's resolved graph can select a higher version when another dependency requires it.

The modern-only Options 8.0.2 reference is a 3.0.0 Native AOT fix, not a blanket dependency refresh; like the other floors it is a `VersionOverride`, so refreshing its central version does not move it. It also raises the transitive `Microsoft.Extensions.Primitives` minimum to 8.0.0 on those assets. The `netstandard2.0` dependency floor is unchanged. The centrally managed versions of other Microsoft.Extensions packages used by tests and sandboxes are not consumer minimums; successful execution with a higher resolved graph does not qualify every declared minimum-version combination.

Core targets `netstandard2.0`, `net472`, and the modern targets (`net10.0`, `net11.0`); Extensions targets `netstandard2.0` and the modern targets. Adding a .NET version means adding it to `LocalStackModernTargetFrameworks`; the projects, the packaged generator gate (generated into `buildTransitive/LocalStack.Client.props` at pack time), Cake and the CI Native AOT steps all read it. .NET 8/9 apps select `netstandard2.0` under JIT, without Native AOT; both runtimes reached end of support on 2026-11-10.

Contributors build all assets with the .NET 11 SDK selected by [global.json](../../global.json) and C# 15 from [`Directory.Build.props`](../../Directory.Build.props). Shared code must compile against every target’s reference assemblies without adding runtime dependencies to legacy assets. Package consumers keep their own language version. Their compiler resolves overloads, so check source compatibility separately from target framework support.

[`Directory.Build.props`](../../Directory.Build.props) declares the package versions. Versions before 3.0.0 are not supported; the [security policy](../../.github/SECURITY.md) owns support windows. Consult the actual package feed before claiming publication.

## Native AOT and trimming

The **3.0.0 implementation** supports Native AOT and trimming through the existing entry points on `net10.0` and `net11.0`; both package projects set `IsAotCompatible` from `IsLocalStackModernTarget`. LocalStack.NET's own supported client/configuration paths use direct operations without runtime reflection, and Extensions uses fixed-schema options binding. The AWS SDK, DI, and BCL internals have their own status; these statements do not qualify those internals or LocalStack's service coverage.

The generic `Session.CreateClientByInterface<TClient>` path uses AWS SDK v4 static factories when the injected helper is exactly the default `SessionReflection`. It creates configuration with `TClient.CreateDefaultClientConfig()`, looks up the endpoint by `ClientConfig.ServiceId`, sets S3 `ForcePathStyle` through a [string-named `UnsafeAccessor`](../../src/LocalStack.Client/Utils/S3ForcePathStyle.cs), and creates the client with `TClient.CreateDefaultServiceClient(...)`. This path needs no generator and also works in F#/VB. Custom or mocked `ISessionReflection` implementations retain the helper path. The [registration rules](extensions-and-composition.md) distinguish callbacks from the original overloads.

The `Type` APIs, generic implementation API, and default `ISessionReflection` operations use a registry populated by the [slim generator](../../src/LocalStack.Client.Generators/AwsRegistryGenerator.cs) shipped in Core. Its [`buildTransitive` target](../../src/LocalStack.Client/buildTransitive/LocalStack.Client.targets) enables generation for net10-compatible C# consumers, including Extensions-only package consumers, without enrollment or a runtime compiler dependency. For discoverable, accessible, concrete, non-generic client shapes, it emits `UnsafeAccessor` metadata access, `new TConfig()`, direct constructors, a direct `ForcePathStyle` setter for the simple public bool property shape, and a plain-`RegionEndpoint` flag. Exact discovery and constructor/property eligibility rules live in the generator; [client runtime](client-runtime.md#client-creation) describes their use.

F#/VB projects using the `Type` APIs, runtime-loaded assemblies, private/generic custom clients, and unusual constructor/property shapes retain the previous reflection behavior under JIT. [`ReflectionFallback.IsSupported`](../../src/LocalStack.Client/Utils/ReflectionFallback.cs) is an auto-property with `FeatureGuard(typeof(RequiresUnreferencedCodeAttribute))`; ILLink/ILC treat it as false, removing the fallback from trimmed and Native AOT apps without warnings or suppressions. On a miss without fallback, metadata throws `InvalidOperationException("Invalid service type ...")`, config creation throws `InvalidOperationException("Sequence contains no matching element")`, style returns `false` when neither the S3 accessor nor a generated setter applies, region sets `ClientConfig.RegionEndpoint` directly, client-type lookup returns not found, and implementation creation throws `NotSupportedException`. The `netstandard2.0`/`net472` assets retain the previous reflection paths.

The qualification mechanism is [`LocalStack.Client.NativeAot.Tests`](../../tests/LocalStack.Client.NativeAot.Tests/), an xUnit v3 executable on xUnit's Native AOT package (`xunit.v3.aot`), published with `PublishAot` for `net10.0`/`net11.0` and run by CI's `native-aot-tests` job on `win-x64` (`windows-latest`) and `linux-x64` (`ubuntu-22.04`). It checks the original eight service registration overloads, Core generic/`Type` paths, `SessionStandalone` and configurable session behavior, including proxy protection. Linux also exercises live S3/SQS round trips against LocalStack 4.14.0 via `LOCALSTACK_NATIVE_AOT_HOST`. The gate requires no trim/AOT warnings or suppressions. Report the actual cases, assets and runtime identifiers exercised. A Core callback test alone does not qualify all keyed and callback registrations. [Quality gates](../engineering/quality-gates.md) owns execution details; [ADR 0004](../adr/0004-native-aot-preserves-existing-consumer-code.md) owns the decision.

## Consumer README and release channels

The [root README](../../README.md) is both the GitHub entry point and the source copied into each package project's tracked `README.md` by its `PreBuild` target. Those copies are package content, not independent documentation owners. Edit the root first and keep both copies byte-identical; a build can copy root content into them.

The [CI workflow](../../.github/workflows/ci-cd.yml) runs on pushes to `master` and `release/**`, and on pull requests that target `master`, `release/**` or `feature/*`. After its configured matrix succeeds, it publishes development packages to GitHub Packages for a push to either branch pattern and for an eligible pull request from a `feature/*` branch. Cake chooses the pre-release label from the branch: a `release/` branch publishes `X.Y.Z-preview.<date>.<sha>` as a preview of the next release, the default branch (passed to Cake as `--default-branch`, never hard-coded) publishes `X.Y.Z-nightly.<date>.<sha>`, and any other branch publishes its name, sanitised for NuGet. `X.Y.Z` is the version in `Directory.Build.props`. The scheduled [AWS SDK canary](../../.github/workflows/aws-sdk-canary.yml) restores and builds the solution on `AwsSetupTrack=latest`, so Core and Setup float to the newest 4.x, and runs the Client, Extensions, Integration and generator tests on Linux; it does not publish packages. NuGet.org releases use the manually dispatched [publication workflow](../../.github/workflows/publish-nuget.yml), which requests an OIDC-based short-lived key. Workflow configuration describes intended execution, not evidence that a particular run or package publication succeeded.

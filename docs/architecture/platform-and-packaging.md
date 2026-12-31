# Platform and packaging boundary

Date: 2026-12-31

The project configuration owns the values; this page says what they mean.

| Question | Owning file |
| --- | --- |
| Versions of the two packages, target frameworks, the version that package validation compares with | [`Directory.Build.props`](../../Directory.Build.props) |
| Package versions, the minimums of both packages, the canary track | [`Directory.Packages.props`](../../Directory.Packages.props) |
| .NET SDK and test runner | [`global.json`](../../global.json) |
| Publication and its credentials | [GitHub Actions workflows](../../.github/workflows/) |

## Target frameworks

Core targets `netstandard2.0`, `net472`, `net10.0` and `net11.0`; Extensions targets the same without `net472`. An application on .NET 8 or .NET 9 gets the `netstandard2.0` assets, without Native AOT.

A new .NET version is added to `LocalStackModernTargetFrameworks`. The projects, the packed switch of the generator (`buildTransitive/LocalStack.Client.props`), Cake and the Native AOT job all read it.

The repository builds with one .NET SDK and one C# version for all targets. Shared code compiles against the reference assemblies of every target and adds no runtime dependency to the older ones. A consumer keeps their own language version, and their compiler chooses the overloads, so source compatibility is a question of its own.

### Gaps of the older targets

| Gap | On | What the source does | Why nothing better |
| --- | --- | --- | --- |
| No `init` marker type | `netstandard2.0`, `net472` | `IsExternalInit.cs` declares it, internal | The compiler finds the type only by its name in the namespace of .NET |
| No `OverloadResolutionPriorityAttribute` | `netstandard2.0` | Extensions declares it, internal | As above. C# 13 callers on .NET 8 and 9 use this build |
| No `ArgumentNullException.ThrowIfNull` and no range | `netstandard2.0`, `net472` | One spelling for every target: `if (x == null)` and `Substring` | A package such as Polyfill would put the source of others into both packages |
| No collection expression for `ConditionalWeakTable` | `netstandard2.0`, `net472` | `new()` | The compiler refuses `[]` there (CS9174) |
| No proxy without an address | `net472` | Service-URL mode leaves the choice to the default proxy of the machine | The SDK there keeps no proxy object. It stores the parts of one, such as the host, the port and the bypass list, and builds a proxy only when there is a host |
| No source generator and no Native AOT | below .NET 10 | Clients are created by reflection | `UnsafeAccessor` and the feature guard of the trimmer need a modern runtime |

## Minimum versions

The last group of [`Directory.Packages.props`](../../Directory.Packages.props) holds the lowest versions that the two packages ask an application to have. They are a promise to consumers, so a dependency refresh leaves them alone, and only the maintainer raises one. Every other version in that file is what the repository builds and tests with.

- AWS Setup itself requires a higher `AWSSDK.Core` than Core does, so an application with Extensions gets at least that one.
- `Microsoft.Extensions.Options` has a minimum on the modern targets only, because Native AOT needs it.
- `Microsoft.Extensions.DependencyInjection.Abstractions` has one on the modern targets only. On `netstandard2.0` the other packages bring it: 8.0.0 on .NET 8 and .NET 9, where Setup requires that, and 3.1.32 elsewhere. A lower version of our own would fail the restore of a .NET 8 or .NET 9 application with `NU1605`. CI installs the packed packages into a project for each of these frameworks ([`Install`](../../tests/LocalStack.Client.PackageConsumer.Tests/Install/Install.csproj)).
- On `net11.0` the package names fewer `Microsoft.Extensions` packages than on `net10.0`, because the SDK leaves out what the .NET 11 runtime brings itself.
- The canary track (`AwsSetupTrack=latest`) leaves the minimums out, because the newest Setup can require more than they allow.
- Both packages compile against their minimums. The tests run on the pinned versions and, in the canary, on the newest. No test runs with exactly the minimums, because the AWS service packages that the tests use ask for a newer `AWSSDK.Core`. That holds for the [package consumer project](../../tests/LocalStack.Client.PackageConsumer.Tests/) too.

## Native AOT and trimming

Both packages support Native AOT and trimming on `net10.0` and `net11.0` with the same calls as under JIT, without a trim or AOT warning and without a suppression. This is a statement about LocalStack.NET's own code; the AWS SDK and an emulator have their own.

- **The generic interface calls** use the static factories of AWS SDK v4. They need no generator and work in F# and Visual Basic. `ForcePathStyle` is set through an [`UnsafeAccessor`](../../src/LocalStack.Client/Utils/S3ForcePathStyle.cs).
- **The `Type` calls, the implementation calls and `ISessionReflection`** use the registry that the [source generator](../../src/LocalStack.Client.Generators/AwsRegistryGenerator.cs) fills. It ships in Core, and its [`buildTransitive` target](../../src/LocalStack.Client/buildTransitive/LocalStack.Client.targets) turns it on in C# projects for .NET 10 and later, also when they reference only Extensions.
- **Everything else** uses reflection, under JIT only: `Type` calls in F# and Visual Basic, assemblies that are loaded at run time, private or generic clients, and unusual constructors or properties. [`ReflectionFallback.IsSupported`](../../src/LocalStack.Client/Utils/ReflectionFallback.cs) is a feature guard, so the trimmer and the AOT compiler remove that code.

Without the fallback, a type that the registry does not know behaves like this:

| Operation | Result |
| --- | --- |
| Read the service metadata | `InvalidOperationException` ("Invalid service type ...") |
| Create the configuration | `InvalidOperationException` ("Sequence contains no matching element") |
| Set S3 path style | Works for the configuration of `AWSSDK.S3`; returns `false` for every other one |
| Change the region | As under JIT: `AuthenticationRegion` for a client with a `ServiceURL`, else `ClientConfig.RegionEndpoint` |
| Find the client of an interface | Not found: `AmazonClientException` |
| Create the client of an implementation type | `NotSupportedException` |

A Native AOT publish of an application without `AWSSDK.S3` prints that the S3 bucket-region handler "will always throw because: Failed to load assembly 'AWSSDK.S3'". This is information: without an S3 client nothing calls the handler.

[`LocalStack.Client.NativeAot.Tests`](../../tests/LocalStack.Client.NativeAot.Tests/) proves these paths as a published executable on Windows and Linux. The [quality gates](../engineering/quality-gates.md) own how it runs, and [ADR 0004](../adr/0004-native-aot-preserves-existing-consumer-code.md) owns the decision.

## Consumer README and release channels

The [root README](../../README.md) is also the README of both packages.

| Channel | What it gets | From |
| --- | --- | --- |
| GitHub Packages | `X.Y.Z-preview.<date>.<sha>` | A push to `release/**` |
| GitHub Packages | `X.Y.Z-nightly.<date>.<sha>` | A push to the default branch |
| GitHub Packages | The name of the branch as label | A pull request from a `feature/*` branch |
| NuGet.org | The release | The [publication workflow](../../.github/workflows/publish-nuget.yml), started by hand, with a short-lived key |

The [CI workflow](../../.github/workflows/ci-cd.yml) publishes to GitHub Packages only after all its other jobs succeeded. The [AWS SDK canary](../engineering/quality-gates.md#the-aws-sdk-canary) publishes nothing. A workflow says what should happen; the feed says what is published.

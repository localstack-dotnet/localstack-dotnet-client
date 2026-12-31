# LocalStack.NET

[![LocalStack.Client](https://img.shields.io/endpoint?url=https%3A%2F%2Fapi.localstackfor.net%2Fbadges%2Fpackages%2Fnuget%2FLocalStack.Client&label=LocalStack.Client)](https://www.nuget.org/packages/LocalStack.Client/) [![LocalStack.Client.Extensions](https://img.shields.io/endpoint?url=https%3A%2F%2Fapi.localstackfor.net%2Fbadges%2Fpackages%2Fnuget%2FLocalStack.Client.Extensions&label=LocalStack.Client.Extensions)](https://www.nuget.org/packages/LocalStack.Client.Extensions/) [![Downloads](https://img.shields.io/nuget/dt/LocalStack.Client)](https://www.nuget.org/packages/LocalStack.Client/) [![CI/CD Pipeline](https://github.com/localstack-dotnet/localstack-dotnet-client/actions/workflows/ci-cd.yml/badge.svg)](https://github.com/localstack-dotnet/localstack-dotnet-client/actions/workflows/ci-cd.yml) [![Security](https://github.com/localstack-dotnet/localstack-dotnet-client/actions/workflows/github-code-scanning/codeql/badge.svg)](https://github.com/localstack-dotnet/localstack-dotnet-client/actions/workflows/github-code-scanning/codeql) [![Linux Tests](https://img.shields.io/endpoint?url=https%3A%2F%2Fapi.localstackfor.net%2Fbadges%2Ftests%2Flinux%2Flocalstack-dotnet%2Flocalstack-dotnet-client%2Fmaster&label=Linux%20tests)](https://api.localstackfor.net/redirect/test-results/linux/localstack-dotnet/localstack-dotnet-client/master) [![Windows Tests](https://img.shields.io/endpoint?url=https%3A%2F%2Fapi.localstackfor.net%2Fbadges%2Ftests%2Fwindows%2Flocalstack-dotnet%2Flocalstack-dotnet-client%2Fmaster&label=Windows%20tests)](https://api.localstackfor.net/redirect/test-results/windows/localstack-dotnet/localstack-dotnet-client/master) [![macOS Tests](https://img.shields.io/endpoint?url=https%3A%2F%2Fapi.localstackfor.net%2Fbadges%2Ftests%2Fmacos%2Flocalstack-dotnet%2Flocalstack-dotnet-client%2Fmaster&label=macOS%20tests)](https://api.localstackfor.net/redirect/test-results/macos/localstack-dotnet/localstack-dotnet-client/master)

![LocalStack](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/assets/localstack-dotnet.png?raw=true)

[LocalStack](https://github.com/localstack/localstack) is a local AWS cloud emulator. LocalStack.NET wires AWS SDK for .NET v4 clients to LocalStack and lets you switch between LocalStack and real AWS with one configuration setting. LocalStack's [.NET guide](https://docs.localstack.cloud/aws/connecting/aws-sdks/dotnet/) lists LocalStack.NET as an alternative to configuring endpoints by hand.

## Features

- Create LocalStack-configured AWS clients without manual endpoint code.
- Register clients through dependency injection with APIs that mirror `AWSSDK.Extensions.NETCore.Setup`.
- Switch client creation between LocalStack and AWS with `LocalStack:UseLocalStack`.
- Use Native AOT and trimming on `net10.0` and `net11.0` without changing consumer code.
- Run on .NET Framework 4.7.2 and later, and on other `netstandard2.0` runtimes.

## Packages

| Package | Use it when | NuGet link | Preview |
| --- | --- | --- | --- |
| `LocalStack.Client` (Core) | You create clients directly through a session. | [Core](https://www.nuget.org/packages/LocalStack.Client/) | [![GitHub Packages](https://img.shields.io/endpoint?url=https%3A%2F%2Fapi.localstackfor.net%2Fbadges%2Fpackages%2Fgithub%2Flocalstack-dotnet%2FLocalStack.Client%3Fprerelease%3Dtrue&label=preview)](https://github.com/localstack-dotnet/localstack-dotnet-client/pkgs/nuget/LocalStack.Client) |
| `LocalStack.Client.Extensions` (Extensions) | You use .NET configuration and dependency injection. | [Extensions](https://www.nuget.org/packages/LocalStack.Client.Extensions/) | [![GitHub Packages](https://img.shields.io/endpoint?url=https%3A%2F%2Fapi.localstackfor.net%2Fbadges%2Fpackages%2Fgithub%2Flocalstack-dotnet%2FLocalStack.Client.Extensions%3Fprerelease%3Dtrue&label=preview)](https://github.com/localstack-dotnet/localstack-dotnet-client/pkgs/nuget/LocalStack.Client.Extensions) |

Install one package, plus the AWS SDK v4 service packages your app uses (for example, `AWSSDK.S3`). Extensions already depends on Core.

```bash
dotnet add package LocalStack.Client.Extensions   # configuration and dependency injection
dotnet add package LocalStack.Client              # Core only
```

### Prerelease builds

Development builds are published to GitHub Packages at the feed shown below.
Previews of the next release come from the `release/*` branches as `X.Y.Z-preview.*`, and nightlies from the default branch as `X.Y.Z-nightly.*`.
Authentication requires a GitHub personal access token with `read:packages` permission.
Replace the username and token placeholders below with your GitHub credentials.

```bash
dotnet nuget add source https://nuget.pkg.github.com/localstack-dotnet/index.json \
  --name github-localstack --username YOUR_GITHUB_USERNAME --password YOUR_GITHUB_TOKEN \
  --store-password-in-clear-text
dotnet add package LocalStack.Client.Extensions --prerelease --source github-localstack
```

## Supported frameworks

| TFM | Core | Extensions | Native AOT |
| --- | --- | --- | --- |
| `netstandard2.0` | Yes | Yes | No |
| `net472` | Yes (.NET Framework 4.7.2+) | Uses `netstandard2.0` | No |
| `net10.0` | Yes | Yes | Yes |
| `net11.0` | Yes | Yes | Yes |

.NET 8 and .NET 9 apps use both packages' `netstandard2.0` assets under JIT, without Native AOT; both runtimes reached [end of support](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) on November 10, 2026.

## Prerequisites

Start the AWS emulator separately. For LocalStack with Docker or docker-compose, follow the [installation guide](https://docs.localstack.cloud/aws/getting-started/installation/).

From 2026.03.0 on, every LocalStack for AWS image (including `localstack/localstack:latest`) needs `LOCALSTACK_AUTH_TOKEN`, even on the Hobby plan, which is free for non-commercial use.
The token belongs to the container: LocalStack.NET does not read it, and it is not an AWS credential.
`localstack/localstack:4.14.0` is the last image that starts without a token; it receives no further updates.
See the official [auth-token documentation](https://docs.localstack.cloud/aws/getting-started/auth-token/) and [CI guidance](https://docs.localstack.cloud/aws/ci-pipelines/).

## Emulators

CI runs [shared functional scenarios](https://github.com/localstack-dotnet/localstack-dotnet-client/tree/master/tests/LocalStack.Client.Functional.Tests/Scenarios) against current and legacy LocalStack and Floci for AWS. They cover selected S3, SQS, SNS, DynamoDB, SNS-to-SQS and CloudFormation operations.

A client can be created for every service that the AWS SDK for .NET has a client for. The [service matrix](https://github.com/localstack-dotnet/aws-service-ledger/blob/v1.1.0/generated/service-catalog.md) shows which services LocalStack and Floci list. "Listed" does not mean that every operation works.

For Floci, keep `LocalStack:UseLocalStack` enabled and supply the emulator address using [configuration](#configuration) or the [AWS-standard endpoint](#endpoint-precedence). No vendor selector or LocalStack activation token is needed for Floci. Use the host and port reachable from the application. `UseLocalStack=false` selects ordinary AWS client creation; it does not select Floci.

## Quick start

In a minimal-hosting `Program.cs`, register LocalStack and your AWS service interfaces:

```csharp
using Amazon.S3;
using LocalStack.Client.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddLocalStack(builder.Configuration);
builder.Services.AddDefaultAWSOptions(builder.Configuration.GetAWSOptions());
builder.Services.AddAwsService<IAmazonS3>();

var app = builder.Build();
app.Run();
```

`appsettings.Development.json` selects LocalStack:

```json
{
  "LocalStack": {
    "UseLocalStack": true,
    "Session": {
      "RegionName": "eu-central-1"
    },
    "Config": {
      "LocalStackHost": "localhost.localstack.cloud",
      "EdgePort": 4566
    }
  }
}
```

`appsettings.Production.json` selects the ordinary AWS SDK factory:

```json
{
  "LocalStack": {
    "UseLocalStack": false
  },
  "AWS": {
    "Profile": "<your aws profile>",
    "Region": "eu-central-1"
  }
}
```

## Configuration

| Key | Default |
| --- | --- |
| `LocalStack:UseLocalStack` | `false` |
| `LocalStack:Session:AwsAccessKeyId` | `accessKey` |
| `LocalStack:Session:AwsAccessKey` | `secretKey` |
| `LocalStack:Session:AwsSessionToken` | `token` |
| `LocalStack:Session:RegionName` | `us-east-1` |
| `LocalStack:Config:LocalStackHost` | `localhost.localstack.cloud` |
| `LocalStack:Config:UseSsl` | `false` (see [HTTPS and certificate trust](#https-and-certificate-trust)) |
| `LocalStack:Config:EdgePort` | `4566` |
| `LocalStack:Config:UseServiceUrl` | `false` (see [endpoint precedence](#endpoint-precedence)) |

LocalStack does not validate the dummy session credentials.
When `UseLocalStack` is `false`, the ordinary `AWS` section and `AddDefaultAWSOptions(configuration.GetAWSOptions())` from `AWSSDK.Extensions.NETCore.Setup` apply.

## Registering clients

With `UseLocalStack: true`, every registered client gets the session credentials (dummy values by default) and S3 path-style addressing, and its endpoint follows the [endpoint precedence](#endpoint-precedence).

`AddAwsService<TService>` and `TryAddAwsService<TService>` accept these arguments:

- `(ServiceLifetime lifetime = ServiceLifetime.Singleton)`
- `(AWSOptions? options, ServiceLifetime lifetime = ServiceLifetime.Singleton)`
- `(Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)`
- `(AWSOptions? options, Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)`

On .NET 10 and 11, `AddKeyedAwsService<TService>` and `TryAddKeyedAwsService<TService>` take `object? serviceKey` first, then the same arguments. `TryAdd` skips an existing registration for the same service type and key. A null key is unkeyed. `AddAWSServiceLocalStack` and `TryAddAWSServiceLocalStack` remain aliases for the first two forms only.

`AddDefaultAwsOptions` and `TryAddDefaultAwsOptions` accept an `AWSOptions` instance (with no lifetime parameter) or a `Func<IServiceProvider, AWSOptions>` factory with an optional lifetime (singleton by default).

**The callback** gets the configuration of the client once, before the client is created. Use it for timeouts, retries and similar settings:

```csharp
builder.Services.AddAwsService<IAmazonS3>((config, _) => config.Timeout = TimeSpan.FromSeconds(30));
```

- With `UseLocalStack: true`, `AWSOptions` are ignored, a change to the endpoint, the proxy or the signing region throws `MisconfiguredClientException`, and S3 path style stays on. Your own `ISession` must implement `IConfigurableSession` to accept callbacks.
- With `UseLocalStack: false`, the options are applied before the callback, and the AWS SDK creates the client without your own `IAwsClientFactoryWrapper`.
- Without dependency injection, cast the session to `IConfigurableSession` and pass an `Action<ClientConfig>` to a creation method.

**C# 12 or earlier:** both `AddAwsService` and `TryAddAwsService` can be ambiguous with `(null)`, `(null, lifetime)` or `(default, lifetime)`. Use `options: null` or omit the options argument; naming only `lifetime` is insufficient. The same applies after a service key.

**Visual Basic:** importing `Microsoft.Extensions.DependencyInjection` makes AWS Setup's extensions clash with LocalStack's because Setup's registration extensions live in that namespace, so an ordinary `AddAwsService(Of IAmazonS3)()` call reports BC30521. The unqualified class name `ServiceCollectionExtensions` is also ambiguous with DI's class of the same name (BC30561). Call the class explicitly, for example `LocalStack.Client.Extensions.ServiceCollectionExtensions.AddKeyedAwsService(Of IAmazonS3)(services, "files")`.

## Endpoint precedence

The library chooses the endpoint separately for each client it builds, in this order:

1. **An AWS-standard endpoint wins.** When the AWS SDK resolves one for the client, the client uses that `ServiceURL`, and the library sets no proxy. The SDK reads `AWS_ENDPOINT_URL_<SERVICE>`, then `AWS_ENDPOINT_URL`, then the active profile's service-specific or global `endpoint_url`, and honors `AWS_IGNORE_CONFIGURED_ENDPOINT_URLS`.
2. **Otherwise, `LocalStack:Config:UseServiceUrl: true` or `LocalStack:Config:UseSsl: true`** gives the client the configured emulator URL as its `ServiceURL`, and it connects directly. `UseSsl: true` selects HTTPS.
3. **Otherwise, a client whose configuration does not accept a region gets the service URL automatically.** These are data-plane clients: today IoT Data Plane, IoT Jobs Data Plane and MediaStore Data.
4. **Otherwise**, the client keeps `RegionEndpoint` and reaches the configured LocalStack endpoint through the HTTP proxy. An S3 request names the emulator in this mode too, without FIPS and dual-stack. A request to any other service names the AWS host.

A `ServiceURL` from one of the first three is called an explicit endpoint below. Because the choice is made per client, `AWS_ENDPOINT_URL_S3` alone moves only S3 clients. An empty variable names no endpoint: the client continues with the second step, and an empty `AWS_ENDPOINT_URL_<SERVICE>` also hides `AWS_ENDPOINT_URL` for its service. To turn on the service URL for all of them:

```json
{ "LocalStack": { "UseLocalStack": true, "Config": { "UseServiceUrl": true } } }
```

**Region and credentials** come from the library's configuration. Every client signs for the region in `LocalStack:Session:RegionName`: a client with a `ServiceURL` signs through `AuthenticationRegion`, and a proxy-mode client through `RegionEndpoint`. `AWS_REGION` and a profile's region are not used for signing while `RegionName` is set. The one exception is a `RegionName` set to blank, which only `UseServiceUrl: true` accepts: the library then sets no signing region, and the AWS SDK's own fallback applies. A profile's keys never replace the session credentials.
A non-blank `RegionName` must be a valid region name in every mode. An unknown name such as `my-region` is accepted, but a name that is not a valid host label, such as `bad_region`, throws `AmazonClientException` when the client is created.
With an explicit endpoint, S3 `PutBucket` and `DeleteBucket` requests that do not choose a region themselves also use `RegionName`, as they do in proxy mode: the bucket is created in that region (no location constraint for `us-east-1`, `EU` for `eu-west-1`), and `AWS_REGION` does not change it.
A client with a `ServiceURL` also has host-prefix injection, FIPS and dual-stack turned off, because AWS's endpoint rules reject FIPS or dual-stack combined with a custom endpoint.

**Changing the region after creation.** `ISessionReflection.SetClientRegion` keeps every client on its endpoint. A client with an explicit endpoint keeps its `ServiceURL` and signs for the new region; a proxy-mode client gets the new `RegionEndpoint` and keeps its proxy. Do not assign `Config.RegionEndpoint` yourself on a client with an explicit endpoint: the AWS SDK then clears its `ServiceURL`, and the client targets the regional AWS host instead of the emulator, with no proxy. Use `SetClientRegion`, or set the region before the client is created, through `LocalStack:Session:RegionName`.

**Behind a company proxy.** In default proxy mode and with the library's own service URL (steps 2 to 4), the requests go to the configured emulator, whatever `HTTP_PROXY` or the system settings say. .NET Framework is the exception for the service URL: there a proxy of the machine can get them. A client with an AWS-standard endpoint uses [.NET's default proxy](https://learn.microsoft.com/dotnet/fundamentals/networking/http/httpclient#use-a-global-default-proxy), like every `HttpClient`, because that endpoint can be a remote host. When it is your emulator, name its host in `NO_PROXY`, for example `NO_PROXY=localhost,127.0.0.1,localhost.localstack.cloud`. On .NET Framework, loopback addresses normally bypass that proxy. For another emulator hostname, such as `localhost.localstack.cloud`, add the lowercase hostname to `NO_PROXY` if you use `HTTP_PROXY` or `HTTPS_PROXY`. If Windows supplies the proxy, add the hostname to its exceptions too. An `HttpClientFactory` of your own decides about the proxy itself.

**Presigned S3 URLs.** Presigning is a local computation and never passes through the proxy. In every mode the URL of a client that the library builds points at the emulator, or at the AWS-standard endpoint of the client, and uses `RegionName` as the credential scope. A URL of `S3Link` names AWS, because the AWS SDK builds that client.
`GetPreSignedUrlRequest.Protocol` defaults to HTTPS, whatever the endpoint's scheme. Set `Protocol = Protocol.HTTP` for an HTTP endpoint.

With `UseLocalStack: false`, none of this applies: the AWS SDK's settings behave exactly as they do without the library.

### HTTPS and certificate trust

Proxy mode carries HTTP only. When no AWS-standard endpoint applies, `UseSsl: true` connects directly to the configured emulator over HTTPS. The emulator needs a TLS listener and a certificate that covers `LocalStackHost` and is trusted by the client process.

- **LocalStack** serves a publicly trusted certificate for `localhost.localstack.cloud` when it can download one. Offline, LocalStack 4.14.0 generates a self-signed certificate on each start. Trust the certificate for that run and use a host name it covers.
- **Floci** needs `FLOCI_TLS_ENABLED=true` and `FLOCI_HOSTNAME` set to the name your client uses. Trust the CA served at `/_floci/ca.pem`.
- **Trust store.** Use the client process's trust store. `AWS_CA_BUNDLE` is available starting in `AWSSDK.Core` 4.1.1, above the packages' declared minimums. It applies to AWS SDK clients only. An HTTP client that consumes a presigned URL needs its own certificate trust.

## Using LocalStack.Client without dependency injection

Create a session with `SessionStandalone` and choose an implementation-based or interface-based client:

```csharp
using Amazon.S3;
using LocalStack.Client;
using LocalStack.Client.Options;

var session = SessionStandalone.Init()
    .WithSessionOptions(new SessionOptions())
    .WithConfigurationOptions(new ConfigOptions())
    .Create();

using var s3 = session.CreateClientByImplementation<AmazonS3Client>();
using var s3ByInterface = session.CreateClientByInterface<IAmazonS3>();
```

The `Type`-based overloads are `CreateClientByImplementation(Type implType)` and `CreateClientByInterface(Type serviceInterfaceType)`.
For service-URL mode, pass `new ConfigOptions(localStackHost, useSsl, edgePort, useServiceUrl: true)`.

## Native AOT and trimming

On `net10.0` and `net11.0`, both packages support Native AOT and trimming without a change to your code and without a trim or AOT warning. This covers the clients of the AWS SDK and your own clients that follow the SDK's shape. The overloads that take a `Type` need a C# project, because a source generator serves them; in F# and Visual Basic use `AddAwsService<TService>` or `CreateClientByInterface<TClient>()`. `CreateClientByImplementation<TClient>()` needs the generator too. This is a statement about LocalStack.NET; the AWS SDK has its own. See [platform and packaging](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/docs/architecture/platform-and-packaging.md#native-aot-and-trimming) for the exact boundary.

## Versions and support

4.x is the supported line; 3.x gets no more fixes. The [security policy](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/.github/SECURITY.md) says what that means, and the [changelog](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/CHANGELOG.md) says how to move from 3.0.

**Which .NET.** Both packages have a build of their own for .NET 10 and .NET 11, and `LocalStack.Client` has one for .NET Framework 4.7.2 and later. Every other application takes the `netstandard2.0` build: .NET 8 and .NET 9, and .NET Framework with `LocalStack.Client.Extensions`. That build has no keyed registrations and no Native AOT. Every other call is the same.

**When a .NET version comes and goes.** A new .NET version gets a build of its own in the first minor version of the packages after its release. When [Microsoft ends the support](https://dotnet.microsoft.com/platform/support/policy) of a .NET version, its build stays until the next major version of the packages. After that your application goes on with the `netstandard2.0` build.

If you pin AWS packages yourself, use at least `AWSSDK.Core` 4.0.102.6 with Core and 4.0.102.11 with Extensions, and `AWSSDK.Extensions.NETCore.Setup` 4.0.102.4; lower pins fail restore with `NU1605`.

## Known issues

- **SNS with LocalStack v3.7.2 through v3.8.1:** SNS operations fail because of a bug in these LocalStack versions ([issue #11652](https://github.com/localstack/localstack/issues/11652)). Use LocalStack v4.0.0 or later, or v3.7.1 if you must stay on its 3.x line.
- **RDS, Neptune and DocumentDB cross-region operations in service-URL mode:** When `UseServiceUrl` or `UseSsl` selects the library's service URL, these operations throw `NullReferenceException` inside the AWS SDK when `SourceRegion` is set and `PreSignedUrl` is not: RDS `CopyDBClusterSnapshot`, `CopyDBSnapshot`, `CreateDBCluster`, `CreateDBInstanceReadReplica` and `StartDBInstanceAutomatedBackupsReplication`, and Neptune and DocumentDB `CopyDBClusterSnapshot` and `CreateDBCluster`. The SDK's presign step reads the client's `RegionEndpoint`, which a service URL clears. Instead, name the emulator with `AWS_ENDPOINT_URL_RDS`, `AWS_ENDPOINT_URL_NEPTUNE` or `AWS_ENDPOINT_URL_DOCDB`, which keeps the region and presigns for the emulator; or use default proxy mode, whose presigned URL names the AWS host; or set `PreSignedUrl` yourself.
- **S3 `PutBucket` with your own `LocationConstraint` and an ambient region:** When a request sets `PutBucketConfiguration.LocationConstraint` and `AWS_REGION` (or the profile) names a region other than `us-east-1`, the AWS SDK also adds that ambient region, so the request carries two `LocationConstraint` elements. The library leaves such a request to the SDK, so plain SDK clients behave the same. Set `BucketRegionName` instead of `PutBucketConfiguration.LocationConstraint`.
- **Clients that the AWS SDK creates from another client:** The SDK copies the proxy to such a client, but not the `ServiceURL`. With an explicit endpoint, the SNS and SQS clients of a Glacier download and the S3 client of `S3Link` therefore target AWS. Use the default proxy mode, or name the emulator with `AWS_ENDPOINT_URL`.
- **Services that accept only a token:** The library gives a client no token, so that a developer's own sign-in never leaves the machine. Calls to CodeCatalyst and Account Access Runtime therefore throw. For an emulator with HTTPS, set `AWSTokenProvider` to a token of your choice in the [callback](#registering-clients).
- **AWS Signin with an explicit endpoint:** The AWS SDK ignores `ServiceURL` for ten operations of `AWSSDK.Signin`, such as `ListSessions`, so with `UseServiceUrl`, `UseSsl` or an AWS-standard endpoint these requests leave the emulator for AWS. Use the default proxy mode for this service.
- **S3 can still ask AWS about a bucket in rare cases:** After an error 400, and for `HeadBucket` also 301 or 308, the AWS SDK asks real AWS for the region of the bucket when the request names an AWS host. It sends a signed `HEAD` request over plain HTTP to `<bucket>.s3.us-east-1.amazonaws.com`, past the emulator. That request has the bucket name, an access key ID and, if there is one, the session token, never the secret key. The S3 requests of the library name the emulator, so this remains only where something else brings an AWS host back. Examples are `GlobalEndpoints.Provider` set by your application, a 307 of the emulator to an AWS host, and the S3 client that `S3Link` of `AWSSDK.DynamoDBv2` creates for itself.
- **An old `AWSSDK.S3` can sign with the credentials of your machine:** Together with `AWSSDK.Core` 4.0.0.23 or later, `AWSSDK.S3` before 4.0.6.8 does not always see the credentials that a client was given. It then takes the ones that the AWS SDK finds in the environment. `LocalStack.Client` 3.0.0 always brings such a Core. There it concerns presigned URLs, which name AWS in the default mode (S3 4.0.0 to 4.0.6.5), and the question about the region of a bucket (S3 4.0.0 to 4.0.6.7). From 4.0 on it concerns only the rare questions of the entry above and the presigned URLs of `S3Link`, with the same versions. The signed address shows the access key ID and, if there is one, the session token, never the secret key. Update `AWSSDK.S3` to 4.0.6.8 or later.
- **S3 Express directory buckets and access points in default proxy mode:** The library does not support them. The AWS SDK puts the name of the bucket or the access point before the host name of the emulator, and its session authentication for S3 Express accepts only an AWS host. For a Multi-Region Access Point the SDK ignores the address of the emulator and names an AWS host.

## Contributing

See the [contribution guide](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/.github/CONTRIBUTING.md) for build, sandbox, and test instructions. Ask questions and share ideas in [Discussions](https://github.com/localstack-dotnet/localstack-dotnet-client/discussions).

## Changelog

Read the [changelog](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/CHANGELOG.md) for changes in each release.

## License

LocalStack.NET uses the [MIT License](https://github.com/localstack-dotnet/localstack-dotnet-client/blob/master/LICENSE).

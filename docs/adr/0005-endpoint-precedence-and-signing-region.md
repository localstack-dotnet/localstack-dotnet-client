# AWS standard endpoint settings win for the endpoint; the signing region stays with the Client

Date: 2026-12-31

When the AWS SDK resolves a standard endpoint for a client that the library builds, that client uses it and gets no proxy. Otherwise the client uses the configured emulator: through its service URL when a setting asks for it or the client accepts no region, else through the HTTP proxy. An S3 request that goes through the proxy names the emulator as well. The signing region and the credentials always come from the library's session. Only a `RegionName` set to blank, which needs `UseServiceUrl`, leaves the region to the SDK.

Before this decision two SDK mechanisms ran side by side: the request named one endpoint and the proxy sent it to another, signed for a region that the user had not chosen ([#27](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/27), [#50](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/50)). So endpoint and region are one decision, made for each client.

The [glossary](../../GLOSSARY.md) defines the terms, the [client runtime](../architecture/client-runtime.md#client-creation) says how it works, and the [endpoint reference](../reference/endpoint-behavior.md) lists what a client does for each input.

## Why

- **The standard endpoint wins** because every AWS tool that shares the environment honors it. The library asks the SDK for the result and reads no endpoint variable itself, so the SDK's precedence, and a source that AWS adds later, apply without a copy.
- **The region does not follow the environment.** An endpoint variable expresses the same intent as the library's own endpoint; a region variable does not. With `AWS_REGION` in charge, a shell that happens to export it would sign the requests of every user for another region.
- **The credentials do not follow the environment.** `UseLocalStack=true` means a local emulator, so the keys of a real profile never go there. The same holds for tokens. The SDK prefers a Bedrock API key from the environment to the credentials of a client, and takes the token of a developer's sign-in for services that accept nothing else, so every client gets a token provider without a token.
- **The proxy stays the default** because it has worked for years, and because it keeps `RegionEndpoint` on the client.
- **S3 names the emulator in the default mode.** After an error the SDK asks AWS for the region of a bucket, past the proxy, but only when the request names an AWS host. `ClientConfig.EndpointProvider`, which the SDK documents for an endpoint provider of the user, gives its rules the address of the emulator. The client keeps the proxy and `RegionEndpoint`.
- **HTTPS never uses the proxy.** .NET asks a proxy for a tunnel then, and neither LocalStack nor Floci opens one. Even through a tunnel, TLS would check the certificate of the emulator against the name of the AWS host.
- **The library asks the SDK whether a client accepts a region**, through `ClientConfig.Validate()`. A list of the services that do not would be incomplete with the next one.
- **FIPS, dual-stack and host prefixes are off for an explicit endpoint.** AWS's endpoint rules reject the first two with a custom endpoint, and a prefix changes the host that the user configured.
- **S3 buckets get the library's region.** With a `ServiceURL` the SDK takes the region of a new bucket from the endpoint's host or the environment. AWS calls that intended and recommends `BucketRegionName` in the request ([aws/aws-sdk-net#4608](https://github.com/aws/aws-sdk-net/issues/4608)), so the library sets it.

## Alternatives

| Alternative | Why not |
| --- | --- |
| Remove the proxy and give every client an explicit endpoint | Closes every case, presigned URLs in the default mode included, but changes the default transport of every user and leaves `RegionEndpoint` null on every client |
| Give S3 a `ServiceURL` also in the default mode | Stops the question to AWS too, but clears `RegionEndpoint`: code that reads it fails, and code that assigns it sends its next requests to AWS |
| Put the library's own retry policy around the one of S3 | Also covers a redirect to AWS and an endpoint provider of the application, but needs many times the code and must refuse an application with a retry handler of its own |
| The library's endpoint always wins | Takes away the routing of single services and differs from every other tool in the same environment |
| The library reads `AWS_ENDPOINT_URL*` itself | A copy of a precedence that the SDK owns |
| The region follows the AWS settings as well | A configuration with an endpoint and no region would sign for the profile's region or `us-east-1` without a word |

## Consequences

- **Identical values give identical results.** When the library's configuration and the AWS-standard settings name the same endpoint and region, both client factories reach the same recipient and sign for the same region. The Aspire hosting integration relies on this.
- **Presigned URLs name the emulator in every mode**, except those of `S3Link`, whose client the SDK builds. Presigning never passes through a proxy; it uses the same endpoint rules as a request.
- **An application can take the S3 address away without an error:** with `GlobalEndpoints.Provider`, or with another `EndpointProvider` on a client that exists. Its requests then name AWS again, and the proxy still carries them.
- **The proxy mode relies on the emulator** to answer requests that are addressed to AWS, which are those of every service but S3. LocalStack and Floci do; Floci does not document it.
- **An assignment of `Config.RegionEndpoint` leaves the emulator** when the client has an explicit endpoint, because the SDK's setter clears `ServiceURL`. The library cannot intercept it. `ISessionReflection.SetClientRegion` is the way that keeps the endpoint.
- **Clients that the SDK derives from another client** do not inherit a `ServiceURL` ([`AmazonServiceClient.CloneConfig`](https://github.com/aws/aws-sdk-net/blob/4.1.5.0/sdk/src/Core/Amazon.Runtime/AmazonServiceClient.cs)). They reach the emulator from proxy mode, or when `AWS_ENDPOINT_URL*` names it.
- **The S3 handler uses SDK internals:** the customizer registry in `Amazon.Runtime.Internal`, which is one for the process. The AWS SDK canary runs the handler against the newest SDK. An application without `AWSSDK.S3` never loads it.

**Removal condition:** `DeleteBucket` signed for the wrong region as an SDK bug until `AWSSDK.S3` 4.1.3.1. The handler's `DeleteBucket` case goes when the package can require that version. The `PutBucket` case stays.

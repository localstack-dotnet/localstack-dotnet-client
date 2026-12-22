# Quality gates and safe commands

Date: 2026-12-23

A command's success is evidence only for the projects, target frameworks and dependencies it ran. The [workflow YAML](../../.github/workflows/) owns the CI triggers. The [project files](../../tests/) and [Cake tasks](../../build/LocalStack.Build/CakeTasks/) own the runner mechanics.

## Completion gate

A change is complete when every step below passes for its revision and the full diff was [reviewed](slop-review.md). Run the steps from the repository root, in this order. On Windows use `./build.ps1`:

```sh
./build.sh --target check-source
./build.sh --target check-format
./build.sh --target build
./build.sh --target tests --exclusive
```

| Step | What it checks |
| --- | --- |
| `check-source` | Slopwatch: skipped tests, new suppressions, empty catches and similar |
| `check-format` | Encoding, line endings, whitespace, import order and code style |
| `build` | The analyzers on every target framework, with 0 warnings |
| `tests` | The tests that need no container |

To fix what `check-format` reports, run its two passes yourself, then review the diff:

```sh
dotnet format whitespace LocalStack.slnx
dotnet format style LocalStack.slnx --severity warn
```

Then run what the diff needs in addition:

- **Client creation, endpoints, signing or emulator behavior:** the [functional tests](#functional-tests).
- **Source generator, trimming or packaging:** the [Native AOT tests and the package consumer](#native-aot-tests-and-package-consumer), in CI.
- **Registration overloads:** the [call-site checks](#checks-for-a-kind-of-change).

A documentation-only change needs none of the commands. Render the changed pages, check links and anchors, and run any command that the change adds or edits.

Report the revision, the commands, the target frameworks, the results, and every test that did not run.

## Analyzer policy

- [`Directory.Build.props`](../../Directory.Build.props) turns on every .NET analyzer rule and nullable analysis. Warnings from the compiler, the analyzers, NuGet and MSBuild break the build. This includes the Cake project.
- `AnalysisLevel` is a number, so a new major SDK does not bring its new rules along. Raise it in its own change.
- [`Directory.Packages.props`](../../Directory.Packages.props) owns the analyzer versions.
- [`.editorconfig`](../../.editorconfig) owns style, rule severity and every rule that is off, each with its reason. A new entry of that kind is a [suppression](slop-review.md#suppression-policy).
- `CA2007`, `MA0004` and `VSTHRD111` require `ConfigureAwait(false)` in `src/` and `build/`.
- The build writes the XML documentation file so that the compiler checks references in comments and unused usings. The packages do not contain that file.
- The [package consumer](../../tests/LocalStack.Client.PackageConsumer.Tests/) is outside all of this, because it builds as a user's project does.

The [`NuGetAuditMode`](../../Directory.Build.props) setting is `all`, so restore audits transitive packages in every project and target framework, and a finding fails the restore. `dotnet list package --vulnerable --include-transitive` can report vulnerable packages and still exit with code 0. Read its report instead of its exit code.

## Test layers

The test projects use xUnit v3 on Microsoft.Testing.Platform (MTP), and Cake Frosting build tasks run them ([ADR 0007](../adr/0007-xunit-v3-on-microsoft-testing-platform.md)).

| Test layer | What it checks | Needs a container |
| --- | --- | --- |
| Core and Extensions unit tests | Configuration, session and DI behavior | No |
| Integration tests | Construction and configuration of clients for many services | No |
| [AWS SDK endpoint contract](#aws-sdk-endpoint-contract) | How the AWS SDK alone resolves an endpoint | No |
| [S3 bucket-region contract](#s3-bucket-region-contract) | The AWS SDK internals that the S3 region handler uses | No |
| [3.0 to 3.1 comparison](#30-to-31-comparison) | Every everyday 3.0 usage against both versions | No |
| [Shared functional scenarios](#shared-functional-scenario-matrix) | Selected operations on each emulator | Yes |
| [Identical dual configuration](#identical-dual-configuration) | The AWS-standard endpoint and the Client's setting together | Yes |
| [Endpoint precedence](#endpoint-precedence) | Which endpoint wins, in twelve cases | Yes |
| [Native AOT tests](#native-aot-tests-and-package-consumer) | Registration and creation without runtime reflection | Live cases only |

### AWS SDK endpoint contract

Part of the Integration tests. It checks the AWS SDK without `Session`. The [endpoint precedence](../adr/0005-endpoint-precedence-and-signing-region.md) relies on it.

- It covers how a plain `AmazonS3Config` or `AmazonIotDataConfig` resolves `ServiceURL` from `AWS_ENDPOINT_URL_<SERVICE>`, `AWS_ENDPOINT_URL`, profile endpoints and the ignore switches, including an empty value.
- `EndpointReadOrderContractTests` adds the read order. A plain configuration keeps an AWS-standard endpoint, unless its `ServiceURL` is read before the constructor with no explicit region (row B). Every library creation path keeps it through the constructor, checked on the endpoint that the client resolves.
- A failing row B means that the SDK changed how it preserves a lazily resolved endpoint. Recheck the read order in `Session.ApplyEndpoint`.
- A failing library row means that a creation path can drop the endpoint and send requests to AWS.

The assembly fixture pins the SDK profile defaults to temporary files and disables ambient endpoint settings for ordinary client creation tests. The endpoint contract cases clear that SDK switch, isolate the endpoint settings in a collection that never runs in parallel, and restore the process variables. The scheduled AWS SDK canary runs these tests against the newest SDK.

### S3 bucket-region contract

Part of the Integration tests. It covers every AWS SDK internal that the S3 bucket-region handler ([ADR 0005](../adr/0005-endpoint-precedence-and-signing-region.md)) relies on:

- each `AWSSDK.S3` request member by type, name and signature
- the S3 client type name and the shipped accessors
- the pipeline order ahead of `AmazonS3PreMarshallHandler`
- the SDK rules that the handler leans on, and its removal condition

Each failure names the internal that moved. Requests stop after signing. Process variables change only inside a collection that never runs in parallel, and are restored. The scheduled AWS SDK canary runs these tests.

### 3.0 to 3.1 comparison

[`LocalStack.Client.Compatibility.Tests`](../../tests/LocalStack.Client.Compatibility.Tests/) compares the published `LocalStack.Client` and `LocalStack.Client.Extensions` 3.0.0 packages with this source. They may differ only as the [endpoint behavior table](../reference/endpoint-behavior.md) says. [`expected-differences.json`](../../tests/LocalStack.Client.Compatibility.Tests/expected-differences.json) lists the intended differences for each row of that table.

Two console harnesses under [`tests/compat`](../../tests/compat/), one per library version, run the same [scenario file](../../tests/compat/scenarios.json):

- **Creation:** every 3.0.0 catalog service on every creation path, in proxy and service-URL mode. The paths are `Session` by interface and by implementation, `SessionStandalone`, and `AddLocalStack` with `UseLocalStack` true and false.
- **Special cases:** region, `UseSsl`, `SetClientRegion`, a direct `RegionEndpoint` assignment, S3 presign, path-style and bucket cases, and the three data-plane clients.

Each harness records the client configuration and the resolved endpoint. For S3, SNS, SQS, DynamoDB, Lambda, RDS and the three data-plane clients it also records the signed request with its target, credential scope and S3 location constraint. The catalog-wide scenarios do not compare signing. They compare `AuthenticationRegion` and `RegionEndpoint`, which decide it.

**Isolation.** Each harness stops every request before the SDK's HTTP handler. An egress guard behind the capture stops anything the capture missed. The harness then fails with exit code 4 and names the affected scenarios, so a capture failure that both versions share cannot compare equal. A client-side SDK exception before the request is built, such as B29's, stays an ordinary observation. Each harness starts without inherited `AWS_*` variables, with empty `AWS_CONFIG_FILE` and `AWS_SHARED_CREDENTIALS_FILE` files that are deleted afterwards, with `AWS_EC2_METADATA_DISABLED=true`, and with both telemetry opt-outs. Both harnesses resolve the same AWS SDK packages. The 3.0 one restores the 3.0.0 packages from nuget.org during the normal restore.

**Out of scope.** Rows whose input is an ambient AWS setting: B1 to B3, B5 to B9, B13, B15 to B17 and B26a, the user's own standard endpoint. 3.0 can express a standard endpoint only through those settings. The Integration and functional tests own these rows.

**A failure** names the scenario, its row and the field. Either 3.1 now differs from 3.0.0 in a way the row does not list, or a listed difference no longer happens. Fix the code or `expected-differences.json`, never the comparison ([testing style](testing-style.md#intended-30-to-31-differences)).

**A pass** certifies the 3.1 column of the behavior table, except for pending rows. A row with a `pendingTask` or `pendingResearch` marker pins today's behavior until its task lands. The run lists the pending rows in the test output, in the TRX file and in `differential-<framework>/summary.md`, which it writes next to the TRX file with the observations of both harnesses.

Cake's `tests` target runs the comparison on `net10.0` everywhere and on `net472` on Windows. On the canary track (`--aws-setup-track latest`) a failure is a warning, because there a difference comes from the floating AWS SDK. The result-file check still applies.

### Shared functional scenario matrix

Each row uses the same scenario bodies and assertions for the legacy LocalStack, current LocalStack, and Floci collection fixtures. Each family also runs as a `*ServiceUrlScenario*` class with `LocalStack:Config:UseServiceUrl` on, so its clients use an explicit endpoint instead of the proxy. This table describes test definitions, not successful runs or general emulator support.

| Scenario family | Shared scope |
| --- | --- |
| S3 | Bucket creation/deletion and object upload, deletion, and listing |
| SQS | FIFO queues configured with a dead-letter redrive policy; create/delete and send/receive |
| SNS | Topic create/delete, publish, and all seven configured-region cases |
| DynamoDB | Table create/delete and records using a global secondary index |
| SNS-to-SQS | Topic, queue, subscription, publish, and received notification |
| CloudFormation | Missing-stack response and stack provisioning with SNS/SQS outputs |

The identical dual-configuration cases also run for each fixture; Floci shares its collection and container with the common scenarios. Backend-only cases belong outside the shared bodies. Report failures individually rather than skipping or relaxing a shared assertion.

### Identical dual configuration

Aspire Hosting 17.0 requires it. DI and `SessionStandalone` clients and a parameterless AWS SDK client read an S3 bucket that was seeded separately. The selected factory and a parameterless SNS client must each create a topic whose ARN names `eu-central-1`.

Each case starts a fresh .NET runtime container on an internal Docker network that it shares only with its emulator. The emulator may keep its normal network for activation. The probe receives only fake AWS credentials, not the platform token. Docker must be able to pull `mcr.microsoft.com/dotnet/runtime:<major>.0` for each tested framework and the pinned Floci image.

The cases cover identical endpoint and region settings, with `AWS_ENDPOINT_URL_S3` absent or equal to `AWS_ENDPOINT_URL`. They say nothing about conflicting inputs or general Floci service support.

### Endpoint precedence

Twelve cases (P1 to P12) for DI and `SessionStandalone` clients: AWS-standard endpoint settings, the `UseServiceUrl` setting, empty and ignored settings, FIPS and dual-stack, with an ambient `AWS_REGION` that must not sign.

- [`LocalStack.Client.EndpointPrecedenceProbe`](../../tests/LocalStack.Client.EndpointPrecedenceProbe/) runs in a container in the same way as the dual-configuration probe. Each container runs its case with the setting off and on. P8 takes the setting from its environment.
- Each case checks the client configuration, which emulator received the S3 and SNS requests, and the region in the SNS topic ARN. P1, P8 and P9 also check the host and credential scope of a presigned URL.
- Emulator A is one of the three shared fixtures. Emulator B is a token-free LocalStack 4.14.0 class fixture on the same probe network.
- The probe seeds both emulators with separately configured clients and checks that its environment holds exactly the inputs of the case. It sends its presigned requests only to an emulator. The default-mode case composes a URL with an AWS host and never sends it.

### Native AOT tests and package consumer

[`LocalStack.Client.NativeAot.Tests`](../../tests/LocalStack.Client.NativeAot.Tests/) is an xUnit v3 AOT executable for `net10.0` and `net11.0`. It covers the original eight service registration overloads, the Core generic and `Type` paths, `SessionStandalone`, the configurable session and proxy protection. Live S3 and SQS cases need `LOCALSTACK_NATIVE_AOT_HOST` and skip without it. Record those skips separately.

[`LocalStack.Client.PackageConsumer.Tests`](../../tests/LocalStack.Client.PackageConsumer.Tests/) builds from the packed libraries, outside the solution and without the repository's build settings. It proves that the generator reaches a user through the package's `buildTransitive` target.

`dotnet test` and Cake do not run these two projects; they set `LocalStackTestRunsAsPublishedExecutable`. Publish them with `dotnet publish` (`PublishAot`) as CI does, then run the published binary.

## Run tests

- [`global.json`](../../global.json) selects the MTP runner, so `dotnet test` takes a project through `--project`. A run that selects no test fails with exit code 8.
- The Cake default target depends on `tests`, and `BuildContext.SkipFunctionalTest` defaults to `true`. The usual build and test scripts therefore **do not run the functional tests**. Do not call an unqualified run “all tests”.
- The Cake `tests` target depends on `build` and runs `dotnet test --no-build` unless `--force-build true` is given. `--exclusive` skips the `build` dependency, so use it only after an explicit `--target build` in the same checkout.
- Each run writes xUnit's TRX report to the project's `TestResults` directory, with the dots of the framework turned into dashes, for example `TestResults/net10-0_results.trx`. The task fails and names the project and framework when `dotnet test` fails or writes no result file, because a zero exit code alone does not show that tests ran.
- Cake passes no crash or hang dump options. MTP needs extensions for them that the test projects do not reference.
- Cake reads target frameworks through MSBuild, so the shared properties in `Directory.Build.props` apply to it too.
- With the .NET 11 SDK, `net472` tests run on Windows only. [Cake](../../build/LocalStack.Build/CakeTasks/TestTask.cs) warns and skips them elsewhere.

> [!WARNING]
> `nuget-prepare-extensions` edits a tracked file: it removes the Extensions project reference and adds a Core package reference. Do not run it as a packaging dry run. An isolated `nuget-pack` task does not call it. The `PreBuild` targets of the library projects also copy the root README and LICENSE into their package folders.

### Functional tests

They need a reachable Docker engine. Testcontainers starts the two LocalStack images and the Floci image that [`TestConstants`](../../tests/LocalStack.Client.Functional.Tests/TestConstants.cs) pins ([image policy](maintenance-playbook.md#3-select-the-image-and-authentication-matrix)).

- **Containers.** [`TestContainers`](../../tests/LocalStack.Client.Functional.Tests/TestContainers.cs) and [`FlociFixture`](../../tests/LocalStack.Client.Functional.Tests/Fixtures/FlociFixture.cs) give each container a unique name. The Testcontainers reaper removes the containers that a run started. Nothing removes other containers.
- **Token.** The scenario classes for the current image carry the xUnit trait `LocalStackAuth=Required`. Their fixture reads `LOCALSTACK_AUTH_TOKEN` from the environment and passes it to the container. When it is missing or blank, those tests fail with a message that names the variable. Set the token only in the environment of the run, never in a tracked file, a command-line argument or a log.
- **Without a token,** exclude those tests with `--filter "LocalStackAuth!=Required"` on `dotnet test`, or `--skipAuthenticatedFunctionalTest true` on the Cake `tests` target, which prints a warning. Report them as not run.

To run one part on one framework, set the filter and repeat with `-f net11.0`:

```sh
dotnet test --project tests/LocalStack.Client.Functional.Tests/LocalStack.Client.Functional.Tests.csproj \
  -c Release -f net10.0 --filter "FullyQualifiedName~IdenticalDualConfiguration"
```

| Filter | Runs |
| --- | --- |
| `FullyQualifiedName~IdenticalDualConfiguration` | The identical dual configuration cases |
| `FullyQualifiedName~EndpointPrecedence` | The endpoint precedence cases |
| `FullyQualifiedName~Floci` | The shared scenarios and the identical configuration cases on Floci, without either LocalStack control |

Append `&LocalStackAuth!=Required` inside the filter to leave out the current image. That image is then untested, even when legacy LocalStack and Floci both ran.

### Requests stay on the emulator

The shared scenarios use the fixture's mapped host endpoint and explicit test credentials. They reject a client that is routed elsewhere before any request. The isolated probes exercise their own configuration contract.

Every AWS SDK client in the functional test process and in both probe executables also goes through [`EmulatorEgressGuard`](../../tests/LocalStack.Client.Functional.Tests/Fixtures/EmulatorEgressGuard.cs), which the SDK's `RuntimePipelineCustomizerRegistry` installs:

- Just before the SDK's HTTP handler, it rejects a request whose target is neither a loopback host nor a registered fixture emulator.
- It lets such a request pass only when the SDK transport's own proxy (`GetWebProxy()`, with no custom `HttpClientFactory`) is a registered fixture emulator.
- It turns off automatic redirects of the transport, so a redirect cannot be followed below the guard.

SDK requests from these processes therefore cannot reach AWS. The guard sees only SDK requests, not other HTTP code. The endpoint precedence probe also checks the host of its own presigned HTTP requests before it sends them.

## Egress checks for the functional tests

The egress checks cover our code and test processes, with emulator-initiated traffic such as licence checks, certificate downloads, and analytics outside their scope.

On Linux, `--functional-egress-check true` runs each functional `dotnet test` under `strace --follow-forks --seccomp-bpf --trace=connect,exit_group`. The Cake target fails on any IP `connect()` outside loopback. A parsed connection or process exit shows that tracing worked. A missing, empty, or unrecognized trace fails the check. The trace includes the test process and its descendants. Docker runs image pulls, emulators, and probes outside that tree. The target checks the trace even when the traced command fails, but never reports a pass on a nonzero exit. It writes the trace to `TestResults/<tfm>_connect.strace` in the functional project. CI uploads the trace when the job fails.

After building, run `./build.sh --target tests --skipFunctionalTest false --functional-egress-check true --exclusive` with `strace` on `PATH`. If `strace` is missing or cannot trace the test process, the check fails with setup guidance. Install `strace` (for example, `sudo apt-get install -y strace` on Ubuntu) and run on a Linux host that permits it to trace child processes. Cake never falls back to an untraced run. Add `--skipAuthenticatedFunctionalTest true` when running without a token. Cake sets both telemetry opt-outs for traced tests and rejects `--force-build` and `--force-restore`, which could introduce NuGet connections into the trace.

To test the check itself on Linux, run `./build.sh --target build`, then `sh build/scripts/test-functional-egress.sh`. The script exercises Cake with a fake `strace` and needs no network, Docker, or credentials. The main Linux CI job runs it after the build and source check.

## Checks for a kind of change

Select the assertion by the [risk of the change](testing-style.md). For code and build changes, report the actual target frameworks, runtime profiles, package inputs and omissions with the revision. A clean `check-source` run does not show that the tests ran.

**Registration.** Compare public signatures, descriptors and behavior with Setup. Then compile representative application calls against the packed assets. Include positional null and default arguments, named options, typed callbacks and the existing aliases. Check C# 12 separately from C# 13 and the contributor compiler, because a reflection comparison cannot detect ambiguous source calls. See [registering clients](../../README.md#registering-clients).

**`AWSSDK.S3`.** It stays pinned on the canary track. For each proposed package change, confirm the version that was resolved and run `S3BucketRegionContractTests` against it. The [removal condition](../adr/0005-endpoint-precedence-and-signing-region.md) needs evidence from the Client's SDK tests; a catalog change alone cannot give it.

## What CI runs

The [main CI workflow](../../.github/workflows/ci-cd.yml) runs on pushes to `master` and `release/**` and on pull requests to `master`, `release/**` and `feature/*`. It ignores Markdown-only changes. The [dependency review](../../.github/workflows/dependency-review.yml) still runs for them, so “all CI skips Markdown” is false. Check the links, source claims and copies of a documentation change yourself.

- **Build & Test** builds and tests on Windows, Linux and macOS. Only the Windows job runs `net472`.
- **The Linux job** also runs `check-source` and `check-format`, and it alone runs the functional tests, with `strace` and the functional egress check.
- **Native AOT Tests** publishes and runs the AOT tests for both frameworks on `windows-latest` (`win-x64`) and `ubuntu-22.04` (`linux-x64`). Linux waits until LocalStack 4.14.0 is healthy and sets `LOCALSTACK_NATIVE_AOT_HOST`. The job then packs both libraries into `artifacts/packages` and publishes the package consumer from them for every modern framework, with a fresh NuGet cache. It qualifies the [Native AOT boundary](../architecture/platform-and-packaging.md#native-aot-and-trimming), not every service or deployment.

**The token in CI.** The Linux test step receives `LOCALSTACK_AUTH_TOKEN`, an organization secret that is shared with this repository. LocalStack expects a workspace CI Auth Token there, not a developer's personal token. A pull request that cannot read the secret excludes the token-gated tests and writes a workflow warning. This is the case for a fork, for a Dependabot run without its own copy, and before the secret exists. A push run without the secret still runs those tests, so it fails at the fixture instead of passing.

**The AWS SDK canary.** The scheduled [canary workflow](../../.github/workflows/aws-sdk-canary.yml) runs `./build.sh --target tests --skipFunctionalTest true --aws-setup-track latest` on Linux. It restores and builds the whole solution with Core and Setup at the newest 4.x and without Extensions' floor overrides. Then it runs the Client, Extensions, Integration and generator tests on the modern frameworks. A run that writes no result file fails the job. It does not run the functional, Native AOT, package-consumer or `net472` tests, and it publishes nothing.

**Badges.** On pushes to the default branch (`master`, not `release/**`), each Build & Test job posts its counts to [BadgeSmith](https://github.com/localstack-dotnet/badge-smith) (`api.localstackfor.net`), signed with the organization's `TESTDATASECRET`. The step is `continue-on-error`, so a rejected post does not fail CI.

A green run, a badge or a fixed test count in prose does not prove that the current revision passed. Do not infer NuGet publication, Native AOT support or full LocalStack service behavior from a successful build or client-construction test.

# Engineering Quality Gates

Date: 2026-12-26

Canonical quality policy for product code, generated output, build tooling, tests, analyzers,
performance evidence, and completion claims.

## Assurance posture

The repository is defensive and fail-closed by default. Guard public preconditions and local
representability, assert internal invariants, and fail loudly rather than guess. Do not turn that
posture into a second validator for rules that the AWS SDK or the emulator owns.

Assurance intensity follows blast radius:

1. The shipped packages receive the strongest endpoint, region, credentials, multi-TFM, and behavioral
   evidence.
2. Generated output is protected by the analyzer wall, tests of the generator, and a consumer that is built
   from the packages.
3. Build tooling internals receive targeted evidence for their actual consumers and known
   lossy seams. Every additional mechanism must name a consumer or a concrete failure it prevents.

The testing posture is deliberately strict: observation-based gates, deterministic tests, fakes
only for published contracts, xUnit on Microsoft.Testing.Platform, real emulators where the request
is the product, and three operating systems. A flaky test is fixed at its root cause. It is never
retried, given a wider bound, or quarantined.

## Analyzer policy

The analyzer wall is fail-closed and final. The build owns compiler, SDK CA, third-party analyzer, and
source-generator diagnostics. Do not relitigate or broadly weaken it to make a change pass. Redundant
rules are deliberate where their coverage differs or supplies defense in depth. When a rule misfires on
valid code, use a narrowly scoped per-rule arbitration comment that names the winning rule or contract;
never roll back the policy globally. A suppression of any kind follows the
[suppression policy](slop-review.md#suppression-policy).

- `LangVersion=15.0` is a deliberate numeric pin. Never replace it with `latest`.
- C# 15 on net472 and netstandard2.0 is unsupported by the platform documentation but deliberate
  repository practice. Future language changes move the numeric pin intentionally.
- Analyzer package currency is manual. Since SDK 9, the build does not warn reliably when the
  pinned NetAnalyzers package falls behind the SDK; deliberate analyzer-package updates own that
  comparison explicitly.
- Repository-wide analyzer packages inherit into every project, and global warning escalation has
  no `WarningsNotAsErrors` escape.
- Product code uses `ConfigureAwait(false)`, enforced by CA2007 and MA0004. Tests are exempt from both
  rules.
- NuGet's audit runs at restore, over transitive packages in every project and target framework
  (`NuGetAuditMode` in `Directory.Build.props`), and its findings fail the build.
  `dotnet list package --vulnerable --include-transitive` can report vulnerable packages and still exit
  with code 0: read the report.

Accepted, and not in force yet. Until each one lands, a reviewer holds its rule:

- **Formatting:** both `dotnet format` passes, with the import order.
- **Clones:** jscpd with a minimum of 50 tokens, over `src/`, `build/` and `tests/`. A clone that the
  committed baseline does not hold fails, and so do more than 3% duplicated lines in `build/` or in `tests/`.
- **Size:** no C# file is longer than 800 lines, and the lines of test infrastructure have a ceiling that
  only falls.
- **Suppressions** are counted: a list in the repository names each one.
- **Analyzers:** `.globalconfig`, a numeric `AnalysisLevel`, `MA0053`, `VSTHRD111`, and MSBuild task warnings
  as errors (`MSBuildTreatWarningsAsErrors`).
- **Tests:** a time limit and a hang dump for a test session; the ban of the system clock; and an environment
  scope in every test project that also clears the variables for credentials and points the profile files at
  empty ones.
- **Documents:** the C# examples compile in CI.

## Completion gate

"Builds" and "works" are different claims. A change is complete when the CI its pull request
triggers is green: the lint job, the three operating-system legs, the Native AOT jobs and the test
reports run every step listed below. Which changes skip those jobs, and what a merge requires, are in
[workflow](workflow.md#commits-and-ci).

Before a pull request opens, run the local check from the repository root. It catches failures
before they cost a CI run. A current handoff may add scope-specific checks but cannot weaken it.

1. The static steps: the Release build with every analyzer, Slopwatch, and the check that the service list
   matches the ledger.
2. Every test that needs no container, on every target framework that the host runs.
3. The functional scenarios of the emulators, when the change touches client creation, endpoints, regions
   or credentials.
4. The Native AOT executable and the package consumer, when the change touches packaging, trimming,
   publishing, the generator or a creation path that they qualify.
5. `dotnet pack` for both packages, when the change touches the public API or a dependency. It compares
   them with the last published release.

```bash
./build.sh --target build
./build.sh --target check-source
./build.sh --target check-catalog
./build.sh --target tests --skipFunctionalTest true --exclusive
```

On Windows, use `.\build.ps1` in place of `./build.sh`. `--exclusive` runs the target without its
dependencies, so the tests use the build of the first step.

The functional scenarios need Docker. The first command leaves out the image that needs a token; the
second runs everything:

```bash
./build.sh --target tests --skipFunctionalTest false --skipAuthenticatedFunctionalTest true --exclusive
./build.sh --target tests --skipFunctionalTest false --exclusive
```

The full gate, with the other operating systems, runs in CI. It runs locally only when a handoff asks for
it or a CI failure needs reproducing. Any local test run, check or gate, runs on an otherwise idle machine: several tests have wall-clock
bounds, and a concurrent build, package install or second gate on the same machine can turn them red
without any change to the code. A red result is recorded before any rerun.

A change limited to Markdown, `LICENSE`, and the files under `.github/` other than build inputs
(workflows, issue and pull request templates) needs no local check. CI does not check documents, so
such a change gets a check of its links, its claims against the source, and the equality of the README
copies.

A fresh clone or worktree is prepared once before its first local check or gate: `dotnet tool restore`
makes the repository's local tools, Slopwatch among them, available.

A failed, skipped, weakened, or unrun gate must be reported honestly. Report the actual command, target
frameworks, revision, emulator images and result. Neither a badge nor a fixed test count in prose proves
that a revision passed.

Agent sessions also get Slopwatch's verdict while they edit. A Claude Code `PostToolUse` hook in
`.claude/settings.json` and an opencode plugin in `.opencode/plugins/slopwatch-gate.ts` both run
the manifest's Slopwatch in `--hook` mode after every file edit, and hand its report to the model.
That report covers every uncommitted change, so an earlier violation keeps reappearing until it is
fixed. Neither one blocks the edit or replaces the gate above.

### What CI runs

The [main workflow](../../.github/workflows/ci-cd.yml) runs these jobs for a push to `master` or
`release/**`, and for a pull request to `master`, `release/**` or `feature/*`:

| Job | What it does |
|---|---|
| Changes | Says whether a pull request changes anything except Markdown and `LICENSE`. If not, only CI result follows |
| Lint | Builds with the analyzers, then runs `check-source` and `check-catalog` |
| Build & Test, for Windows, Linux and macOS | Builds without the analyzers, runs the tests and uploads the results. Only Linux runs the functional tests |
| Native AOT Tests | Publishes and runs the Native AOT executables, then the consumer of the packed packages, on Windows and Linux |
| Test report, for each system | Compares the test runs with the committed list and shows the results on the run page. Only this job reads the badge key |
| CI result | Passes when every job that the change needs has passed |
| Continuous Deployment | Publishes the preview after all jobs above it |

The build is the semantic analyzer wall: it runs once in CI, in the lint job. The three OS legs build with
`RunAnalyzers=false`, because every OS compiles the same sources for the same targets.

Each CI test run is asserted against the committed [`test-runs.txt`](../../.github/test-runs.txt): the
report job fails unless every project and target framework that the list has for the system left a result
file, with no unexpected one. A run that executes no test fails by itself. The list is deliberately
explicit rather than derived — it cannot shrink together with the coverage it guards — so adding or
removing a test project or a test target framework updates it in the same change.

The test step has a limit of 30 minutes that the runner enforces, so a hung test host fails its step
instead of holding the job.

**When GitHub has no macOS runner,** CI result passes with a warning, and no preview is published. Run the
tests on a Mac, or rerun the job, before the merge. A macOS job that had a runner and did not finish fails
CI result.

**The functional tests in CI** read the organization secret `LOCALSTACK_AUTH_TOKEN`. A pull request that
cannot read it (from a fork or from Dependabot) leaves out the tests that need it, through the Cake flag,
and writes a warning. A push without the secret still runs them, so it fails instead of passing. LocalStack
expects a workspace CI Auth Token in CI, not a developer's personal token.

**The Native AOT jobs** publish and run both modern targets on `windows-latest` and `ubuntu-22.04`. Linux
waits for LocalStack 4.14.0 and sets `LOCALSTACK_NATIVE_AOT_HOST`, which the live cases need. The same job
packs both packages and publishes [`LocalStack.Client.PackageConsumer.Tests`](../../tests/LocalStack.Client.PackageConsumer.Tests/)
from them with a fresh NuGet cache. That project is outside the solution and isolated from the repository's
build settings, so it proves that the generator reaches a consumer through the package. The jobs qualify the
[Native AOT boundary](../architecture/platform-and-packaging.md#native-aot-and-trimming), not every service.

## Package compatibility

`dotnet pack` compares each package with the last published release, which
`LocalStackPackageValidationBaselineVersion` in `Directory.Build.props` names, and checks that the target
frameworks are compatible with each other. The Native AOT jobs pack every code change. Before a publication on
NuGet.org, the functional tests, the Native AOT jobs and the consumer of the packed packages are green for the
commit that the release packs. Suppressions answer the current baseline only: the change that moves the baseline
to a new release removes every suppression that release already shipped, and a project with none keeps no
`CompatibilitySuppressions.xml`. A break needs a major version and the maintainer's decision; a suppression
between two target frameworks of one package is never accepted.

For registration changes, compare public signatures, descriptors and behavior with Setup, then compile representative application calls against the packed assets. Include positional null and default arguments, named options, typed callbacks and the existing aliases. Check C# 12 separately from C# 13 and the contributor compiler; a reflection comparison cannot detect ambiguous source calls. See [registering clients](../../README.md#registering-clients).

For each proposed `AWSSDK.S3` package change, confirm the version actually resolved and run `S3BucketRegionTests` against that version. The version that `LocalStack.Client` compiles against is another one: it stays at the newest S3 whose `AWSSDK.Core` minimum is not above the package's own ([ADR 0005](../adr/0005-endpoint-precedence-and-signing-region.md)).

## Test layers

A command's success is evidence only for the projects, target frameworks, and dependencies it actually
exercised.

| Test layer | What it checks | Infrastructure |
| --- | --- | --- |
| Core and Extensions unit tests | Configuration, session and DI behavior | No LocalStack container |
| Integration tests | AWS SDK client construction and configuration across many services | No LocalStack API calls in the broad client-creation checks |
| AWS SDK endpoint contract (in Integration tests) | The AWS SDK alone, without `Session`: how a plain `AmazonS3Config` or `AmazonIotDataConfig` resolves `ServiceURL` from `AWS_ENDPOINT_URL_<SERVICE>`, `AWS_ENDPOINT_URL`, profile endpoints and the ignore switches, including an empty value, which the [endpoint precedence](../adr/0005-endpoint-precedence-and-signing-region.md) relies on. `EndpointReadOrderContractTests` adds the read order: a plain configuration keeps an AWS-standard endpoint unless its `ServiceURL` is read before the constructor with no explicit region (row B), and every library creation path keeps it through the constructor, checked on the endpoint the client resolves. A failing row B means the SDK changed how it preserves a lazily resolved endpoint, so recheck the read order in `EndpointPolicy.Apply`; a failing library row means a creation path can drop the endpoint and send requests to AWS. The scheduled AWS SDK canary runs them against the newest SDK | No container. The assembly fixture pins SDK profile defaults to temporary files and disables ambient endpoint settings for ordinary client creation tests. Endpoint contract cases clear that SDK switch and isolate endpoint settings in a non-parallel collection, then restore the process variables. |
| Shared functional scenarios | Selected S3, SQS, SNS, DynamoDB, SNS-to-SQS, and CloudFormation operations; see the matrix below. Each family also runs as a `*ServiceUrlScenario*` class with `LocalStack:Config:UseServiceUrl` on, the explicit-endpoint lane | Testcontainers using the two LocalStack images and the Floci image pinned in [`TestConstants`](../../tests/LocalStack.Client.Functional.Tests/TestConstants.cs) ([image policy](maintenance-playbook.md#3-select-the-image-and-authentication-matrix)) |
| Identical dual configuration (required by Aspire Hosting 17.0) | DI and `SessionStandalone` clients plus a parameterless AWS SDK client read a separately seeded S3 bucket; both the selected factory and a parameterless SNS client must create a topic whose ARN identifies `eu-central-1` | The same three emulator collection fixtures |
| Endpoint precedence | Twelve cases (P1 to P12) for DI and `SessionStandalone` clients: AWS-standard endpoint settings, the `UseServiceUrl` setting, empty and ignored settings, FIPS and dual-stack, with an ambient `AWS_REGION` that must not sign. Each probe container runs its case with the setting off and on; P8 takes the setting from its environment. Each case checks the client configuration, which emulator received the S3 and SNS requests, the SNS topic ARN's region, and for P1, P8 and P9 the presigned URL's host and credential scope | The same three emulator collection fixtures as emulator A, plus a token-free LocalStack 4.14.0 class fixture as emulator B on the same probe network |
| 3.0 to 4.0 differential compatibility | Every everyday 3.0 usage, run against the published `LocalStack.Client` and `LocalStack.Client.Extensions` 3.0.0 packages and against this source, differs only as the [endpoint behavior table](../reference/endpoint-behavior.md) says. [`LocalStack.Client.Compatibility.Tests`](../../tests/LocalStack.Client.Compatibility.Tests/) runs two console harnesses under [`tests/compat`](../../tests/compat/), one per library version, over the same [scenario file](../../tests/compat/scenarios.json): every 3.0.0 catalog service on every creation path (`Session` by interface and by implementation, `SessionStandalone`, `AddLocalStack` with `UseLocalStack` true and false) in proxy and service-URL mode, plus region, `UseSsl`, `SetClientRegion`, a direct `RegionEndpoint` assignment, S3 presign, path-style and bucket cases and the three data-plane clients. Each harness records the client configuration and the resolved endpoint, and, for S3, SNS, SQS, DynamoDB, Lambda, RDS and the three data-plane clients, the signed request with its target, credential scope and S3 location constraint. The catalog-wide scenarios compare configuration and endpoint only, not signing: signing follows from `AuthenticationRegion` and `RegionEndpoint`, which they compare, and the signed request is compared for the representative services only; [`expected-differences.json`](../../tests/LocalStack.Client.Compatibility.Tests/expected-differences.json) lists the intended field deltas per behavior-table row | No container and no network: each harness stops every request before the SDK's HTTP handler, with an egress guard behind the capture that stops anything the capture missed. Both harnesses resolve the same AWS SDK packages; the 3.0 one restores the 3.0.0 packages from nuget.org during the normal restore |
| Native AOT tests | Original eight service registration overloads, Core generic/`Type` paths, `SessionStandalone`, configurable session and proxy protection. Record live-only skips separately. | [xUnit v3 AOT executable](../../tests/LocalStack.Client.NativeAot.Tests/), `net10.0`/`net11.0`; live S3/SQS via `LOCALSTACK_NATIVE_AOT_HOST` |

### Shared functional scenario matrix

Each row uses the same scenario bodies and assertions for the legacy LocalStack, current LocalStack, and Floci collection fixtures. This table describes test definitions, not successful runs or general emulator support.

| Scenario family | Shared scope |
| --- | --- |
| S3 | Bucket creation/deletion and object upload, deletion, and listing |
| SQS | FIFO queues configured with a dead-letter redrive policy; create/delete and send/receive |
| SNS | Topic create/delete, publish, and all seven configured-region cases |
| DynamoDB | Table create/delete and records using a global secondary index |
| SNS-to-SQS | Topic, queue, subscription, publish, and received notification |
| CloudFormation | Missing-stack response and stack provisioning with SNS/SQS outputs |

The identical dual-configuration cases also run for each fixture; Floci shares its collection and container with the common scenarios. Backend-only cases belong outside the shared bodies. Report failures individually rather than skipping or relaxing a shared assertion.

## Before running a task

- The Cake default target depends on `tests`, and `BuildContext.SkipFunctionalTest` defaults to `true`. The usual build/test scripts therefore **do not run the functional suite** unless explicitly opted in; do not label an unqualified run “all tests.”
- The Cake `tests` target depends on `build` and runs `dotnet test --no-build` unless `--force-build true` is given. `--exclusive` skips the `build` dependency, so use it only after an explicit `--target build` in the same checkout, as the main CI workflow does. Each run writes xUnit's TRX report to the project's `TestResults` directory, with the framework's dots turned into dashes: for example `TestResults/net10-0_results.trx`. The task runs every project and then fails with the project and target framework of each one whose `dotnet test` failed or left no result file, because a zero exit code alone does not show that tests ran: under VSTest, a tree that was never built exited 0 without testing anything. Cake no longer passes `--blame`; MTP crash and hang dumps need extensions that the test projects do not reference.
- With the .NET 11 SDK, `net472` tests run on Windows only; [Cake](../../build/LocalStack.Build/CakeTasks/TestTask.cs) warns and skips them elsewhere. CI no longer installs macOS Mono. Their run under MTP was verified locally on Windows at the change that moved the tests to MTP; the CI `windows-latest` job runs them for each pull request that changes more than Markdown.
- Cake skips test projects that set `LocalStackTestRunsAsPublishedExecutable` (the Native AOT lane and the package consumer); `dotnet test` does not run them. Use CI's `dotnet publish` (`PublishAot`), then execute the published binary. Cake reads target frameworks through MSBuild, so the shared properties in `Directory.Build.props` apply to it too.
- Functional scenarios start emulator containers through Testcontainers, so they need a reachable Docker engine. [`TestContainers`](../../tests/LocalStack.Client.Functional.Tests/TestContainers.cs) and [`FlociFixture`](../../tests/LocalStack.Client.Functional.Tests/Fixtures/FlociFixture.cs) give each container a unique name and enable Testcontainers cleanup, so its resource reaper removes the containers a run started. Neither the Cake path nor a direct test run removes other containers. The shared scenarios use the fixture's mapped host endpoint and explicit test credentials, and reject a client routed elsewhere before any service request; the isolated dual-configuration probes exercise their own configuration contract. Every AWS SDK client in the functional test process and in both probe executables (the endpoint-precedence and the dual-configuration probe) also goes through an egress guard ([`EmulatorEgressGuard`](../../tests/LocalStack.Client.Functional.Tests/Fixtures/EmulatorEgressGuard.cs), installed through the SDK's `RuntimePipelineCustomizerRegistry`). Just before the SDK's HTTP handler, it rejects any request whose target is neither a loopback host nor a registered fixture emulator, unless the SDK transport's own proxy (`GetWebProxy()`, with no custom `HttpClientFactory`) is a registered fixture emulator. It also turns off the transport's automatic redirects, so a redirect cannot be followed below the guard. SDK requests from these processes therefore cannot reach AWS; the guard sees only SDK requests, not other HTTP code. The endpoint-precedence probe also checks the host of its own presigned HTTP requests before it sends them.
- The differential compatibility test starts each harness with every inherited `AWS_*` variable removed by name, empty `AWS_CONFIG_FILE` and `AWS_SHARED_CREDENTIALS_FILE` files (deleted when the harness exits), `AWS_EC2_METADATA_DISABLED=true` and both telemetry opt-outs, so ambient AWS settings never reach either version. Rows whose input is such a setting (B1 to B3, B5 to B9, B13, B15 to B17 and B26a, the user's own standard endpoint) are therefore out of its scope: 3.0 can express a standard endpoint only through those settings. The Integration and functional tests own them. A failure names the scenario, its behavior-table row and the field: either 4.0 now differs from 3.0.0 in a way the row does not list (an unintended behavior change, or an intended one whose pull request did not record it), or a listed delta no longer happens (the table and the code have drifted). Both are fixed in code or in `expected-differences.json`, never by loosening the comparison; see [testing style](testing-style.md#intended-30-to-40-differences). A harness also fails, with exit code 4 and the affected scenarios, when a request gets past its capture handler, so a capture failure both versions share cannot compare equal; a client-side SDK exception before the request is built, such as B29's, stays an ordinary observation. A pass certifies the behavior table's 4.0 column for every row except the pending rows: a row with a `pendingTask` or `pendingResearch` marker pins today's behavior until its task lands. The run lists the pending rows in the test's output, in the TRX, and in `differential-<framework>/summary.md`, one line per row, which it writes next to the TRX file with both harnesses' observations. Cake's `tests` target runs it on `net10.0` everywhere and on `net472` on Windows. On the canary track (`--aws-setup-track latest`) both harnesses use the newest AWS SDK packages, so a difference there means that the library behaves differently on them.
- The current-image scenario classes carry the xUnit trait `LocalStackAuth=Required`. Their collection fixture reads `LOCALSTACK_AUTH_TOKEN` from the environment and passes it to the container. When the variable is missing or blank, the fixture throws a message that names the variable, so those tests fail; they never pass without a token. To run without a token, exclude them: `--filter "LocalStackAuth!=Required"` on `dotnet test`, or `--skipAuthenticatedFunctionalTest true` on the Cake `tests` target, which applies the same filter and prints a warning. Report excluded tests as not run.
- Set the token only in the environment of the run. Never put it in a tracked file, a command-line argument, or a log.
- The identical dual configuration scenarios launch a fresh .NET runtime container for each case on an internal Docker network shared with only its emulator. The emulator may retain its normal network for activation; the probe receives only fake AWS credentials, not the platform token. Docker must be able to pull `mcr.microsoft.com/dotnet/runtime:<major>.0` for each tested framework and the pinned Floci image. The regression covers identical endpoint and region settings, with `AWS_ENDPOINT_URL_S3` absent or equal to `AWS_ENDPOINT_URL`; it does not establish behavior for conflicting inputs or general Floci service support.
- To run just this regression on a framework, use `dotnet test --project tests/LocalStack.Client.Functional.Tests/LocalStack.Client.Functional.Tests.csproj -c Release -f net10.0 --filter "FullyQualifiedName~IdenticalDualConfiguration"`. Set `LOCALSTACK_AUTH_TOKEN` in the environment for the current image, or append `&LocalStackAuth!=Required` inside the filter to run only legacy and Floci. Repeat with `-f net11.0` for that framework. The filter leaves the current LocalStack image untested, even when legacy LocalStack and Floci both ran.
- The endpoint precedence scenarios run [`LocalStack.Client.EndpointPrecedenceProbe`](../../tests/LocalStack.Client.EndpointPrecedenceProbe/) the same way, joined by emulator B. The probe seeds both emulators with separately configured clients and checks that its environment holds exactly the case's inputs. Its presigned requests go only to an emulator: the default-mode case composes an AWS-host URL and never sends it. Run them with `--filter "FullyQualifiedName~EndpointPrecedence"`, adding `&LocalStackAuth!=Required` to skip the current image.
- To run the Floci shared scenarios and its identical-configuration cases on one framework, use `dotnet test --project tests/LocalStack.Client.Functional.Tests/LocalStack.Client.Functional.Tests.csproj -c Release -f net10.0 --filter "FullyQualifiedName~Floci"`; repeat with `-f net11.0`. This filter does not run either LocalStack control.
- `nuget-prepare-extensions` removes the Extensions project reference and adds a Core package reference to the tracked `.csproj`. Do not run it as a packaging dry run. An isolated `nuget-pack` task does not invoke that preparation automatically. The library projects' `PreBuild` targets also copy the root README and LICENSE into their package folders.

## Egress checks for the functional tests

The egress checks cover our code and test processes, with emulator-initiated traffic such as licence checks, certificate downloads, and analytics outside their scope.

On Linux, `--functional-egress-check true` runs each functional `dotnet test` under `strace --follow-forks --seccomp-bpf --trace=connect,exit_group`. The Cake target fails on any IP `connect()` outside loopback. A parsed connection or process exit shows that tracing worked. A missing, empty, or unrecognized trace fails the check. The trace includes the test process and its descendants. Docker runs image pulls, emulators, and probes outside that tree. The target checks the trace even when the traced command fails, but never reports a pass on a nonzero exit. It writes the trace to `TestResults/<tfm>_connect.strace` in the functional project. CI uploads the trace when the job fails.

After building, run `./build.sh --target tests --skipFunctionalTest false --functional-egress-check true --exclusive` with `strace` on `PATH`. If `strace` is missing or cannot trace the test process, the check fails with setup guidance. Install `strace` (for example, `sudo apt-get install -y strace` on Ubuntu) and run on a Linux host that permits it to trace child processes. Cake never falls back to an untraced run. Add `--skipAuthenticatedFunctionalTest true` when running without a token. Cake sets both telemetry opt-outs for traced tests and rejects `--force-build` and `--force-restore`, which could introduce NuGet connections into the trace.

To test the check itself on Linux, run `./build.sh --target build`, then `sh build/scripts/test-functional-egress.sh`. The script exercises Cake with a fake `strace` and needs no network, Docker, or credentials. The Linux test job runs it after the build.

## The AWS SDK canary

The [canary workflow](../../.github/workflows/aws-sdk-canary.yml) says early when AWS changes something that the library depends on. It restores and builds the solution with the newest 4.x of `AWSSDK.Core`, `AWSSDK.Extensions.NETCore.Setup` and `AWSSDK.S3`, and without Extensions' floor overrides. Then it runs every test that needs no container on the modern frameworks, on Linux:

```sh
./build.sh --target tests --skipFunctionalTest true --aws-setup-track latest
```

- **Its run page** names the test runs that failed. It also says in one sentence whether anything differs from 3.0, in which rows of the [behavior table](../reference/endpoint-behavior.md), and with which package versions.
- **A red canary** means that AWS moved, when the normal CI is green on the same commit. It stops no pull request and no preview, because it is a workflow of its own.
- **When it runs:** every day on the default branch, and on each push to `release/**`. GitHub runs a schedule from the default branch only. The daily run therefore tests the last release, and the next one is tested only when something is pushed to it or somebody starts the workflow by hand.
- **What it leaves out:** the functional, Native AOT, package-consumer and `net472` tests. The comparison with 3.0 runs on `net10.0` only, not on `net11.0`. It publishes nothing.

## Performance

Performance is a standing concern weighted by artifact. Shipped hot paths target speed and zero
avoidable allocation; tooling also avoids obvious redundant parsing, copying, buffering, and
enumeration. Do not speculate: performance claims are settled by benchmarks.

Performance changes carry exact before/after evidence, from one environment, with allocation as the primary
comparison. Intentional contract costs are not disguised as optimization opportunities.

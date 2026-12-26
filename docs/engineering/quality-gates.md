# Engineering Quality Gates

Date: 2026-12-26

Canonical quality policy for product code, generated output, repository tooling, tests, analyzers,
performance evidence, and completion claims.

## Assurance posture

The repository is defensive and fail-closed by default. Guard public preconditions and local
representability, assert internal invariants, and fail loudly rather than guess. Do not turn that
posture into a second validator for rules that the AWS SDK or the emulator owns.

Assurance intensity follows blast radius:

1. The shipped packages receive the strongest endpoint, region, credentials, multi-TFM, and behavioral
   evidence.
2. Committed generated output is protected by reviewed diffs, the analyzer wall, regeneration,
   and contract tests.
3. Repository tooling internals receive targeted evidence for their actual consumers and known
   lossy seams. Every additional mechanism must name a consumer or a concrete failure it prevents.

The testing posture is deliberately strict: observation-based gates, deterministic tests, fakes
only for published contracts, xUnit on Microsoft.Testing.Platform, real emulators where
the request is the product, and three-OS acceptance. A flaky test is fixed at its
root cause. It is never retried, given a wider bound, or quarantined.

## Analyzer policy

The analyzer wall is fail-closed and final. Build owns compiler, SDK CA, third-party analyzer,
source-generator, and build-enforceable IDE diagnostics; the warning-level style formatter owns
Roslyn rules classified `EnforceOnBuild.Never` plus deterministic import organization. Do not
relitigate or broadly weaken either side to make a change pass. Redundant rules are deliberate where
their coverage differs or supplies defense in depth. When a rule misfires on valid code, use a
narrowly scoped per-rule arbitration comment that names the winning rule or contract; never roll
back the policy globally. `.editorconfig` contains the established pattern. A suppression of any
kind follows the suppression policy in [`slop-review.md`](slop-review.md).

- A rule that cannot fire here but still costs build time is switched off compilation-wide in the
  repository-root `.globalconfig`, with the same winner-naming reason and a removal trigger. A
  file-scoped `.editorconfig` severity hides the diagnostic, but the analyzer still runs: Roslyn
  skips an analyzer only when all its diagnostics are off for the whole compilation.
- `LangVersion=15.0` and `AnalysisLevel=11.0` are deliberate numeric pins. Never replace either
  with `latest`.
- C# 15 on net472 and netstandard2.0 is unsupported by the platform documentation but deliberate repository
  practice. Future language changes move the numeric pin intentionally.
- Analyzer package currency is manual. Since SDK 9, the build does not warn reliably when the
  pinned NetAnalyzers package falls behind the SDK; deliberate analyzer-package updates own that
  comparison explicitly.
- Repository-wide analyzer packages inherit into every project, and global warning escalation has
  no `WarningsNotAsErrors` escape.
- Product code uses `ConfigureAwait(false)`, enforced by CA2007 and MA0004.
  Tests are exempt from both rules.
- `CA1502` attributes local functions declared in top-level statements to the compiler-generated
  `Main`, so a top-level `Program.cs` accumulates every mode's dispatch complexity onto one
  method. Split the dispatch into a named class instead of arbitrating the rule.

## Completion gate

"Builds" and "works" are different claims. A change is complete when the CI its pull request triggers is
green: the lint job, the three operating-system legs, the Native AOT jobs and the test reports run every step
of the full gate listed below. Which changes skip those jobs, and what a merge requires, are in
[`workflow.md`](workflow.md).

When GitHub has no macOS runner, the maintainer decided that nothing waits for one: the tests run on a Mac by hand, and
their result stands in the pull request before the merge.

A new `DOTNET_CLI_HOME` string literal in a test source gets a review of its isolation, and a test run leaves the user
`Path` of Windows as it was.

Before a pull request opens, run the local check from the repository root. It catches failures
before they cost a CI run. A current handoff may add scope-specific checks but cannot weaken it.

1. The static steps: slopwatch, then the Release build with every analyzer, exactly as the full gate
   below runs them.
2. The repository's own check, `check-catalog`: the service list matches the ledger.
3. The test project of every product area the change touches, on every target framework the host
   runs: `LocalStack.Client.Tests` and `LocalStack.Client.Integration.Tests` for `src/LocalStack.Client/`;
   `LocalStack.Client.Extensions.Tests` for `src/LocalStack.Client.Extensions/`; `LocalStack.Client.Generators.Tests`
   for `src/LocalStack.Client.Generators/`; all, for a change to `Directory.Build.*`, `Directory.Packages.props`,
   `global.json` or `.config/dotnet-tools.json`.
4. The functional pass when the change touches client creation, endpoints, regions or credentials, and
   the Native AOT pass when it touches packaging, trimming or publishing.

```bash
./build.sh --target check-source
./build.sh --target build
./build.sh --target check-catalog
./build.sh --target tests --skipFunctionalTest true --exclusive
```

On Windows, use `.\build.ps1` in place of `./build.sh`. `--exclusive` runs the target without its
dependencies, so the tests use the build of the second step. The last command runs every project that needs no
container; `dotnet test --project <csproj> --configuration Release --no-build` runs one.

The functional pass needs Docker. The first command leaves out the image that needs a token; the
second runs everything:

```bash
./build.sh --target tests --skipFunctionalTest false --skipAuthenticatedFunctionalTest true --exclusive
./build.sh --target tests --skipFunctionalTest false --exclusive
```

The full gate runs locally only when a handoff asks for it or a CI failure needs reproducing. Any
local test run, check or gate, runs on an otherwise idle machine: several real-process tests have
wall-clock bounds, and a concurrent build, package install or second gate on the same machine can
turn them red without any change to the code. A red result is recorded before any rerun.

A change limited to Markdown, `LICENSE`, and the files under `.github/` other than build inputs
(workflows, issue and pull request templates) needs no local check. CI does not read Markdown, so the author
checks its links, its claims against the source, and the equality of the README copies.

A fresh clone or worktree is prepared once before its first local check or gate. `dotnet tool restore` makes the
repository's local tools, slopwatch among them, available.

Slopwatch excludes restored packages and build output because neither is
repository-authored product surface. A failed, skipped, weakened, or unrun gate must be reported
honestly.

Agent sessions also get Slopwatch's verdict while they edit. A Claude Code `PostToolUse` hook in
`.claude/settings.json` and an opencode plugin in `.opencode/plugins/slopwatch-gate.ts` both run
the manifest's Slopwatch in `--hook` mode after every file edit, and hand its report to the model.
That report covers every uncommitted change, so an earlier violation keeps reappearing until it is
fixed. Neither one blocks the edit or replaces the gate above.

The build is the semantic analyzer wall: compiler diagnostics, SDK CA
rules, third-party analyzers, and source-generator diagnostics run there for every target
compilation. The local gate builds with the wall on. CI runs it once, in the lint job's Linux
build; the three OS legs build with `RunAnalyzers=false`. Every OS compiles the same
sources for the same targets.

A verdict never rides the clock ([`testing-style.md`](testing-style.md));
a test whose hang guard a loaded host can still reach — a real process's own bound, a time limit
measured in seconds — stands in a collection with `DisableParallelization`.

Each CI test run is asserted against the committed [`test-runs.txt`](../../.github/test-runs.txt): the report
job fails unless every project and target framework the list has for the runner's OS left a result file, with
no unexpected one. A run that executes no test fails by itself. The list is deliberately explicit rather than
derived — it cannot shrink together with the coverage it guards — so adding or removing a test project or a
test target framework updates it in the same change.

The test step carries `timeout-minutes: 30`, which the runner enforces from outside the host, so a hung pass fails its
step instead of holding the job.

## Package compatibility

The Native AOT jobs pack both packages with validation on for every code pull request, and the release
workflow's pack is the final check. Cross-asset validation checks compatible target frameworks even without a
baseline. The same packs also compare against the previous published release, named by
`LocalStackPackageValidationBaselineVersion` in `Directory.Build.props`. Suppressions answer the current
baseline only: the change that moves the baseline to a new release removes every suppression that release
already shipped, and a project with none keeps no `CompatibilitySuppressions.xml`. A hand-written break needs
a major, a major accepts any baseline break, and cross-asset suppressions are never accepted. The local gate
does not pack with validation, so this check never needs nuget.org locally.

A NuGet.org release also waits for the functional tests, the Native AOT jobs and the consumer of the packed
packages to be green for the commit that the release packs.

## Performance

Performance is a standing concern weighted by artifact. Shipped hot paths target speed and zero
avoidable allocation; tooling also avoids obvious redundant parsing, copying, buffering, and
enumeration. Do not speculate: performance claims are settled by benchmarks with `MemoryDiagnoser` enabled.

Performance changes carry exact before/after evidence. Intentional contract costs, such as the request handler that
gives a new bucket its region, are not disguised as optimization opportunities.

A claim quotes exact allocated bytes (not rounded KiB) beside each case's input size and allocation
amplification (`allocated / input`), and keeps the full BenchmarkDotNet JSON. Each benchmark class owns one operation
family and decomposes it as a component ladder over fixtures whose sizes scale from the common case to very large, so
a regression attributes to a component rather than merely registering end to end. Every
`GlobalSetup` refuses a fixture that does not produce what the case claims to measure.
A cold-start class (its own `RunStrategy.ColdStart` job, one fresh process per launch) checks its
fixture after the measured call, since setup must not warm the path, and reports first-use time
only: BenchmarkDotNet measures allocation in a later, warm invocation.
Benchmark cadence follows scope. An increment-level check is targeted and cheap: filter to the
component ladders the change touches and run `--job short` (`--job Dry` first when fixtures or
benchmark code changed); its exact allocation columns are the before/after comparison, and its
timings are indicative only — never quoted as evidence. The full suite under the default job runs
as milestone evidence when an arc of work completes, from a clean copy outside the repository.
Whatever the tier, before/after runs stay within one environment, and
allocation is the primary comparison. A comparison with a failed case, without memory diagnostics, or of two runs that
share no case is no evidence.

## Rules of this repository

Report the actual command, target frameworks, revision, emulator images and result of a gate. Neither a badge nor a
fixed test count in prose proves that a revision passed.

The Native AOT pass of the local check also runs after a change to the generator or to a creation path that the
[Native AOT tests](../architecture/platform-and-packaging.md#native-aot-and-trimming) qualify.

NuGet's audit runs at restore, over transitive packages in every project and target framework
(`NuGetAuditMode` in `Directory.Build.props`), and its findings fail the build.
`dotnet list package --vulnerable --include-transitive` can report vulnerable packages and still exit
with code 0: read the report.

### No check holds these yet

A reviewer holds them:

- No C# file is longer than 800 lines. Three test files already are, and they do not grow.
- No change brings a copied block of 50 tokens or more into `src/`, `build/` or `tests/`. For one that stays, the pull
  request names the reason and the change that will remove it.
- Test infrastructure does not grow without a reason in the pull request.
- The pull request names every new suppression, because no list counts them.
- A concrete class is sealed, and product code reads the time from an injected `TimeProvider`.
- A warning that a build task raises is fixed like an error.
- A C# example in the README compiles.

`AnalysisLevel` is still `latest`, and `.editorconfig`, `.globalconfig` and the format passes are not here
yet. Until they are, an arbitration comment stands beside the code or the `NoWarn` row that it concerns, for
that one rule and as narrow as it can be. The rest of the [analyzer policy](#analyzer-policy) holds today.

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

**When GitHub has no macOS runner,** CI result passes with a warning, and no preview is published. Run the
tests on a Mac, or rerun the job, before the merge. A macOS job that had a runner and did not finish fails
CI result.

**The functional tests in CI** read the organization secret `LOCALSTACK_AUTH_TOKEN`. A pull request that
cannot read it (from a fork or from Dependabot) leaves out the tests that need it, through the Cake flag,
and writes a warning. A push without the secret still runs them, so it fails instead of passing. LocalStack
expects a workspace CI Auth Token in CI, not a developer's personal token.

**The Native AOT jobs** publish and run both modern targets on `windows-latest` and `ubuntu-22.04`. Linux
waits for LocalStack 4.14.0 and sets `LOCALSTACK_NATIVE_AOT_HOST`, which the live cases need. The same job
packs both packages and publishes
[`LocalStack.Client.PackageConsumer.Tests`](../../tests/LocalStack.Client.PackageConsumer.Tests/) from them
with a fresh NuGet cache. That project is outside the solution and isolated from the repository's build
settings, so it proves that the generator reaches a consumer through the package. The jobs qualify the [Native
AOT boundary](../architecture/platform-and-packaging.md#native-aot-and-trimming), not every service.

### Compare a package change

For registration changes, compare public signatures, descriptors and behavior with Setup, then compile
representative application calls against the packed assets. Include positional null and default arguments,
named options, typed callbacks and the existing aliases. Check C# 12 separately from C# 13 and the contributor
compiler; a reflection comparison cannot detect ambiguous source calls. See [registering
clients](../../README.md#registering-clients).

For each proposed `AWSSDK.S3` package change, confirm the version actually resolved and run
`S3BucketRegionTests` against that version. The version that `LocalStack.Client` compiles against is another
one: it stays at the newest S3 whose `AWSSDK.Core` minimum is not above the package's own ([ADR
0005](../adr/0005-endpoint-precedence-and-signing-region.md)).

### Test layers

A command's success is evidence only for the projects, target frameworks, and dependencies it actually
exercised.

| Test layer | What it checks | Infrastructure |
| --- | --- | --- |
| Core and Extensions unit tests | Configuration, session and DI behavior | No LocalStack container |
| Integration tests | AWS SDK client construction and configuration across many services | No LocalStack API calls in the broad client-creation checks |
| AWS SDK endpoint contract (in Integration tests) | The AWS SDK alone, without `Session`: how a plain `AmazonS3Config` or `AmazonIotDataConfig` resolves `ServiceURL` from `AWS_ENDPOINT_URL_<SERVICE>`, `AWS_ENDPOINT_URL`, profile endpoints and the ignore switches, including an empty value, which the [endpoint precedence](../adr/0005-endpoint-precedence-and-signing-region.md) relies on. `EndpointReadOrderContractTests` adds the read order: a plain configuration keeps an AWS-standard endpoint unless its `ServiceURL` is read before the constructor with no explicit region (row B), and every library creation path keeps it through the constructor, checked on the endpoint the client resolves. A failing row B means the SDK changed how it preserves a lazily resolved endpoint, so recheck the read order in `EndpointPolicy.Apply`; a failing library row means a creation path can drop the endpoint and send requests to AWS. The scheduled AWS SDK canary runs them against the newest SDK | No container. The assembly fixture pins SDK profile defaults to temporary files and disables ambient endpoint settings for ordinary client creation tests. Endpoint contract cases clear that SDK switch and isolate endpoint settings in a non-parallel collection, then restore the process variables. |
| Shared functional scenarios | Selected S3, SQS, SNS, DynamoDB, SNS-to-SQS, and CloudFormation operations; see the matrix below. Each family also runs as a `*ServiceUrlScenario*` class with `LocalStack:Config:UseServiceUrl` on, the explicit-endpoint lane | Testcontainers using the two LocalStack images and the Floci image pinned in [`TestConstants`](../../tests/LocalStack.Client.Functional.Tests/TestConstants.cs) ([image policy](maintenance-playbook.md#3-select-the-image-and-authentication-matrix)) |
| Endpoint precedence | Fourteen cases for DI and `SessionStandalone` clients: AWS-standard endpoint settings, the `UseServiceUrl` setting, empty and ignored settings, FIPS and dual-stack, with an ambient `AWS_REGION` that must not sign. Each probe container runs its case with the setting off and on; `p8-service-url` takes the setting from its environment. Each case checks the client configuration, which emulator received the S3 and SNS requests, the SNS topic ARN's region, and for `p1-global`, `p8-service-url` and `p9-default` the presigned URL's host and credential scope. In the two identical cases, which Aspire Hosting 17.0 requires, the environment names the emulator and region of the Client, and a parameterless AWS SDK client must reach and sign for the same | The same three emulator collection fixtures as emulator A, plus a token-free LocalStack 4.14.0 class fixture as emulator B on the same probe network |
| Native AOT tests | Original eight service registration overloads, Core generic/`Type` paths, `SessionStandalone`, configurable session and proxy protection. Record live-only skips separately. | [xUnit v3 AOT executable](../../tests/LocalStack.Client.NativeAot.Tests/), `net10.0`/`net11.0`; live S3/SQS via `LOCALSTACK_NATIVE_AOT_HOST` |

#### Shared functional scenario matrix

Each row uses the same scenario bodies and assertions for the legacy LocalStack, current LocalStack, and Floci
collection fixtures. This table describes test definitions, not successful runs or general emulator support.

| Scenario family | Shared scope |
| --- | --- |
| S3 | Bucket creation/deletion and object upload, deletion, and listing |
| SQS | FIFO queues configured with a dead-letter redrive policy; create/delete and send/receive |
| SNS | Topic create/delete, publish, and all seven configured-region cases |
| DynamoDB | Table create/delete and records using a global secondary index |
| SNS-to-SQS | Topic, queue, subscription, publish, and received notification |
| CloudFormation | Missing-stack response and stack provisioning with SNS/SQS outputs |

The endpoint precedence cases also run for each fixture; Floci shares its collection and container with the
common scenarios. Backend-only cases belong outside the shared bodies. Report failures individually rather
than skipping or relaxing a shared assertion.

### Before running a task

- The Cake default target depends on `tests`, and `BuildContext.SkipFunctionalTest` defaults to `true`. The
  usual build/test scripts therefore **do not run the functional suite** unless explicitly opted in; do not
  label an unqualified run “all tests.”
- The Cake `tests` target depends on `build` and runs `dotnet test --no-build` unless `--force-build true` is
  given. `--exclusive` skips the `build` dependency, so use it only after an explicit `--target build` in the
  same checkout, as the main CI workflow does. Each run writes xUnit's TRX report to the project's
  `TestResults` directory, with the framework's dots turned into dashes: for example
  `TestResults/net10-0_results.trx`. The task runs every project and then fails with the project and target
  framework of each one whose `dotnet test` failed or left no result file, because a zero exit code alone does
  not show that tests ran.
- With the .NET 11 SDK, `net472` tests run on Windows only;
  [Cake](../../build/LocalStack.Build/CakeTasks/TestTask.cs) warns and skips them elsewhere. The CI
  `windows-latest` job runs them for each pull request that changes more than Markdown.
- Cake skips test projects that set `LocalStackTestRunsAsPublishedExecutable` (the Native AOT lane and the
  package consumer); `dotnet test` does not run them. Use CI's `dotnet publish` (`PublishAot`), then execute
  the published binary. Cake reads target frameworks through MSBuild, so the shared properties in
  `Directory.Build.props` apply to it too.
- Functional scenarios start emulator containers through Testcontainers, so they need a reachable Docker
  engine. [`TestContainers`](../../tests/LocalStack.Client.Functional.Tests/TestContainers.cs) and
  [`FlociFixture`](../../tests/LocalStack.Client.Functional.Tests/Fixtures/FlociFixture.cs) give each
  container a unique name and enable Testcontainers cleanup, so its resource reaper removes the containers a
  run started. Neither the Cake path nor a direct test run removes other containers. The shared scenarios use
  the fixture's mapped host endpoint and explicit test credentials, and reject a client routed elsewhere
  before any service request; the endpoint precedence probe exercises its own configuration contract. Every
  AWS SDK client in the functional test process and in the probe also goes through an egress guard
  ([`EmulatorEgressGuard`](../../tests/LocalStack.Client.Functional.Tests/Fixtures/EmulatorEgressGuard.cs),
  installed through the SDK's `RuntimePipelineCustomizerRegistry`). Just before the SDK's HTTP handler, it
  rejects any request whose target is neither a loopback host nor a registered fixture emulator, unless the
  SDK transport's own proxy (`GetWebProxy()`, with no custom `HttpClientFactory`) is a registered fixture
  emulator. It also turns off the transport's automatic redirects, so a redirect cannot be followed below the
  guard. SDK requests from these processes therefore cannot reach AWS; the guard sees only SDK requests, not
  other HTTP code. The endpoint-precedence probe also checks the host of its own presigned HTTP requests
  before it sends them.
- The current-image scenario classes carry the xUnit trait `LocalStackAuth=Required`. Their collection fixture
  reads `LOCALSTACK_AUTH_TOKEN` from the environment and passes it to the container. When the variable is
  missing or blank, the fixture throws a message that names the variable, so those tests fail; they never pass
  without a token. To run without a token, exclude them: `--filter "LocalStackAuth!=Required"` on `dotnet
  test`, or `--skipAuthenticatedFunctionalTest true` on the Cake `tests` target, which applies the same filter
  and prints a warning. Report excluded tests as not run.
- Set the token only in the environment of the run. Never put it in a tracked file, a command-line argument, or a log.
- The endpoint precedence scenarios run
  [`LocalStack.Client.EndpointPrecedenceProbe`](../../tests/LocalStack.Client.EndpointPrecedenceProbe/) in a
  fresh .NET runtime container for each case, on an internal Docker network shared with the emulator under
  test and emulator B. The probe receives only fake AWS credentials, not the platform token. Docker must be
  able to pull `mcr.microsoft.com/dotnet/runtime:<major>.0` for each tested framework. The probe seeds both
  emulators with separately configured clients and checks that its environment holds exactly the case's
  inputs. Its presigned requests go only to an emulator: the default-mode case composes an AWS-host URL and
  never sends it. Run them with `--filter "FullyQualifiedName~EndpointPrecedence"`, adding
  `&LocalStackAuth!=Required` to skip the current image.
- To run the Floci shared scenarios and its endpoint precedence cases on one framework, use `dotnet test
  --project tests/LocalStack.Client.Functional.Tests/LocalStack.Client.Functional.Tests.csproj -c Release -f
  net10.0 --filter "FullyQualifiedName~Floci"`; repeat with `-f net11.0`. This filter does not run either
  LocalStack control.
- `nuget-prepare-extensions` removes the Extensions project reference and adds a Core package reference to the
  tracked `.csproj`. Do not run it as a packaging dry run. An isolated `nuget-pack` task does not invoke that
  preparation automatically. The library projects' `PreBuild` targets also copy the root README and LICENSE
  into their package folders.

### The AWS SDK canary

The [canary workflow](../../.github/workflows/aws-sdk-canary.yml) says early when AWS changes something that
the library depends on. It restores and builds the solution with the newest 4.x of `AWSSDK.Core`,
`AWSSDK.Extensions.NETCore.Setup` and `AWSSDK.S3`, and without Extensions' floor overrides. Then it runs every
test that needs no container on the modern frameworks, on Linux:

```sh
./build.sh --target tests --skipFunctionalTest true --aws-setup-track latest
```

- **Its run page** names the test runs that failed. It also lists the AWS package versions that it resolved.
- **A red canary** means that AWS moved, when the normal CI is green on the same commit. It stops no pull
  request and no preview, because it is a workflow of its own.
- **When it runs:** every day on the default branch, and on each push to `release/**`. GitHub runs a schedule
  from the default branch only. The daily run therefore tests the last release, and the next one is tested
  only when something is pushed to it or somebody starts the workflow by hand.
- **What it leaves out:** the functional, Native AOT, package-consumer and `net472` tests. It publishes nothing.

# Engineering Quality Gates

Date: 2026-12-31

Canonical quality policy for product code, generated output, build tooling, tests, analyzers,
performance evidence, and completion claims.

## Assurance posture

The repository is defensive and fail-closed by default. Guard public preconditions and local
representability, assert internal invariants, and fail loudly rather than guess. Do not turn that
posture into a second validator for rules that the AWS SDK or the emulator owns.

Assurance intensity follows blast radius:

1. The shipped packages receive the strongest endpoint, region, credentials, multi-TFM, and
   behavioral evidence.
2. Generated output is protected by reviewed diffs, the analyzer wall, regeneration, tests of the
   generator, and a consumer that is built from the packages.
3. Repository tooling internals receive targeted evidence for their actual consumers and known lossy
   seams. Every additional mechanism must name a consumer or a concrete failure it prevents.

The testing posture is deliberately strict: observation-based gates, deterministic tests, fakes only
for published contracts, xUnit on Microsoft.Testing.Platform, real emulators where the request is
the product, and three operating systems. A flaky test is fixed at its root cause. It is never
retried, given a wider bound, or quarantined.

## Analyzer policy

The analyzer wall is fail-closed and final. Build owns compiler, SDK CA, third-party analyzer,
source-generator, and build-enforceable IDE diagnostics; the warning-level style formatter owns
Roslyn rules classified `EnforceOnBuild.Never` plus deterministic import organization. Do not
relitigate or broadly weaken either side to make a change pass. Redundant rules are deliberate where
their coverage differs or supplies defense in depth. When a rule misfires on valid code, use a
narrowly scoped per-rule arbitration comment that names the winning rule or contract; never roll
back the policy globally. `.editorconfig` contains the established pattern. A suppression of any
kind follows the suppression policy in `slop-review.md`.

- A rule that cannot fire here but still costs build time is switched off compilation-wide in the
  repository-root `.globalconfig`, with the same winner-naming reason and a removal trigger. A
  file-scoped `.editorconfig` severity hides the diagnostic, but the analyzer still runs: Roslyn
  skips an analyzer only when all its diagnostics are off for the whole compilation.
- `LangVersion=15.0` and `AnalysisLevel=11.0` are deliberate numeric pins. Never replace either with
  `latest`.
- C# 15 on net472 and netstandard2.0 is unsupported by the platform documentation but deliberate
  repository practice. Future language changes move the numeric pin intentionally.
- `GenerateDocumentationFile=true` is load-bearing because CLI builds do not report IDE0005
  consistently without it. Keep the adjacent guard comment in `Directory.Build.props`.
- Analyzer package currency is manual. Since SDK 9, the build does not warn reliably when the pinned
  NetAnalyzers package falls behind the SDK; deliberate analyzer-package updates own that comparison
  explicitly.
- Repository-wide analyzer packages inherit into every project of the solution (the package consumer
  stands outside it, to see what a NuGet consumer sees), and global warning escalation has no
  `WarningsNotAsErrors` escape.
- MSBuild task warnings escalate too (`MSBuildTreatWarningsAsErrors`): `TreatWarningsAsErrors`
  reaches only the compiler, so a warning a target or task raises, such as SourceLink's missing
  commit, would otherwise pass.
- Product code uses `ConfigureAwait(false)`, triple-enforced by CA2007, MA0004 in `Always` mode, and
  VSTHRD111. Tests are exempt from all three rules.
- `CA1502` attributes local functions declared in top-level statements to the compiler-generated
  `Main`, so a top-level `Program.cs` accumulates every mode's dispatch complexity onto one method.
  Split the dispatch into a named class instead of arbitrating the rule.

## Completion gate

"Builds" and "works" are different claims. A pull request is ready when the CI it triggers is green:
the lint job, the three operating-system legs, the Native AOT jobs and the test reports run every
step of the full gate. The change is complete when the run of its merge commit is green too. Which
changes skip those jobs, and what a merge requires, are in `workflow.md`.

Before a pull request opens, run the local check from the repository root. It catches failures
before they cost a CI run. A current handoff may add scope-specific checks but cannot weaken it.

1. The static steps: the Release build with every analyzer, slopwatch, the source rules and both
   format passes (`check-source`), the clone gate, and the check that the service list matches the
   ledger.
2. Every managed test project except the functional tests, on every target framework the host runs.
3. The functional tests, when the change touches client creation, endpoints, regions or credentials,
   or the fixtures and guards of that project. A few of its tests need no container, and step 2
   leaves them out too.
4. The Native AOT executable and the package consumer, when the change touches packaging, trimming,
   publishing, the generator or a creation path that they qualify.
5. `dotnet pack` for both packages, when the change touches the public API or a dependency.

```bash
./build.sh --target build
./build.sh --target check-source
./build.sh --target check-catalog
./build.sh --target check-clones
./build.sh --target tests --skipFunctionalTest true --exclusive
```

On Windows, use `.\build.ps1` in place of `./build.sh`. `--exclusive` runs the target without its
dependencies, so the tests use the build of the first step.

The full gate runs locally only when a handoff asks for it or a CI failure needs reproducing. Any
local test run, check or gate, runs on an otherwise idle machine: the tests with containers have
wall-clock bounds, and a concurrent build, package install or second gate on the same machine can
turn them red without any change to the code. A red result is recorded before any rerun.

A change limited to Markdown, `LICENSE`, and the workflows and templates under `.github/` needs no
local check. The C# examples of the root `README.md` are the exception. A change to one runs the
test that compiles them, after a build:
`dotnet test --project tests/LocalStack.Build.Tests/LocalStack.Build.Tests.csproj --configuration Release --no-build`.
CI does not check documents, so check the links of such a change by hand, and its claims against the
source.

A fresh clone or worktree is prepared once before its first local check or gate.
`dotnet tool restore` makes the repository's local tools, slopwatch among them, available:

```bash
dotnet tool restore
npm ci --prefix build/jscpd --ignore-scripts
```

The last line installs the clone detector, which needs Node.js: `check-clones` runs it.

The functional scenarios need Docker. The first command leaves out the image that needs a token, and the second includes it. Neither one
runs the Native AOT executables or the package consumer, and outside Windows neither one runs `net472`:

```bash
./build.sh --target tests --skipFunctionalTest false --skipAuthenticatedFunctionalTest true --exclusive
./build.sh --target tests --skipFunctionalTest false --exclusive
```

A change of the source generator that changes its output for the application in
`ApprovedRegistryTests` updates `ApprovedRegistry.txt`, and the diff is reviewed. That application
is small, so read what the change does for others too. Changes to `catalog/` or its generator also
run this command, and the diff is reviewed in the same way:

```bash
./build.sh --target generate-catalog
```

A failed, skipped, weakened, or unrun gate must be reported honestly.

Agent sessions also get Slopwatch's verdict while they edit. A Claude Code `PostToolUse` hook in
`.claude/settings.json` and an opencode plugin in `.opencode/plugins/slopwatch-gate.ts` both run the
manifest's Slopwatch in `--hook` mode after each completed edit with the harness's own edit tools (a
file that a shell command changes waits for the next one; opencode has to start in the root of the
repository), and hand its report to the model. That report covers every uncommitted change, so an
earlier violation keeps reappearing until it is fixed. Neither one blocks the edit or replaces the
gate above.

The build is the semantic analyzer wall: compiler diagnostics, build-enforceable IDE rules, SDK CA
rules, third-party analyzers, and source-generator diagnostics run there for every target
compilation. The local gate builds with the wall on. CI runs it once, in the lint job's Linux build;
the three OS legs build with `RunAnalyzers=false`. Every OS compiles the same sources for the same
targets. The whitespace pass separately retains UTF-8, LF, final-newline, trailing-whitespace, and
syntax-whitespace enforcement. The warning-level style pass retains deterministic import
organization and every configured Roslyn style error, including rules classified
`EnforceOnBuild.Never`, without rerunning the SDK CA and third-party analyzer set. It deliberately
uses no diagnostic allow-list so future warning/error style rules remain covered automatically.

The suite runs in two passes. The main pass runs the managed test projects, one after the other, on
three operating systems; the functional tests are in it on Linux only. The Native AOT executables
and the package consumer run in a job of their own: publishing them loads every core of the runner
for minutes.

The main pass is asserted against the committed `.github/test-runs.txt`: the report job fails unless
every project and target framework that the list has for the runner's OS left a result file, with no
unexpected one. The list counts no tests; the test platform itself fails a run that executes none.
The Native AOT job fails when one of its programs does. The list is deliberately explicit rather
than derived — it cannot shrink together with the coverage it guards — so adding or removing a test
project or a test target framework updates it in the same change.

The test step has a limit of 30 minutes that the runner enforces from outside the host, so a hung
test host fails its step instead of holding the job.

## Clone gate

The detector ignores using directives and one anchored argument-guard line,
`ArgumentNullException.ThrowIfNull(name);`. They carry no logic, so a guard prelude alone is never a
clone, while a duplicated body around it still is. A baseline entry that matches no clone fails the
gate like a new clone does.

The lint job runs `./build.sh --target check-clones`: the pinned jscpd in `build/jscpd/`, from 50
tokens and five lines on. Hand-written `src/`, `build/` and `tests/` are gated against the committed
baselines in that folder: a clone a baseline does not hold fails the job, and so does a higher share
of duplicated lines in `build/` or `tests/` than the ceiling in
[`CloneGate.cs`](../../build/LocalStack.Build/Clones/CloneGate.cs). A ceiling is the measurement
plus 0.25 points, rounded up to the next 0.5%, and it only ever falls: a change that removes clones
lowers it to that value when it is lower than the current ceiling. Generated `*.g.cs` files are left
out. A failure names each new clone with its two `file:line` ranges.

`check-clones --accept-clones true` rewrites the baselines, mechanically. A pull request whose
baseline gains a fingerprint or a higher count accounts for each gain in its body, the same way a
new suppression is called out. A duplicate that existed before and that the change only moved,
renamed or re-tokened maps to the old fingerprint it replaces, with the fragments' locations before
and after. Any other gain is a new clone: the body names the reason it stays and the change that
will remove it. A shrinking baseline needs no reason.

## Package compatibility

The Native AOT jobs pack every package with validation on for every code pull request, and the
release workflow's pack is the final check. Cross-asset validation checks compatible target
frameworks even without a baseline. The same packs also compare against the previous published
release, named by `LocalStackPackageValidationBaselineVersion` in `Directory.Build.props`.
Suppressions answer the current baseline only: the change that moves the baseline to a new release
removes every suppression that release already shipped, and a project with none keeps no
`CompatibilitySuppressions.xml`. A break needs a major and the maintainer's decision, and
cross-asset suppressions are never accepted. No check reads the suppression file for these two
rules, so the reviewer does. Before a publication on NuGet.org, the functional tests, the Native AOT
jobs and the package consumer are green for the commit that the release packs.

## Performance

Performance is a standing concern weighted by artifact. Shipped hot paths target speed and zero
avoidable allocation; tooling also avoids obvious redundant parsing, copying, buffering, and
enumeration. Do not speculate: performance claims are settled by benchmarks with `MemoryDiagnoser`
enabled.

Performance changes carry exact before/after evidence. Intentional contract costs, such as the
second client configuration that shows whether a client type accepts a region, are not disguised as
optimization opportunities.

A claim about allocation quotes exact allocated bytes, not a rounded `KB`. Every `GlobalSetup`
refuses a fixture that does not take the path it claims to measure, such as the generated registry
and not the reflection fallback. A cold-start class (its own `RunStrategy.ColdStart` job, one fresh
process per launch) checks its fixture after the measured call, since setup must not warm the path,
and reports first-use time only: BenchmarkDotNet measures allocation in a later, warm invocation.
For a run with `--job short`, its exact allocation columns are the before/after comparison, and its
timings are indicative only — never quoted as evidence. Before/after runs measure the same
operation, path and framework on one machine, and allocation is the primary comparison. net472
numbers come from a run on net472, never from net10 or source-equivalent probes. Benchmarks run on
the host's own power plan; a host that needs a stable plan for a measurement window sets it itself.

A run with a failed case, or with a case that gave no measurement, is no evidence.

## Rules of this repository

### Source rules

`check-source` runs Slopwatch, both format passes and the rules in [`SourceRules`](../../build/LocalStack.Build/SourceRules/):

- **An exception stands in `.editorconfig`,** directly below a comment that names its winner. A rule whose analyzer must not even run stands in
  `.globalconfig` in the same way. The check refuses the other ways that a hand would write: a `#pragma warning`, `#nullable disable`, a `[SuppressMessage]`, a file that looks generated by its name or its
  first comment, `<NoWarn>` and its relatives, a switched-off or removed analyzer in a project file, a second file with analyzer
  settings, and a response file (`*.rsp`), which gives switches to every build. In the settings it refuses a section that stands twice or names a file which is gone, the level `default`, and an
  entry with the level `none`, `silent`, `refactoring` or `suggestion`, or with `generated_code = true`, that has no comment with the word "winner" above it. Whether the reason is good, the reviewer says. `[*.cs]` needs no winner, because it gives each rule its level. The check is there for a mistake in good faith;
  whoever wants to get around it can, and the reviewer sees it.
- **No C# file is longer than 800 lines.** Three files of published tests are longer; each has its own limit, which only falls.

### Public API

The public API of both packages stands as text in `PublicAPI/` of each project. The build refuses a public member that the text does not
name, and a line whose member is gone or different, on every target framework. An addition goes into `PublicAPI.Unshipped.txt` of its package, and this
command writes it. Name the project that you changed; the example is `LocalStack.Client`. The command does not know the target framework: a
member that only .NET 10 and later have belongs into `PublicAPI.Shipped.Modern.txt`, so move its line there. `LocalStack.Client.Extensions` has that
file, and the build finds a new one of the same name in the other package.

```bash
dotnet format analyzers src/LocalStack.Client/LocalStack.Client.csproj --no-restore --include-generated --severity warn --diagnostics RS0016
```

### Reporting a run

Report the actual command, target frameworks, revision, emulator images and result. Neither a badge nor a fixed test count in prose
proves that a revision passed. NuGet's audit runs at restore, over transitive packages in every project of the solution and each target framework, and its
findings fail the build. `dotnet list package --vulnerable --include-transitive` can report vulnerable packages and still exit with
code 0: read the report.

### What CI runs

The [main workflow](../../.github/workflows/ci-cd.yml) runs these jobs for a push to `master` or
`release/**` that changes more than Markdown and `LICENSE`, and for a pull request to `master`, `release/**` or `feature/*`:

| Job | What it does |
|---|---|
| Changes | Says whether a pull request changes anything except Markdown and `LICENSE`; the root `README.md` counts, because a test compiles its examples. If not, only CI result follows |
| Lint | Builds with the analyzers, then runs `check-source` (Slopwatch, the source rules and the format), `check-catalog` and `check-clones` |
| Build & Test, for Windows, Linux and macOS | Builds without the analyzers, runs the tests and uploads the results. Only Linux runs the functional tests |
| Native AOT Tests | Publishes and runs the Native AOT executables, then the consumer of the packed packages, on Windows and Linux |
| Test report, for each system | Compares the test runs with the committed list and shows the results on the run page. Only this job reads the badge key |
| CI result | Passes when every job that the change needs has passed |
| Continuous Deployment | Publishes the preview for a push, and for a pull request from a `feature/` branch, after the jobs that build and test |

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

For registration changes, compare public signatures, descriptors and behavior with Setup, then compile representative application calls against the packed assets. Include positional null and default arguments, named options, typed callbacks and the existing aliases. Check C# 12 separately from C# 13 and the contributor compiler; a reflection comparison cannot detect ambiguous source calls. See [registering clients](../../README.md#registering-clients).

For each proposed `AWSSDK.S3` package change, confirm the version actually resolved and run `S3BucketRegionTests` and `S3EmulatorEndpointTests` against that version. The version that `LocalStack.Client` compiles against is another one: it stays at the newest S3 whose `AWSSDK.Core` minimum is not above the package's own ([ADR 0005](../adr/0005-endpoint-precedence-and-signing-region.md)).

### Test layers

A command's success is evidence only for the projects, target frameworks, and dependencies it actually
exercised.

| Test layer | What it checks | Infrastructure |
| --- | --- | --- |
| Core and Extensions unit tests | Configuration, session and DI behavior | No LocalStack container |
| Integration tests | AWS SDK client construction and configuration across many services | No LocalStack API calls in the broad client-creation checks |
| AWS SDK endpoint contract (in Integration tests) | The AWS SDK alone, without `Session`: how a plain `AmazonS3Config` or `AmazonIotDataConfig` resolves `ServiceURL` from `AWS_ENDPOINT_URL_<SERVICE>`, `AWS_ENDPOINT_URL`, profile endpoints and the ignore switches, including an empty value, which the [endpoint precedence](../adr/0005-endpoint-precedence-and-signing-region.md) relies on. `EndpointReadOrderContractTests` adds the read order: a plain configuration keeps an AWS-standard endpoint unless its `ServiceURL` is read before the constructor with no explicit region (row B), and every library creation path keeps it through the constructor, checked on the endpoint the client resolves. A failing row B means the SDK changed how it preserves a lazily resolved endpoint, so recheck the read order in `EndpointPolicy.Apply`; a failing library row means a creation path can drop the endpoint and send requests to AWS. The scheduled AWS SDK canary runs them against the newest SDK | No container. The assembly fixture pins SDK profile defaults to temporary files and disables ambient endpoint settings for ordinary client creation tests. Endpoint contract cases clear that SDK switch and isolate endpoint settings in a non-parallel collection, then restore the process variables. |
| Shared functional scenarios | Selected S3, SQS, SNS, DynamoDB, SNS-to-SQS, and CloudFormation operations; see the matrix below. Each family also runs as a `*ServiceUrlScenario*` class with `LocalStack:Config:UseServiceUrl` on, the explicit-endpoint lane | Testcontainers using the two LocalStack images and the Floci image pinned in [`TestConstants`](../../tests/LocalStack.Client.Functional.Tests/TestConstants.cs) ([image policy](maintenance-playbook.md#3-select-the-image-and-authentication-matrix)) |
| Endpoint precedence | Fourteen cases for DI and `SessionStandalone` clients: AWS-standard endpoint settings, the `UseServiceUrl` setting, empty and ignored settings, FIPS and dual-stack, with an ambient `AWS_REGION` that must not sign. Each probe container runs its case with the setting off and on, except `p8-service-url`, which takes the setting from its environment and runs with it on only. Each case checks the client configuration, which emulator received the S3 and SNS requests, the SNS topic ARN's region, and for `p1-global`, `p8-service-url` and `p9-default` the presigned URL's host and credential scope. In the two identical cases, which Aspire Hosting 17.0 requires, the environment names the emulator and region of the Client, and a parameterless AWS SDK client must reach and sign for the same | The same three emulator collection fixtures as emulator A, plus a token-free LocalStack 4.14.0 class fixture as emulator B on the same probe network |
| Native AOT tests | Original eight service registration overloads, Core generic/`Type` paths, `SessionStandalone`, configurable session and proxy protection. Record live-only skips separately. | [xUnit v3 AOT executable](../../tests/LocalStack.Client.NativeAot.Tests/), `net10.0`/`net11.0`; live S3/SQS via `LOCALSTACK_NATIVE_AOT_HOST` |

#### Shared functional scenario matrix

Each row uses the same scenario bodies and assertions for the legacy LocalStack, current LocalStack, and Floci collection fixtures. This table describes test definitions, not successful runs or general emulator support.

| Scenario family | Shared scope |
| --- | --- |
| S3 | Bucket creation/deletion and object upload, deletion, and listing |
| SQS | FIFO queues configured with a dead-letter redrive policy; create/delete and send/receive |
| SNS | Topic create/delete, publish, and all seven configured-region cases |
| DynamoDB | Table create/delete and records using a global secondary index |
| SNS-to-SQS | Topic, queue, subscription, publish, and received notification |
| CloudFormation | Missing-stack response and stack provisioning with SNS/SQS outputs |

The endpoint precedence cases also run for each fixture; Floci shares its collection and container with the common scenarios. Backend-only cases belong outside the shared bodies. Report failures individually rather than skipping or relaxing a shared assertion.

### Before running a task

- The Cake default target depends on `tests`, and `BuildContext.SkipFunctionalTest` defaults to `true`. The usual build/test scripts therefore **do not run the functional suite** unless explicitly opted in; do not label an unqualified run “all tests.”
- The Cake `tests` target depends on `build` and runs `dotnet test --no-build` unless `--force-build true` is given. `--exclusive` skips the `build` dependency, so use it only after an explicit `--target build` in the same checkout, as the main CI workflow does. Each run writes xUnit's TRX report to the project's `TestResults` directory, with the framework's dots turned into dashes: for example `TestResults/net10-0_results.trx`. The task runs every project and then fails with the project and target framework of each one whose `dotnet test` failed or left no result file, because a zero exit code alone does not show that tests ran.
- With the .NET 11 SDK, `net472` tests run on Windows only; [Cake](../../build/LocalStack.Build/CakeTasks/TestTask.cs) warns and skips them elsewhere. The CI `windows-latest` job runs them whenever the job "Changes" asks for a build.
- Cake skips test projects that set `LocalStackTestRunsAsPublishedExecutable` (the Native AOT lane and the package consumer); `dotnet test` does not run them. Use CI's `dotnet publish` (`PublishAot`), then execute the published binary. Cake reads target frameworks through MSBuild, so the shared properties in `Directory.Build.props` apply to it too.
- Functional scenarios start emulator containers through Testcontainers, so they need a reachable Docker engine. [`TestContainers`](../../tests/LocalStack.Client.Functional.Tests/TestContainers.cs) and [`FlociFixture`](../../tests/LocalStack.Client.Functional.Tests/Fixtures/FlociFixture.cs) give each container a unique name and enable Testcontainers cleanup, so its resource reaper removes the containers a run started. Neither the Cake path nor a direct test run removes other containers. The shared scenarios use the fixture's mapped host endpoint and explicit test credentials, and reject a client routed elsewhere before any service request; the endpoint precedence probe exercises its own configuration contract. Every AWS SDK client in a test process and in the probe also goes through an egress guard ([`EmulatorEgressGuard`](../../tests/common/LocalStack.Tests.Common/EmulatorEgressGuard.cs), installed through the SDK's `RuntimePipelineCustomizerRegistry`). Just before the SDK's HTTP handler, it rejects any request whose target is neither a loopback host nor a registered fixture emulator, unless the SDK transport's own proxy (`GetWebProxy()`, with no custom `HttpClientFactory`) is a registered fixture emulator. It also turns off the transport's automatic redirects, so a redirect cannot be followed below the guard. An SDK request that passes the pipeline therefore cannot reach AWS. The guard sees neither other HTTP code nor what the SDK sends below its pipeline. The endpoint-precedence probe also checks the host of its own presigned HTTP requests before it sends them.
- The current-image scenario classes carry the xUnit trait `LocalStackAuth=Required`. Their collection fixture reads `LOCALSTACK_AUTH_TOKEN` from the environment and passes it to the container. When the variable is missing or blank, the fixture throws a message that names the variable, so those tests fail; they never pass without a token. To run without a token, exclude them: `--filter "LocalStackAuth!=Required"` on `dotnet test`, or `--skipAuthenticatedFunctionalTest true` on the Cake `tests` target, which applies the same filter and prints a warning. Report excluded tests as not run.
- Set the token only in the environment of the run. Never put it in a tracked file, a command-line argument, or a log.
- The endpoint precedence scenarios run [`LocalStack.Client.EndpointPrecedenceProbe`](../../tests/LocalStack.Client.EndpointPrecedenceProbe/) in a fresh .NET runtime container for each case, on an internal Docker network shared with the emulator under test and emulator B. The probe receives only fake AWS credentials, not the platform token. Docker must be able to pull `mcr.microsoft.com/dotnet/runtime:<major>.0` for each tested framework. The probe seeds both emulators with separately configured clients and checks that its environment holds exactly the case's inputs. Its presigned requests go only to an emulator: the default-mode case composes an AWS-host URL and never sends it. Run them with `--filter "FullyQualifiedName~EndpointPrecedence"`, adding `&LocalStackAuth!=Required` to skip the current image.
- To run the Floci shared scenarios and its endpoint precedence cases on one framework, use `dotnet test --project tests/LocalStack.Client.Functional.Tests/LocalStack.Client.Functional.Tests.csproj -c Release -f net10.0 --filter "FullyQualifiedName~Floci"`; repeat with `-f net11.0`. This filter does not run either LocalStack control.
- `nuget-prepare-extensions` removes the Extensions project reference and adds a Core package reference to the tracked `.csproj`. Do not run it as a packaging dry run. An isolated `nuget-pack` task does not invoke that preparation automatically. The library projects' `PreBuild` targets also copy the root LICENSE into their package folders.

### The AWS SDK canary

The [canary workflow](../../.github/workflows/aws-sdk-canary.yml) says early when AWS changes something that the library depends on. It restores and builds the solution with the newest 4.x of `AWSSDK.Core`, `AWSSDK.Extensions.NETCore.Setup` and `AWSSDK.S3`, and without Extensions' floor overrides. Only `LocalStack.Client` itself keeps compiling against its fixed S3, as the package does. Then it runs the managed test projects, without the functional tests, on the modern frameworks, on Linux:

```sh
./build.sh --target tests --skipFunctionalTest true --aws-setup-track latest
```

- **Its run page** names the test runs that failed. It also lists the AWS package versions that it resolved.
- **A red canary** points to AWS when the normal CI is green on the same commit. Read the failing test and the versions first: a restore or a runner can fail too. It stops no pull request and no preview, because it is a workflow of its own.
- **When it runs:** every day on the default branch, and on each push to `release/**` that changes more than Markdown and `LICENSE`. GitHub runs a schedule from the default branch only. The daily run therefore tests the last release, and the next one is tested only when something is pushed to it or somebody starts the workflow by hand.
- **What it leaves out:** the functional, Native AOT, package-consumer and `net472` tests. It publishes nothing.

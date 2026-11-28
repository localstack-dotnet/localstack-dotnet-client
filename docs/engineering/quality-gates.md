# Quality gates and safe commands

Date: 2026-11-29

The project uses xUnit tests and Cake Frosting build tasks. A command's success is evidence only for the projects, target frameworks, and dependencies it actually exercised. The [workflow YAML](../../.github/workflows/) owns CI triggers; [project files](../../tests/) and [Cake tasks](../../build/LocalStack.Build/CakeTasks/) own the runner mechanics.

| Test layer | What it checks | Infrastructure |
| --- | --- | --- |
| Core and Extensions unit tests | Configuration, session and DI behavior | No LocalStack container |
| Integration tests | AWS SDK client construction and configuration across many services | No LocalStack API calls in the broad client-creation checks |
| Shared functional scenarios | Selected S3, SQS, SNS, DynamoDB, SNS-to-SQS, and CloudFormation operations; see the matrix below | Testcontainers using the two LocalStack images and the Floci image pinned in [`TestConstants`](../../tests/LocalStack.Client.Functional.Tests/TestConstants.cs) ([image policy](maintenance-playbook.md#3-select-the-image-and-authentication-matrix)) |
| Identical dual configuration (required by Aspire Hosting 17.0) | DI and `SessionStandalone` clients plus a parameterless AWS SDK client read a separately seeded S3 bucket; both the selected factory and a parameterless SNS client must create a topic whose ARN identifies `eu-central-1` | The same three emulator collection fixtures |
| Native AOT tests | `AddLocalStack` + `AddAwsService<IAmazonS3>`, all eight registration overloads, Core generic/`Type` paths and `SessionStandalone` | [xUnit v3 AOT executable](../../tests/LocalStack.Client.NativeAot.Tests/), `net10.0`/`net11.0`; live S3/SQS via `LOCALSTACK_NATIVE_AOT_HOST` |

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
- The Cake `tests` target depends on `build` and runs `dotnet test --no-build` unless `--force-build true` is given. `--exclusive` skips the `build` dependency, so use it only after an explicit `--target build` in the same checkout, as the main CI workflow does: on a tree that was never built, `dotnet test --no-build` prints nothing and exits 0, which looks like a pass.
- With the .NET 11 SDK, VSTest runs `net472` tests on Windows only; [Cake](../../build/LocalStack.Build/CakeTasks/TestTask.cs) warns and skips them elsewhere. CI no longer installs macOS Mono.
- Cake skips test projects that set `LocalStackTestRunsAsPublishedExecutable` (the Native AOT lane and the package consumer); `dotnet test` does not run them. Use CI's `dotnet publish` (`PublishAot`), then execute the published binary. Cake reads target frameworks through MSBuild, so the shared properties in `Directory.Build.props` apply to it too.
- Functional scenarios start emulator containers through Testcontainers, so they need a reachable Docker engine. [`TestContainers`](../../tests/LocalStack.Client.Functional.Tests/TestContainers.cs) and [`FlociFixture`](../../tests/LocalStack.Client.Functional.Tests/Fixtures/FlociFixture.cs) give each container a unique name and enable Testcontainers cleanup, so its resource reaper removes the containers a run started. Neither the Cake path nor a direct test run removes other containers. The shared scenarios use the fixture's mapped host endpoint and explicit test credentials, and ignore ambient AWS SDK endpoint overrides in those scenario clients; the isolated dual-configuration probes exercise their own configuration contract.
- The current-image scenario classes carry the xUnit trait `LocalStackAuth=Required`. Their collection fixture reads `LOCALSTACK_AUTH_TOKEN` from the environment and passes it to the container. When the variable is missing or blank, the fixture throws a message that names the variable, so those tests fail; they never pass without a token. To run without a token, exclude them: `--filter "LocalStackAuth!=Required"` on `dotnet test`, or `--skipAuthenticatedFunctionalTest true` on the Cake `tests` target, which applies the same filter and prints a warning. Report excluded tests as not run.
- Set the token only in the environment of the run. Never put it in a tracked file, a command-line argument, or a log.
- The identical dual configuration scenarios launch a fresh .NET runtime container for each case on an internal Docker network shared with only its emulator. The emulator may retain its normal network for activation; the probe receives only fake AWS credentials, not the platform token. Docker must be able to pull `mcr.microsoft.com/dotnet/runtime:<major>.0` for each tested framework and the pinned Floci image. The regression covers identical endpoint and region settings, with `AWS_ENDPOINT_URL_S3` absent or equal to `AWS_ENDPOINT_URL`; it does not establish behavior for conflicting inputs or general Floci service support.
- To run just this regression on a framework, use `dotnet test tests/LocalStack.Client.Functional.Tests/LocalStack.Client.Functional.Tests.csproj -c Release -f net10.0 --filter "FullyQualifiedName~IdenticalDualConfiguration"`. Set `LOCALSTACK_AUTH_TOKEN` in the environment for the current image, or append `&LocalStackAuth!=Required` inside the filter to run only legacy and Floci. Repeat with `-f net11.0` for that framework. Excluding the current image is not a full three-backend result.
- To run the Floci shared scenarios and its identical-configuration cases on one framework, use `dotnet test tests/LocalStack.Client.Functional.Tests/LocalStack.Client.Functional.Tests.csproj -c Release -f net10.0 --filter "FullyQualifiedName~Floci"`; repeat with `-f net11.0`. This filter does not run either LocalStack control.
- `nuget-prepare-extensions` removes the Extensions project reference and adds a Core package reference to the tracked `.csproj`. Do not run it as a packaging dry run. An isolated `nuget-pack` task does not invoke that preparation automatically. The library projects' `PreBuild` targets also copy the root README and LICENSE into their package folders.

## Evidence and CI

Run `./build.sh --target check-source` (or `./build.ps1 --target check-source` on Windows) for code, project and test changes. This Cake task restores Slopwatch from the repository manifest and fails on new warnings as well as errors. Linux CI invokes the same task. Review each retained finding against the [slop review rubric](slop-review.md); a clean scan does not establish that the tests ran.

Select the assertion by the [risk of the change](testing-style.md). For a documentation-only diff, render the affected documents, validate links and anchors, and exercise any changed executable instruction. For code and build changes, report the actual target frameworks, runtime profiles, package inputs and omissions alongside the revision. Apply [diff review](slop-review.md) after checking those results.

The repository-wide [`NuGetAuditMode`](../../Directory.Build.props) setting is `all`, so restore audits transitive packages in every project and target framework. `TreatWarningsAsErrors` in that file means audit findings can fail restore. `dotnet list package --vulnerable --include-transitive` can report vulnerable packages and still exit with code 0; read the report instead of treating that exit code as a clean audit.

The [main CI workflow](../../.github/workflows/ci-cd.yml) ignores Markdown-only changes on its push (`master` and `release/**`) and eligible pull-request (`master`, `release/**` and `feature/*`) triggers. The [dependency-review workflow](../../.github/workflows/dependency-review.yml) still triggers for eligible pull requests, so “all CI skips Markdown” is false. Documentation changes need local link, source-claim, and copy-consistency checks even when the main build workflow does not run.

In the main CI workflow only the Linux leg runs functional tests. Its test step receives the Actions secret `LOCALSTACK_AUTH_TOKEN`, an organization secret shared with this repository. A pull-request run that cannot read that secret (a fork, a Dependabot run without its own copy, or any run before the secret exists) excludes the token-gated tests through the Cake flag and writes a workflow warning. A push run without the secret still runs them, so it fails at the fixture instead of passing. LocalStack expects a workspace CI Auth Token in CI, not a developer's personal token.

CI's separate `native-aot-tests` job publishes/runs both targets on `windows-latest` (`win-x64`) and `ubuntu-22.04` (`linux-x64`). Linux waits for LocalStack 4.14.0 health and sets `LOCALSTACK_NATIVE_AOT_HOST`; live cases otherwise skip. The [project](../../tests/LocalStack.Client.NativeAot.Tests/LocalStack.Client.NativeAot.Tests.csproj) and pinned xUnit v3 AOT package define the runner; this lane qualifies the [Native AOT boundary](../architecture/platform-and-packaging.md#native-aot-and-trimming), not every service/deployment. The same job then packs both libraries into `artifacts/packages` and publishes [`LocalStack.Client.PackageConsumer.Tests`](../../tests/LocalStack.Client.PackageConsumer.Tests/) from those packages for every modern target framework with a fresh NuGet cache; that project is outside the solution and isolated from the repository's build props, so it proves the generator reaches a consumer through the package's `buildTransitive` target on both operating systems.

The scheduled [AWS SDK canary](../../.github/workflows/aws-sdk-canary.yml) runs `./build.sh --target tests --skipFunctionalTest true --aws-setup-track latest` on Linux, so Cake's `build` dependency restores and builds the whole solution with Core and Setup floated to the newest 4.x and none of Extensions' floor overrides applied before the Client, Extensions, Integration and generator tests run for the modern targets, and a following step fails the job when no test result file exists; it does not run the functional, Native AOT, package-consumer or `net472` lanes, and it publishes nothing.

On pushes to the default branch (`master`; not `release/**`), each `build-and-test` leg posts its counts to [BadgeSmith](https://github.com/localstack-dotnet/badge-smith) (`api.localstackfor.net`), signed with the organization's `TESTDATASECRET`; the step is `continue-on-error`, so a rejected post does not fail CI. Neither a badge nor a fixed test count in prose proves that the current revision passed. Report the actual command, target frameworks, result, and any tests deliberately not run. Do not infer NuGet publication, Native AOT support, or full LocalStack service behavior from a successful build or client-construction test.

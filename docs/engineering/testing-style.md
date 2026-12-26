# Testing Style — authoring tests

Date: 2026-12-26

Binding authorship style for every test in this repository. [Quality gates](quality-gates.md) owns the
current assurance posture and completion gates. This document governs how tests are written inside that
architecture and applies [coding style](coding-style.md) to test code - test infrastructure is code and
follows every rule there. For the statics rule, a client, session, emulator fixture or other seam that a
test helper receives as an argument counts as an injected seam.

## 1. A test protects the product

A test protects product behaviour or a failure that happened. If nobody can name what would
break unnoticed without it, do not write it, and delete it where it exists. Tests that shipped in a
published release are the exception: they stay ([gardening](slop-review.md#gardening)).

Prove every change, but do not keep every proof as a test. A new test stays only when it catches a
real defect that nothing else catches: not the compiler, an analyzer, package validation or another
test. "No new test" is a valid result when the pull request says how the change was proven. When a test
is needed:

- extend an existing test, or add a case to it, before writing a new one;
- test a behaviour at one layer, the cheapest one that shows the defect.

The last test for a distinct failure in one of these always stays, unless another enforced check shows
the same failure:

- the public API and the package contents;
- the endpoint, region, credentials and signing scope of a client, on each creation path and target
  framework;
- compatibility with the previous release;
- that a test run cannot reach real AWS;
- an AWS SDK change that would break this library, which the canary watches;
- secrets, such as the LocalStack token;
- process behaviour, cancellation and the release of resources;
- a refusal with a message for the user, and a refusal of the generator, because a build accepts whatever
  the generator writes;
- rare data that a consumer can receive, such as an AWS service outside the catalog.

Keep a test that alone catches a product regression, whichever folder it lives in. Test a helper
directly only if it can silently give a wrong result, such as a gate that could pass without
checking anything, or has done so before. Otherwise the tests that use the helper fail when it
breaks.

Tests must not persist changes to user or machine environment variables, registry settings,
global tools or user certificates. Keep the existing .NET CLI home. A fresh profile can make
`dotnet` register its tools directory in the Windows user `PATH` even after the directory is
deleted. When a test must isolate a home, set `DOTNET_ADD_GLOBAL_TOOLS_TO_PATH=false` in the
final child environment and test the value there. A parent setting does not survive a child
environment rebuilt from an allowlist.

Choose the test by what could go wrong:

| Risk | Evidence |
|---|---|
| Incorrect option binding or registration | Exercise the public entry point; assert the chosen client configuration, lifetime or error. |
| Incorrect client construction | Construct the service through both applicable interface and implementation paths. This does not send an API request. |
| Wrong endpoint or region | Distinguish the configured endpoint, request destination, signature region and returned service identity. A correct `ServiceURL` alone is insufficient. |
| Broken generated code or package wiring | Check the generator against a representative consumer compilation. For packaging and AOT claims, publish and execute the independent consumer against the packed libraries. |

A behaviour of many services takes one test over the whole catalog, not one test for each service. The
scenarios against a real emulator show that the library works in practice: at least one stays for each
service family and backend.

Test setup is designed, reviewed, and refactored like product code — never accumulated
as copy-paste arrange blocks. The canonical shape is a scenario, context, and builder,
sized to need:

- **Inline scenarios are the default for small, one-off variations.** One helper of the class owns the
  assembly; the test supplies only what differs. A one-line variation does not earn a class and file:

  ```csharp
  using AmazonServiceClient client = CreateClient<IAmazonS3>(Mode.ServiceUrlSetting, regionName: "");
  ```

- **Named scenario classes are promoted, not automatic.** A scenario class earns
  one-concept/one-file status when at least one of these holds: the same arrangement is
  reused across test classes; setup is non-trivial (roughly more than five
  statements, or an embedded fixture plus additional shaping); or the situation carries
  durable domain identity used across slices. The promoted shape is the shared emulator scenario: an
  abstract `Base*Scenario` in `tests/LocalStack.Client.Functional.Tests/Scenarios/` holds the bodies and
  assertions, and one small class for each emulator runs them.
- **Domain-aware fluent builders.** Scenario state is expressed in domain verbs, not raw file writes
  scattered through test bodies. Builders follow coding-style rules (sealed, no tuple returns, no
  concrete-collection parameters); where they live follows the test layout below.
- **The product's own registration.** A test of a composition starts from the registration path that the
  product uses, `AddLocalStack` and `AddAwsService` in Extensions, and replaces a seam after it. It never
  repeats the list of registrations.
- **Grow on demand.** The scenario mechanism, context, and builder are the pattern; named
  scenarios, test hosts, and builder vocabulary grow only when a promotion/reuse signal
  fires. No speculative infrastructure, and no infrastructure duplication either. Class
  promotion follows the rule above rather than file-count convention.

### Test layout

- A test mirrors its subject's source path with every `Internal` segment dropped: `Endpoints/Internal/X.cs`
  is tested in `Endpoints/XTests.cs`. Test namespaces follow test folders, so a test folder named like a BCL
  type shadows it there. Two source files never lead to the same test path. A published test stays where it
  is.
- A helper or fixture used by one slice lives in that slice's `Support/` or `Fixtures/`. Helpers and
  fixtures used by several slices stay in the test project's root `Support/` and `Fixtures/`. The doubles
  that several test projects share are in `tests/common/LocalStack.Tests.Common/`. A file that another
  test project links is compiled through an explicit link.
- Where a test helper earns its own test (above), the mirror rule applies: `Support/X.cs` is tested in
  `Support/XTests.cs`. A subject with several test files keeps those files beside the subject.

## 2. Filesystem rule

**The repository has no filesystem double.** The packages read no file themselves; the AWS SDK reads the
profile files, and only from the real disk.

- Unit tests touch no file. A test that needs one asks whether its subject does.
- A test whose subject is a profile file, a started process or a built package writes real files through
  one helper of its project, in a temporary directory of its own that the helper removes.
- No second helper for the same kind of file is ever introduced in a project.
- Build code uses Cake's file system. Shipped code carries no filesystem-abstraction dependency.

## 3. Test data policy — no inline dumps

**Raw JSON/XML/string-literal dumps pasted inline in test methods are forbidden.** A
test body states *intent*; the data it runs on lives in one of three sanctioned homes:

1. **Embedded fixture files** — in the `Fixtures/` folder of the slice that uses them, or the test
   project's root `Fixtures/` when several slices share them, loaded through a resource-loader helper
   by name. The default for wire-shaped data:
   one small file per quirk, named for the construct it isolates, reviewable on its own.
2. **Typed builders** — for variation families where files would multiply: red tests
   composing a valid base plus exactly one offending construct through the builder. The
   variation reads as a domain statement in the test body, not as a diff between two
   pasted strings.
3. **Named constants** — small values. A value that one test class uses is a `private const` or
   `private static readonly` field of that class. A value that several files use, or a family of related
   values, lives in a static `<Domain>Data` class. A field in either place may hold a small JSON wire body:
   one top-level JSON value whose text sits on one source line within the 150-column limit. Nesting
   is allowed, as is composition from the class's own constants on that line; the declaration may
   wrap after `=`. A body spanning several source lines or a wider line goes through 1 or 2. A fragment
   that is not a complete JSON value stays only while something uses it.

A short literal is acceptable only when the literal *is* the subject under test (a service id in a
catalog test). Structured data beyond the boundary in item 3 goes through 1 or 2. The C# source that a
generator test compiles is such a subject, and stands in the test as a raw string.

A response of an emulator proves what that emulator does, not what AWS promises. Real observed requests
and responses are promoted into the fixtures when available. Documentation states the observed count
rather than projecting completeness onto it.

## 4. Fakes and mocks

- **Substitute at seams only** (Moq over interfaces). Records, options and pure classes are constructed,
  never mocked.
- **Never hand-build types you do not own** where a published contract can be exercised
  instead: a client configuration comes from the AWS SDK's own constructor or factory, and a signed
  request from the SDK's own signer. This is the authorship side of the fakes-only-for-published-contracts
  posture ([quality gates](quality-gates.md#assurance-posture)).
- **No giant shared `TestBase`.** Shared behavior lives in scenario bases and small
  single-responsibility helpers; a base class accumulating unrelated conveniences is
  split like any other class ([coding style](coding-style.md#1-the-central-rule) §1 red flags apply to
  test code).
- **If mocking hurts, fix the seam, not the test.** A painful mock setup means the
  production boundary is wrong — redesign the seam instead of layering test helpers
  over it.

## 5. xUnit mechanics

- A new test is named `{Symbol}_Should_{Expected_Behavior}[_When_{Condition}]`; an existing one keeps its
  name. Symbol names stay intact as one token (`SetClientRegion`, `NuGet`); every other word is
  underscore-separated and starts with a capital. Test classes are `{Sut}Tests`, one class per file; promote
  a SUT to a folder with per-area test files only when it outgrows comfortable navigation.
- xUnit creates a fresh instance per test: setup belongs in the constructor or `IAsyncLifetime`; no
  state carried between tests, no shared mutable fields.
- Assertions state intent in the test body; behavior tests never snapshot.
- Collections and `DisableParallelization` order tests inside one host only. A test that changes the
  environment of its process belongs to the collection that never runs in parallel. A test whose load a
  runner cannot carry beside another host's timed tests runs in a pass of its own
  ([quality gates](quality-gates.md)): the Native AOT executables.
- The test hosts of two projects or target frameworks can run at the same time. A resource that two of them
  must not use at once takes a lock that works between processes and that the operating system releases with
  a dead process.
- A test releases every thread, handle, process and container it starts, directly or through a fixture.
- A test does not block a thread-pool thread on a release that another pool item must perform; it
  holds the blocking side on a dedicated thread, unless the product itself runs that side on the
  pool.
- A proof that a path leaves no handle behind counts only the kinds that path creates, and compares them
  exactly. A whole-process count is never the measure: it moves with the runtime's own thread churn. A
  wait before the count is for an asynchronous release the path starts and names, and for nothing else.
- Pass `TestContext.Current.CancellationToken` to each call that accepts a token, as `xUnit1051` requires.
  The analyzer inspects test methods, not the helpers they call, so a helper takes a `CancellationToken`
  parameter and passes it to every call inside. Teardown that must still remove resources after a
  cancellation, and containers that a collection fixture shares, do not take the test token.

## 6. Owned emulators are hermetic

A live test runs against an emulator its fixture owns, and that emulator may read nothing the fixture
did not put there. No request of a test may reach AWS. No test, and no developer running `dotnet test`,
exports anything to make that true; the only exception is the LocalStack token, which activates the
current image.

- **One environment policy.** Each test project has one scope for the process environment:
  `AwsEnvironmentScope` in the unit tests, `ProcessEnvironmentScope` with `RegionTestEnvironment` in the
  integration tests. It clears the variables that can choose an endpoint, a region or a profile, the two
  that name the profile files among them, switches the EC2 metadata service off, and restores everything at
  the end. A variable that can steer a client at the developer's account belongs there. What the scopes
  leave out today is in the list of [rules that are not in force yet](quality-gates.md#analyzer-policy).
- **The host's own environment is scrubbed first.** A child process inherits whatever is not set, so a
  test that starts one builds the child's environment and names what it passes. It prints names, never
  values.
- **The boundary is checked, not assumed.** `EmulatorEgressGuard` stands in the pipeline of every AWS SDK
  client of the functional tests and the probes. Just before the request leaves, it rejects a target that is
  neither a loopback host nor a registered emulator, unless the client sends it through a registered
  emulator as proxy, and it switches redirects off. An offline test stops the signed request in
  `RequestCapture`, so nothing is sent.
- **Explicit test credentials.** Fixtures and probes set their own. The library takes credentials only from
  its session options, never from the developer's profile.
- **A client names its endpoint and region.** The fixture gives the mapped address of its container. A
  test passes another one only when that is its subject.
- **A cleanup that can fail is seen.** It stands in a fixture, in `DisposeAsync` or in a `using`, and its
  exception fails the run. A temporary directory that cannot be deleted fails the run too.
- **An owned container or process never outlives its fixture.** Teardown ends every one that its test
  started and waits until it is finished. Each container has a unique name, and Testcontainers' resource
  reaper removes what a killed run left behind.
- **The event decides a verdict, never the clock.** A test whose verdict rests on a product bound passing,
  or not passing, runs that bound on a controlled time provider and moves it only after the event the
  verdict rests on. A test that needs the bound running first waits for the timer to be created. Every other
  upper bound in a test is a hang guard: it decides no verdict, and only a hang reaches it.
- **A wrapper's deadline stays above the bound it wraps.** When a test helper wraps an operation
  that has its own named bound, the wrapper's deadline stays above that bound, so the named failure
  is the one reported.
- **Fail fast, never skip.** A missing Docker engine, a missing token, or a contaminated environment is an
  instructive error, not a skipped test. A run without the token excludes those tests by trait
  ([quality gates](quality-gates.md)), and its report names them as not run.
- **Another emulator, the same boundary.** The shared scenarios run the same bodies and assertions against
  each emulator. A capability that only one backend has gets a test of its own; a common assertion is
  never relaxed for a backend.

## 7. Anti-patterns (never)

- Inline data dumps (§3).
- Real file I/O in a unit test.
- Count assertions against the service catalog — a count describes one snapshot, and a
  count test turns every legitimate refresh into noise.
- `Skip`. This document sanctions no skip mechanism; a missing prerequisite is an instructive failure (§6).
  A platform-gated leg is not a skip: it asserts the arm the platform can reach, names the branch it took,
  and both branches assert. Two cases exist: the live cases of the published `NativeAotTests` skip in their
  body when `LOCALSTACK_NATIVE_AOT_HOST` is not set, and `AwsStandardEndpointContractTests` skips an empty
  variable where the platform cannot hold one. A skipped live case is not evidence.
- Retrying, widening a bound for, or quarantining a flaky test. A flaky test is fixed at its root
  cause; a test is deleted only with evidence that its subject is gone, that another test proves
  the same thing, or that it protects nothing §1 names.
- A second helper for the same job, a resurrected retired helper, or infrastructure kept "just
  in case" — deleted code is recoverable from git.
- Testing library internals (the AWS SDK's conformance, xUnit itself, the BCL)
  — test our rules at our boundaries. A contract test of an AWS SDK behaviour that this library relies on
  is such a boundary.

## 8. Mutation proofs

A change to a rule about permissions, security, data loss, writes to a user's machine, or about work
that never ends or ends with a wrong or incomplete result carries one mutation proof for each rule
that it changes. A request that could leave the emulator for AWS is such a result. Other changes need
none. A planted fault that no test notices gets a test only when the behaviour is promised; otherwise one
sentence in the pull request says that it is not.

Invert or remove the rule in product code, show that a named test or other check fails for the
asserted reason, then restore it. A proof counts only when:

1. the slice is committed, or the mutated file holds no other uncommitted edit; the restore is by a
   saved copy or `git checkout HEAD --`, and the diff is byte-identical afterwards;
2. the mutated tree builds, and the record says whether it builds under the full analyzer build or
   only with `RunAnalyzers=false`. A mutant the full build rejects for a semantic diagnostic (dead
   code, a tautology, an unused member, a nullable error) is recorded as unreachable through that
   rule ID, not as a kill. A mutant rejected only for its spelling is re-spelled in an analyzer-clean
   form;
3. every binary the test exercises was rebuilt, including the probes' own copies;
4. it fails on every target framework the rule ships on;
5. a test run that prints no total, or a total of 0, is not a result.

Mutation-tool scores are advisory. A tool that compiles mutants without the analyzer wall reports
kills that the real build would reject, so its results are replayed through the full build before
anyone relies on them.

## Intended 3.0 to 4.0 differences

The [differential compatibility test](quality-gates.md) compares this source with the published 3.0.0 packages and fails on any difference that [`expected-differences.json`](../../tests/LocalStack.Client.Compatibility.Tests/expected-differences.json) does not list for the scenario's row of the [endpoint behavior table](../reference/endpoint-behavior.md). A pull request that changes behavior adds, changes or removes its row's deltas in the same pull request; a pull request that changes no behavior leaves the file alone. To record a change:

1. Run `dotnet test --project tests/LocalStack.Client.Compatibility.Tests/LocalStack.Client.Compatibility.Tests.csproj -c Release -f net10.0`. Each failure names the scenario, the row and the field, with the 3.0 and 3.1 values.
2. Check each value against the [endpoint behavior table](../reference/endpoint-behavior.md). A difference the table does not describe is a defect or a table change, not an expectation to copy.
3. Add one delta per field and value pair under the row: `{ "field": …, "from": <3.0 value>, "to": <4.0 value> }`, with `<absent>` for a field the version did not observe because its client creation failed. Values match exactly; there are no wildcards. Remove a delta that no longer happens. When a value differs only by runtime (a BCL message, for example), add one delta per lane with `"targetFramework": "<short TFM>"` (`net10.0`, `net472`); the property is compared exactly, and it limits both acceptance and the must-occur check to that lane, so do not list both lanes' values unscoped.
4. A new kind of usage gets its scenario group in [`tests/compat/scenarios.json`](../../tests/compat/scenarios.json), filed under the row it exercises. Both harnesses map it onto their own API in [`LibraryAdapter`](../../tests/compat/Shared/LibraryAdapter.cs); `unlisted` holds scenarios no row describes, which must stay unchanged.
5. A row whose 4.0 behavior waits for a task that has not landed gets `"pendingTask": "<task>: <reason>"`, the task being `T<n>`, `D<n>`, `O-<n>` or `Catalog PR <letter>`; open research gets `"pendingResearch": "<KL-n or O-n>: <reason>"`. Such a row pins today's behavior, not the table's 4.0 column, so a green run certifies the table except the pending rows, which the run lists. The pull request that lands the task replaces the row's deltas with the table's 4.0 column and removes the marker. A test rejects a marker without a task and reason, a row without a summary, and any unknown row property.

# Contributing to LocalStack .NET Client

Bug reports, documentation fixes, ideas and pull requests are welcome. A small fix needs no
agreement in advance.

You can contribute with Git and the .NET tools below. Whatever tools you use, AI tools included,
review your changes yourself before you submit them, and be ready to explain them.

## A small pull request

1. **Branch, or edit on GitHub.** Fork the repository. Clear the box "Copy the `master` branch
   only", because your fork needs `release/4.0` too. In your clone, create a branch from it:

   ```bash
   git checkout -b fix/short-description origin/release/4.0
   ```

   For a documentation fix, you can also edit the file on GitHub, which creates the fork and the
   branch for you.
2. **Change one thing.** A pull request that does one thing is reviewed sooner.
3. **Run the check that applies.**
   - A change to only Markdown files, `LICENSE` or the workflows and templates under `.github/`
     needs no local check. When you change a C# example of the root `README.md`, run the test that
     compiles it ([command](../docs/engineering/quality-gates.md#completion-gate)).
   - Any other change needs the local check: see [Build and test](#build-and-test).
4. **Open the pull request against the current integration branch, `release/4.0`.** `master` holds
   the last release. Fill in the [pull request template](PULL_REQUEST_TEMPLATE.md): what changed and
   why, the linked issue, and what you ran. Commit messages follow the rules under
   [Commits](#commits).

Then:

- **CI.** Your pull request shows the `CI result` check. A code change normally runs on Windows,
  Linux and macOS. A pull request that changes only Markdown or `LICENSE` skips the build and the
  tests, except when it changes the root `README.md`: a test compiles its C# examples, so when you
  change one, CI tells you whether it still builds.
- **Review.** The maintainer reviews the change. We aim to respond within 48 hours.
- **Merge.** When its `CI result` check is green and the review found nothing blocking, the pull
  request can merge. [Commits and CI](../docs/engineering/workflow.md#commits-and-ci) has the exact
  rules. The change is complete when the CI run of the merge commit is green. A merge of only
  Markdown and `LICENSE` starts no run.

For anything larger than a small fix, open an issue first, so that the approach is agreed before you
spend the time. Issues with the
[`good first issue`](https://github.com/localstack-dotnet/localstack-dotnet-client/labels/good%20first%20issue)
label, when there are any, are small, self-contained, and do not require reading the generator to
start.

The issue list holds work that a person outside the project can act on or follow. The maintainer's
own backlog is in the public
[organization roadmap](https://github.com/localstack-dotnet/.github/blob/main/ROADMAP.md).

To ask a question, use the
[Q&A discussions](https://github.com/localstack-dotnet/localstack-dotnet-client/discussions/categories/q-a).
To report a bug or propose a feature,
[open an issue](https://github.com/localstack-dotnet/localstack-dotnet-client/issues/new): for a
bug, with a small reproduction, the emulator and its version; for a feature, with what you want to
do. To report a vulnerability, follow [SECURITY.md](SECURITY.md); never open a public issue for one.

## Set up for a code change

You need:

- the .NET SDK that [`global.json`](../global.json) pins, and the latest .NET 10 runtime patch for
  the `net10.0` tests (the .NET 10 SDK carries it);
- [Node.js](https://nodejs.org/), for the clone detector of the local check;
- [Docker](https://docs.docker.com/get-docker/), for the functional tests only;
- Git.

Docker is there because the functional tests start real LocalStack and Floci containers. In your
clone:

```bash
git clone https://github.com/YOUR-USERNAME/localstack-dotnet-client.git
cd localstack-dotnet-client
dotnet tool restore
npm ci --prefix build/jscpd --ignore-scripts
```

`dotnet tool restore` installs the repository's local tools. The last line installs the clone
detector.

The tests against the current LocalStack image also need the environment variable
`LOCALSTACK_AUTH_TOKEN`. Without it each of them fails with an error that names it and says how to
leave them out. A run without them is local evidence only; CI runs them where it can read the token.
A pull request from a fork or from Dependabot cannot, so there they run after the merge.

## Build and test

Build, then run the tests you are working on. This runs every test whose full name contains
`SetClientRegion`:

```bash
./build.sh --target build
dotnet test --project tests/LocalStack.Client.Integration.Tests/LocalStack.Client.Integration.Tests.csproj --configuration Release --framework net10.0 --no-build --filter "FullyQualifiedName~SetClientRegion"
```

On Windows, use `.\build.ps1` in place of `./build.sh`. The tests use [xUnit v3](https://xunit.net/)
on Microsoft.Testing.Platform.

**Before you open a pull request for a code change, run the local check.**
[Completion gate](../docs/engineering/quality-gates.md#completion-gate) lists its steps and their
commands: the static steps, the repository's own checks, and every managed test project except the
functional tests. It also says which extra steps a change to packaging, to the generator or to the
creation of clients needs. Run it on a machine that is doing nothing else, because the tests with
containers have time limits.

The local check is not the verdict: CI is.

## What the analyzers ask of you

Every compiler and analyzer warning is an error, so the first build of new code can fail. A
diagnostic names the rule id and what the rule wants. Example diagnostic:

```text
error CA2007: Consider calling ConfigureAwait on the awaited task
```

| Rule id | What it asks |
|---|---|
| `CA2007`, `MA0004`, `VSTHRD111` | Product code awaits with `ConfigureAwait(false)`. Tests are exempt. |
| `CS1591` | A public type or member in product code has an XML documentation comment. Tests are exempt. |
| `RS0030` | The code calls a banned API. The message names the replacement. [`BannedSymbols.txt`](../BannedSymbols.txt) holds the list: for example, `DateTime.Now` is banned. |
| `WHITESPACE`, `IMPORTS` or an `IDE` id from `check-source` | Run `dotnet format whitespace LocalStack.slnx` and `dotnet format style LocalStack.slnx --severity warn`, then read the difference. |

Other ids come from the .NET SDK's analyzers (`CA`, `IDE`), Meziantou (`MA`), Roslynator (`RCS`),
Sonar (`S`), Visual Studio Threading (`VSTHRD`), and, in tests, xUnit (`xUnit`). The build reaches
the file system through Cake, not through `File`, `Directory` or `Path` directly.

When a rule fires:

1. **Fix the code.** The message nearly always says how.
2. **If the rule is wrong for valid code, say so** in your issue or pull request, with the rule id
   and a small example. The maintainer decides. The answer is a narrow exception for that one rule
   that names its reason.
3. **Do not silence the rule yourself.** A suppression of any kind (`#pragma warning disable`,
   `[SuppressMessage]`, `<NoWarn>`, an `.editorconfig` severity) needs the maintainer's approval and
   is named in the pull request description. `check-source` refuses the first three. An approved
   exception stands with its reason in `.editorconfig`, or in `.globalconfig` for a rule that must
   not even run.

Three other failures of the build and of the packing:

- **The public API text.** Text files in `PublicAPI/` of each package hold the public API. A
  deliberate change updates them in the same commit
  ([how](../docs/engineering/quality-gates.md#public-api)). An accidental change fails the build.
- **Package validation.** `dotnet pack` compares both packages with the last published release. A
  deliberate break needs a new major version and the maintainer's decision, and it updates the
  project's `CompatibilitySuppressions.xml` in the same commit. An accidental break fails the pack.
- **A target that does not compile.** The packages target `netstandard2.0`, `net472`
  (`LocalStack.Client` only), `net10.0` and `net11.0`. Code must build on every one of them. The
  `net472` tests run only on Windows, so on Linux or macOS your pull request's CI is the first place
  that runs them.

## What slopwatch asks of you

Slopwatch is a .NET tool that [`dotnet-tools.json`](../.config/dotnet-tools.json) pins. It is a step
of the local check, and CI runs it on every code change. It looks for shortcuts that make a build or
a test pass without fixing the cause. Its rules include:

- an empty `catch` block (`SW003`);
- an arbitrary delay in a test (`SW004`);
- a warning that a project file switches off (`SW005`).

It applies to every change, whoever or whatever wrote it. If it flags your change, fix the cause it
names. Where the flagged code is right, such as cleanup after the outcome is already decided, the
code carries a comment `slopwatch-ignore: SW003 …` with a reason that says where the failure is
observed. That is a suppression, so it needs the maintainer's approval like any other.
[`docs/engineering/slop-review.md`](../docs/engineering/slop-review.md#suppression-policy) owns the
policy.

## Rules for every change

- **Generated code changes through the generator.** A file `*.g.cs` under `src/LocalStack.Client` is
  never edited by hand. Change the generator, then run `./build.sh --target generate-catalog`.
  `catalog/ledger.json` is a release of the
  [AWS Service Ledger](https://github.com/localstack-dotnet/aws-service-ledger): correct a wrong
  service there, never here.
- **A behaviour change is proven.**
  [Testing style](../docs/engineering/testing-style.md#1-a-test-protects-the-product) says when the
  proof stays as a test, and has the conventions. No test is skipped, weakened or deleted to make
  the tests pass.
- **A change that a consumer can see** updates the README section that describes it, and adds an
  entry under "Unreleased" in `CHANGELOG.md`, in the same pull request.
- **Follow the code around your change.** [Coding style](../docs/engineering/coding-style.md) has
  the rules for hand-written code.
- **Keep scratch files** in a folder outside the checkout.

## Commits

- Use [Conventional Commits](https://www.conventionalcommits.org/): `feat`, `fix`, `perf`, `docs`,
  `test`, `refactor`, `build`, `ci` or `chore`. For example:
  `fix: keep the bucket region when RegionName is blank`.
- Commit messages and pull request descriptions carry no AI-attribution trailers: no co-author line
  for a tool, no session link, no "generated with" note.
- Never put `[skip ci]` in a commit. The `CI result` check would not report, and the pull request
  could not merge.

## License and conduct

By submitting a pull request, you agree to license your contribution under the
[MIT License](../LICENSE), the same terms as the rest of the project. There is no separate CLA.
Everyone who takes part follows the [Code of Conduct](CODE_OF_CONDUCT.md). Contributors appear on
the
[Contributors](https://github.com/localstack-dotnet/localstack-dotnet-client/graphs/contributors)
page, and the release notes name significant contributions.

## Rules of this repository

- The console applications in [`tests/sandboxes`](../tests/sandboxes) show the library from a consumer's side.
- **A test from a published release stays.** Ask the maintainer when you think one should go.

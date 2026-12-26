# Coding Style — hand-written code

Date: 2026-12-26

Binding authoring style for every hand-written line in this repository — product code,
`build/`, and tests. Generated output is governed by the generator that writes it.
This document governs what no tool can see: how code is decomposed, composed, and shaped.

## 1. The central rule

**Private methods are for local mechanics and narrative flow. Code that carries
behavior, policy, an algorithm, or a concept that deserves a name is extracted into a
named collaborator class.**

Private methods are right for:

- **Narrative helpers** — keeping a public method readable as a short story.
- **Local invariants** — internal state handling no other class needs.
- **Small technical details** — repeated mechanics with no domain meaning.

Red flags that demand extraction:

1. Private methods calling each other in chains — a workflow engine hiding in a class.
2. A private method containing a business rule, a policy, or a branching algorithm.
3. Five or more parameters — the parameter list is a class asking to exist.
4. Mutating three or more fields — temporal coupling.
5. The urge to unit-test a private method independently — extract it and test the class.
6. Generic, meaningless names on privates: `Process`, `Handle`, `Do`, `Execute`, `Run`.

Extraction targets by what the code *is*: a rule → `*Policy` / `*Validator`; an
algorithm → `*Classifier` / `*Calculator` / `*Normalizer`; a traversal → `*Walker` /
`*Projector`; an assembly job → `*Builder` / `*Composer`. Name the concept, not the
mechanism. A class is a unit of *meaning* with a testable contract — not a namespace
for a pile of static steps.

## 2. Interfaces, sealing, and dependency injection

- **Interfaces exist at seams**: filesystem, process, network, console, clock,
  environment, any external system, and cross-module boundaries — the places a test
  substitutes (Moq) or a composition swaps. A seam's interface lives in the
  owning slice's `Abstractions/` folder, next to what it abstracts.
- **Everything else is a `sealed class`.** Pure logic a test can construct directly
  gets no interface ceremony — no `IThing` for a single implementation nobody
  substitutes.
- **One exception: stateless policy is a `static class`.** A policy that is a pure function over the data it
  is given — no I/O, no collaborator, no mutable state — is a static class with static methods, because CA1822
  and S2325 make a member that touches no instance state static, and an instance the type would never use
  earns nothing. The moment a policy needs a collaborator, I/O or state, it becomes a sealed class that
  receives its collaborators through its constructor: from the `IServiceCollection` in
  `LocalStack.Client.Extensions`, and by hand-written composition in `LocalStack.Client`, which takes no DI
  dependency ([platform and packaging](../architecture/platform-and-packaging.md)).
- **Two homes are static because the language puts them there:** native interop declaration
  holders (the `LibraryImport`/`DllImport` entry points of one platform) and extension-method
  containers. They hold declarations and thin forwarding only; any policy or I/O around a native
  call lives in a sealed class behind a seam. A static class that performs I/O or takes a
  collaborator outside these two homes is a defect to fix, not a pattern to follow.
- **DI-first composition.** Every executable has exactly one composition root. For the build project that is
  `CakeHost` in `build/LocalStack.Build/Program.cs`, which registers each collaborator behind its seam and
  creates every task. Tasks and services receive dependencies through constructors — no service locators, no
  static mutable state, and no behavior on static classes beyond the stateless policies above. The composition
  root is wiring only: it may construct/register concrete adapters but performs no I/O itself. A project under
  `tests/sandboxes/` shows the shape a consumer writes, with the client calls in view: a console sample is
  exempt from this composition rule, and an app keeps its host's DI but need not extract policies for
  readability's sake.
- **Build composition is full-battery, not skeletal.** The maintainer chose Cake Frosting in place of a tools project of
  our own. The single root owns configuration
  and mutable invocation options where needed, every external seam (`IFileSystem`, `IProcessRunner`,
  `ICakeLog`), and application services. Build logging uses Cake's log end to end, at the level that the global
  `--verbosity` option sets. Tests
  start from the same production registration path, `AddLocalStack` and `AddAwsService` in Extensions, and replace
  seams after composition; they never reproduce the registration list in a parallel test-only root.
- **Cross-cutting build options live on the context** (configuration, force flags, test filters), never
  copy-pasted per task. Cake maps a task's exception to the exit code; tasks do not catch it. One owner in the
  composition root handles Ctrl+C, and SIGTERM on Linux and macOS; no task subscribes on its own.
- **Statics never perform outside-world operations.** The composition root may instantiate
  and register adapters; actual filesystem, console, time, environment, process, and network
  work occurs only through injected seams. In the build project, `BannedSymbols.Build.txt` enforces the
  filesystem half mechanically.

## 3. Signature hygiene

- **No tuple returns** across class boundaries — a result worth returning is worth a
  named record. Tuples are tolerated only inside a method body.
- **No concrete collection parameters** (`List<T>`, `Dictionary<K,V>`) on non-private
  members — accept `IReadOnlyList<T>` / `IReadOnlyDictionary<K,V>` /
  `IEnumerable<T>` or a domain type. Collaborators that own mutable private
  state return a snapshot or a read-only view appropriate to that ownership boundary.
- **A parameter cluster traveling together is a record asking to exist** — the same
  three values on four signatures means the domain grew a concept the code has not
  named yet.
- **Guard public inputs** with BCL throw-helpers; assert internal invariants with
  `Debug.Assert` - the repository's defensive-programming default
  ([`quality-gates.md`](quality-gates.md)).
- Immutability by default: records with `required`/`init`; name actual collection ownership
  rather than treating `IReadOnly*` as a deep-immutability guarantee. Domain types choose stronger ownership only
  when a concrete consumer or concurrency boundary requires it.
- **Regular expressions:** a regex whose pattern matches in linear time and whose input is
  repository-pinned or test-local passes `Timeout.Infinite` (`matchTimeoutMilliseconds:`), or
  `Regex.InfiniteMatchTimeout` where the API takes a `TimeSpan`. A regex over untrusted input, or
  one whose pattern can backtrack superlinearly, keeps a finite timeout with its reason beside it.
  The match timeout is wall-clock: on a linear pattern over pinned input it guards nothing and fails
  on a stalled runner.

## 4. Layout

- **Vertical feature slices as folders**: a feature's types live together under its
  folder (`Clients/`, `Endpoints/`, …), never in horizontal
  type-kind buckets spanning the project.
- **Within a slice, conventional groups**: `Models/` (or the slice's domain-record
  folder) for data shapes, `Abstractions/` for its seams, `Internal/` for the slice's
  implementation where the slice also has a public surface. Similar things sit together; a
  reader predicts where a type lives before opening the tree.
- **The shipped packages slice by feature.** Namespaces are API surface and
  folders are placement: a public type keeps the namespace that a release gave it (`LocalStack.Client.Contracts`,
  `.Options`, `.Models`, `.Enums`, `.Exceptions`, `.Utils`) wherever its file lives, so moving a file
  never changes a public namespace.
- A root `Internal/` contains area folders only; machinery used by one slice
  lives in that slice.
- **A test project mirrors the layout of the project under test**: the folder path of a
  SUT predicts the folder path of its tests ([`testing-style.md`](testing-style.md) owns the rule).
- File = type (MA0048) holds everywhere; folder = namespace holds for every type whose namespace no release
  published.
  This document adds the *placement* discipline analyzers cannot see.
- **Split before it hurts:** a class approaching a few hundred lines, or a folder
  flattening into dozens of siblings, is a slice asking to be verticalized. Growth is
  handled by extraction and sub-foldering at the moment of pressure, not by a rewrite
  after the pain.

## 5. Simplicity, calibrated

Take from minimalist ecosystems the product discipline — small surface, few concepts,
no speculative abstraction. Do not take their function-soup idiom into C#: this
repository writes classicist .NET — classes and interfaces, DI, detailed tests against
seams. Both failure modes are named so neither wins:

- **Private-method soup**: one giant class, dozens of private/static steps, `List`
  parameters and tuple returns threading state through a hidden workflow — untestable
  except end-to-end. A known LLM-generation failure mode; review rejects it on sight.
- **Enterprise cosplay**: interfaces, factories, and layers wrapped around code with
  one caller and one shape. Extraction needs a *reason* from §1's red flags; a seam
  needs a *substitution* someone actually performs.

## 6. Enforcement

The analyzer wall already carries part of this document: MA0051 (method length), CA1501, CA1502
and CA1505 (inheritance depth, cyclomatic complexity, maintainability),
MA0048 (one type per file), CA1062 (guards). No rule measures class length; review enforces what this document
states and the wall does not measure — and in agent-driven development, the executing
agent's plan carries these rules as constraints, so violations are defects, not style
preferences.

## 7. Rules of this repository

- **Start with the consumer call.** Core owns the service catalog, session and endpoint selection;
  Extensions owns registration and configuration binding.
- **A public interface of a package lives in its `Contracts/` folder,** the namespace that a release published. It
  is the exception to the `Abstractions/` rule of §2, which holds for every internal seam.
- **Shared code that also compiles for `net472` and `netstandard2.0`** guards by hand where those frameworks lack the
  throw-helper of §3.
- **A Cake task receives the `BuildContext` in `Run`.** It hands a service only what that service needs.
- **Review a change to client creation on every path:** the generic factory, the generated registry and
  the JIT fallback. A fix to one path does not qualify the others.
- **Parameter names, defaults, overload resolution, option precedence and DI lifetimes are consumer
  contracts.** Adding an optional parameter changes an existing binary signature. Exercise affected
  existing call sites, including `Type` and generic overloads, before describing a change as
  compatible. Append enum members, never renumber them.
- **Use language features that compile against every affected reference assembly.** Keep
  runtime-specific APIs behind the existing target boundary; no polyfill, reflection or generated code
  merely for newer notation.
- **Prefer the AWS SDK's public contract.** An unavoidable upstream workaround records the upstream
  issue or proposed report, a contract test that signals upstream drift, the removal condition and its
  documentation owner.
- **A line reads in one step.** A nested or awaited expression gets its own variable, an empty line
  stands before an `if`, and a `using` directive replaces a qualified type name, unless two types share
  the name.

Some build code breaks §2 today, and new code does not add to it. `ConsoleHelper` writes to the console and
`PackageOperations` packs and publishes, both as static classes. `BuildContext` creates its services, and
`TestRun` and `GitCommit` receive the whole context.

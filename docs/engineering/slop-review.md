# Slop Review

Date: 2026-12-26

What slop means in this repository, how to recognize it, and the rubric that every change and every review
applies. It complements [`coding-style.md`](coding-style.md) and [`testing-style.md`](testing-style.md): they
say how to write code and tests, and this file says how to recognize text that should not have been written.

## Definition

**Slop** is code, a test, configuration or prose whose cost to verify and maintain exceeds the
value it adds. It compiles, passes the gate and looks plausible, yet it has at least one of these
properties:

- **removable:** deleting or simplifying it loses no behaviour and no information;
- **unrequested:** no stated purpose of the change needs it;
- **out of place:** it ignores an existing API, seam, convention or canon rule;
- **unproven:** no check would fail if it were wrong, or its author cannot explain it.

Every line that is merged needs someone who can vouch for it.

Slop differs from technical debt. Debt is a deliberate, priced trade-off that announces itself
through friction. Slop is usually nobody's decision. It looks clean and green, and it grows with
volume and with parallel work that cannot see its own prior art. It is prevented at the gate and
swept continuously; it is not paid down later.

## Not slop here

These look like slop to a generic pass and are not:

- `ConfigureAwait(false)` in product code: the analyzer policy requires it.
- A one-implementation internal interface that tests substitute. It is a seam ([`coding-style.md`](coding-style.md)
  §2), though R2 below still applies when it duplicates a BCL abstraction.
- Generated output's own shape. It is judged as shipped product, and fixed in the generator,
  never by hand.
- A faithful port of upstream behaviour that canon records ([client runtime](../architecture/client-runtime.md)).
- An `#if` that an analyzer rule forces on one target framework.
- A suppression that follows the suppression policy below.

## Catalog

Each pattern has an ID that reviews and findings cite. Severity follows impact: **H** hides wrong
behaviour or makes a gate lie, **M** costs maintainability or consistency across slices, and **L**
is noise.

### Production code

| ID | Pattern | Sev |
|---|---|---|
| SLOP-01 | A parallel abstraction for a concern that an existing API, the AWS SDK or a seam already covers | M |
| SLOP-02 | A near-duplicate helper or idiom in another slice | M |
| SLOP-03 | A speculative abstraction: an interface, factory or options type with no named reason | M |
| SLOP-04 | A one-call wrapper that adds no policy, or a half-applied abstraction | L–M |
| SLOP-05 | Misplaced defence: guards on internal invariants, missing guards at real boundaries | L / H |
| SLOP-06 | Error masking: catch and continue, catch and return a default, a comment-only catch | H |
| SLOP-07 | A silent fallback chain that turns a failure into a valid-looking result | H |
| SLOP-08 | A null-forgiving `!` with no stated guarantee | M |
| SLOP-09 | Comment slop: restating, history narration, plan residue, a stale rationale | L / M when stale |
| SLOP-10 | Dead code and leftovers from an abandoned approach | M |
| SLOP-11 | Scope creep: a drive-by rewrite, an unrequested option or feature | M |
| SLOP-12 | `CancellationToken.None` or `default` passed to get past a rule | M |
| SLOP-13 | Background work with no owner and no fault path | M–H |
| SLOP-14 | A policy literal repeated instead of one named constant | L–M |
| SLOP-15 | Private-method soup: stateful chains spread over many small members | M |
| SLOP-16 | Suppression sprawl: thresholds raised, one rule silenced through several channels | H |
| SLOP-17 | An unverified claim: a knob, flag, rule ID or number nobody checked | M–H |
| SLOP-18 | Generic naming and boolean parameters that hide intent | L |
| SLOP-19 | Reinventing what the BCL already provides | L–M |
| SLOP-20 | Async elision applied inconsistently | L |
| SLOP-21 | A target-framework or OS `#if` that duplicates a platform helper | M |
| SLOP-22 | A process, handle or disposable with no named owner | H |
| SLOP-23 | Suppression rot: an exemption that no longer suppresses anything, or whose reason is false | M |

### Tests

| ID | Pattern | Sev |
|---|---|---|
| SLOP-T01 | An expected value taken from running our own implementation | H |
| SLOP-T02 | A test weakened or edited to go green, or production code special-cased for a test | H |
| SLOP-T03 | A hollow or boolean-collapsed assertion, or a branch whose defect no check would catch | M–H |
| SLOP-T04 | Copy-pasted arrange instead of a builder | M |
| SLOP-T05 | Redundant tests and oversized test classes | M |
| SLOP-T06 | Asserting implementation detail instead of the contract | L–M |
| SLOP-T07 | A verdict decided by the clock | M–H |
| SLOP-T08 | A test for a case the public contract cannot produce | L |
| SLOP-T09 | Snapshot auto-accept | H |
| SLOP-T10 | A test of a test helper that could not silently give a wrong result | M |

### Prose, configuration and generator

| ID | Pattern | Sev |
|---|---|---|
| SLOP-P01 | A copied canon rule that drifts from its owner | M |
| SLOP-P02 | Configuration appended instead of merged: duplicate globs, repeated reasons | L |
| SLOP-P03 | Filler in commits, pull requests and ADRs | L |
| SLOP-P04 | An XML summary that only restates the member name | L |
| SLOP-P05 | Mechanism narrated in a public `<summary>`, where it reads as contract | M |
| SLOP-G1 | Generator input rows that apply one rule over and over instead of a mechanical rule | M |
| SLOP-G2 | A generator input row whose value the generator can already derive | M |
| SLOP-G3 | A magic marker written in several generator files instead of one owner | L–M |
| SLOP-G4 | A fixed per-operation template that a shared base could carry | M |
| SLOP-G5 | Placeholder XML summaries in generated output | M |

## Rubric

Apply the rubric per file or per slice, after the gate is green. Do not flag what the gate already
catches. Each item is pass, fail or not applicable, and a fail names its reason.

### Production code

- **R1. It earns its place.** Deleting or simplifying the construct would lose behaviour or
  information. A wrapper exists because it adds policy, such as error mapping that callers rely on.
- **R2. One abstraction per concern.** Look in the BCL, the AWS SDK and the existing seams first. A
  substituted seam that duplicates `TimeProvider`, for example, fails this item even though it
  passes R3.
- **R3. Every interface names its reason:** a seam that tests substitute, a public extension
  point, or DI composition.
- **R4. Guard at boundaries, trust nullable annotations inside.** Public entry points guard their
  arguments. Internal code does not re-check what the annotations prove.
- **R5. No masked errors.** A catch rethrows, filters, or converts the error into a typed outcome
  the caller sees. It never returns a default. A best-effort swallow follows the suppression policy
  below.
- **R6. No silent fallback.** A degraded path is visible to the caller or in the result.
- **R7. Every `!` states its guarantee** in one sentence, or it goes.
- **R8. Cancellation flows.** `CancellationToken.None` appears only with a stated reason, for
  example a shutdown that must finish after the caller cancelled.
- **R9. Comments say why, in the present tense.** No restating, no plan numbers, no history, no
  documentation paths ([`documentation.md`](documentation.md), References). A rationale stays true for the code beside
  it.
- **R10. One source per policy constant,** including values that parity with the AWS SDK fixes.
- **R11. Scope.** Every hunk traces to the stated purpose of the change.
- **R12. Suppressions follow the policy below.**
- **R13. Background work has an owner and a fault path.** A task that is started and not awaited
  is either stored and observed by its owner, or its comment states what owns it and where its
  faults go, and the code backs that claim.
- **R14. A multi-target fork earns its place.** Each `#if` names the API gap that the
  shared helpers do not cover, or the analyzer rule that forces it. A gap that stays open is
  recorded in [platform and packaging](../architecture/platform-and-packaging.md), with what was tried.
- **R15. Every process, handle and disposable has a named owner.** No disposable is captured by a
  discarded task.

### Tests

- **T1. The oracle comes from upstream evidence:** the AWS SDK's source or documentation, or an observed
  request kept as test data. It is never pasted from our own output.
- **T2. The test fails if the change is reverted.** A fix shows red, then green. Characterization
  tests that pin behaviour a rewrite keeps are proven by a named mutant instead of T2's
  red-then-green.
- **T3. Assertions state intent and print a useful failure.** A collection assertion reports the
  elements it saw; `Assert.True(x.Any(…))` reports only `False`.
- **T4. Arrange goes through builders.**
- **T5. Existing assertions are not weakened** in a fix without a recorded decision and the upstream
  evidence that the old expectation was wrong.
- **T6. Assert the contract,** not implementation detail.
- **T7. The event decides, never the clock** ([`testing-style.md`](testing-style.md) §6).
- **T8. The case is reachable** through the public contract or the wire format.
- **T9. Tests of string-shaping code cover the boundaries:** separators at both ends, and escape
  characters next to quotes.
- **T10. It earns its place.** Deleting the test would let a named defect through unnoticed
  ([`testing-style.md`](testing-style.md) §1).

### Prose and configuration

- **P1.** One canonical home, with relays elsewhere. No duplicated globs or conditions, and one
  shared reason instead of copies.
- **P2.** A `<summary>` says what the member is for, in more than its name, in about 40 words or
  fewer. Mechanism detail goes in `<remarks>`.
- **P3.** A new claim that the AWS SDK, LocalStack or Floci cannot do something gives or links the result of
  each check ([workflow](workflow.md#claims-about-the-aws-sdk-localstack-and-floci)).

## Suppression policy

A suppression silences a gate, so it is rare and visible:

- **It names the rule and its reason,** and the reason is true for the code beside it.
- **It has the maintainer's approval.** A new suppression is called out in the pull request body.
- **One channel per rule per file.** The channels are:
  - `[SlopwatchSuppress]` and `slopwatch-ignore`;
  - `#pragma warning disable`;
  - `[SuppressMessage]`;
  - `.editorconfig` severities, `.globalconfig` and `<NoWarn>`.
- **A best-effort swallow** is a failure the caller cannot act on, such as cleanup after the
  outcome is already decided. It uses a reason-bearing `slopwatch-ignore: SW003` comment that
  says where the failure is observed. A discarded `Try…` result is not a substitute.
- **A suppression that no longer suppresses anything is removed,** and so is one whose reason is
  no longer true.

The preferred order is the code fix, then a narrow per-rule arbitration that names the winning rule
([`quality-gates.md`](quality-gates.md), Analyzer policy), then a suppression.

## How review uses this

- A review of a design, a plan or a feature first compares it with the [vision](../VISION.md): which services,
  creation paths or upstream behaviour it serves, and what it leaves out without saying so.
- Every review also answers "what can be deleted?". A finding that asks for one more guard or test
  names the realistic failure it prevents.
- A reviewer judges independently before reading the pull request description, cites catalog IDs
  and rubric items, and flags only what is above a confidence bar.
- A reviewer from a different model family than the author's reviews every change that a model
  drafted.
- Every finding the change does not fix gets a record ([`workflow.md`](workflow.md), Findings).

## Gardening

After a wave of work, one pass over the commits, reverts and review findings:

1. A mistake that happened twice is a class. Fix the class, not the instance.
2. Take the highest level that works: remove the second way of doing it, then a type or analyzer,
   then a guard whose message names the fix, then a test of behaviour. Prose comes last, and only
   for a judgement call, because nothing fails when a contributor skips it.
3. Show that a new guard fails on the real mistake.
4. Delete the prose that a guard now enforces.
5. When a kind of slop keeps coming back, find the instruction that asks for it (a template, a brief,
   a rule here) and fix that too. Deletion alone does not last.

After every release, prune the tests once; the published ones stay, by the decision below. Count the tests and
lines added since the last release, find out why they were added, and delete those that protect nothing
[`testing-style.md`](testing-style.md) §1 names.

Before tests are deleted in bulk, two independent readers judge each one, agents from two different
model families. Only a test that both would delete is a candidate. If it covers something that §1
protects, break that with all the proposed deletions applied: when no other check fails, the test
stays.

### Published tests stay

This is a rule of this repository, decided by the maintainer. A test that shipped in a published release is not
removed, merged, skipped or weakened, and what it runs on stays with it. A preview is no release. A test that was
moved, renamed or split since then is still published. That another test catches the same defect changes nothing.
Whoever thinks that one should go asks the maintainer.

Newer tests are pruned without asking. The pull request names each one, the defect it caught, and what catches
that defect now. Without a second model family there is no bulk deletion.

## Rules of this repository

**Not slop here,** beside the list above:

- a test that shipped in a published release;
- one case per creation path or target framework, where each path has its own code;
- similar literals that stand for different contracts, such as the pins of an independent package consumer.

**Catalog:**

| ID | Pattern | Sev |
|---|---|---|
| SLOP-24 | A client that can reach real AWS while LocalStack is enabled | H |

**Rubric:**

- **R16. Every creation path agrees.** The generic factory, the generated registry, the fallback and
  both packages give the same endpoint, region, credentials and errors, and none silently leaves for
  AWS.
- For the promise to stay compatible with the last release, that release is the oracle of T1.

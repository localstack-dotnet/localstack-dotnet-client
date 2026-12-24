# Slop review

Date: 2026-12-22

What slop means here, how to recognize it, and the checklist every change and every review
applies. [Coding style](coding-style.md) and [testing style](testing-style.md) say how to write
code and tests; this page says how to recognize what should not have been written.

## Definition

**Slop** is code, a test, configuration, or prose that costs more to check and maintain than it
gives. It compiles, passes the checks, and looks plausible, yet at least one of these is true:

- **Removable:** deleting or simplifying it loses no behavior and no information.
- **Unrequested:** no stated purpose of the change needs it.
- **Out of place:** it ignores an existing API, seam, convention, or rule.
- **Unproven:** no check would fail if it were wrong, or its author cannot explain it.

Every merged line needs someone who can vouch for it. Slop is not debt: debt is a deliberate
trade-off with a name, an owner, and a closing condition.

## Not slop here

- A test that shipped in a published release ([gardening](#gardening)).
- Similar literals that stand for different contracts, such as the pins of an independent package
  consumer.
- One case per creation path or target framework, where each path has its own code.
- A compatibility member that protects a caller of an earlier release.
- A narrow upstream workaround recorded as [coding style](coding-style.md) asks.
- A suppression that follows the [suppression policy](#suppression-policy).

## Catalog

Reviews and findings cite these IDs. Severity follows impact: **H** hides wrong behavior or makes
a check lie, **M** costs maintainability, **L** is noise.

### Code

| ID | Pattern | Severity |
| --- | --- | --- |
| C01 | A second way to do what an existing API, the AWS SDK, or the base class library already does | M |
| C02 | A near copy of a helper or rule on another creation path or in the other package | M |
| C03 | An interface, factory, option, or layer with no caller that needs it | M |
| C04 | A wrapper that renames a call and adds no rule | L |
| C05 | A chain of private helpers that hides a rule or threads state | M |
| C06 | An error that is caught and ignored, or turned into a default | H |
| C07 | A fallback to another endpoint that looks like success | H |
| C08 | A client that can reach real AWS while LocalStack is enabled | H |
| C09 | Cancellation that is dropped, or `CancellationToken.None` without a reason | M |
| C10 | Background work, a process, or a disposable without a named owner; a changed DI lifetime | H |
| C11 | A null-forgiving `!` without a stated guarantee | M |
| C12 | A guard on something the types already prove, or no guard at a public boundary | L / H |
| C13 | An option, feature, or rewrite that the change did not ask for | M |
| C14 | Dead code, or what an abandoned approach left behind | M |
| C15 | A rule value or key repeated instead of one named owner | M |
| C16 | A claim, setting, or number that nobody checked | H |
| C17 | A suppression that hides a valid finding, or no longer suppresses anything | H |

### Tests

| ID | Pattern | Severity |
| --- | --- | --- |
| T01 | An expected value copied from the output of the code under test | H |
| T02 | A test weakened, skipped, or removed to make a run green | H |
| T03 | An assertion that reports only `false`, or checks presence instead of the outcome | M |
| T04 | A test that repeats what another test, the compiler, or a baseline already checks | M |
| T05 | A result decided by elapsed time instead of an event | H |
| T06 | A test of private shape, of upstream behavior, or of a case no caller can produce | L |
| T07 | A copied arrangement instead of a shared fixture or scenario body | M |
| T08 | A test of a test helper that could not silently give a wrong result | M |

### Build, CI, and prose

| ID | Pattern | Severity |
| --- | --- | --- |
| B01 | A framework list, version, or branch name copied from the file that owns it | M |
| B02 | Build, test, or package logic in a workflow instead of Cake | M |
| B03 | A hand-written setup step beside a supported tool or SDK mechanism | M |
| D01 | A rule or fact written in a second place | M |
| D02 | A comment that restates the code, tells its history, or carries a plan, task, or question code | L |
| D03 | An XML summary that only repeats the member's name | L |
| D04 | Filler in a commit, a pull request, or a document | L |

## Rubric

Apply it after the checks are green, and do not repeat what they already report. Each item
passes, fails, or does not apply. A failure names its reason.

### Code

- **R1. It earns its place.** Deleting or simplifying it would lose behavior or information.
- **R2. One way per concern.** The AWS SDK, the base class library, and existing seams were checked first.
- **R3. Every interface and option has a caller** that substitutes it or sets it.
- **R4. Guard at boundaries, trust the types inside.**
- **R5. No hidden error and no silent fallback.** A degraded path is visible to the caller.
- **R6. Every path agrees.** The generic factory, the generated registry, the fallback, and both
  packages give the same endpoint, region, credentials, and errors, and none silently leaves for AWS.
- **R7. Success, failure, cancellation, and cleanup** were each followed to their end, and
  everything started has an owner.
- **R8. One owner per value and rule.**
- **R9. Comments say why, in the present tense,** and stand on their own.
- **R10. Scope.** Every hunk serves the stated purpose.
- **R11. Suppressions follow the policy below.**

### Tests

- **V1. It protects something** that [testing style](testing-style.md#a-test-protects-the-product) names.
- **V2. It fails when the change is reverted,** for the asserted reason.
- **V3. The expected result comes from the contract,** not from our own output.
- **V4. A failure says what was seen:** the client, the framework, and the value.
- **V5. The event decides, never the clock.**
- **V6. Existing assertions are not weakened** without evidence that the old expectation was wrong.
- **V7. The case can happen** through the public contract.

### What can be deleted?

Every review answers this for the code, tests, configuration, and prose in the diff. A finding that
asks for one more guard or test names the realistic failure it prevents. A diff that removes or
weakens a test follows the [gardening](#gardening) rules.

## Gardening

Slop grows back from the instruction that asks for it. After each wave of work, and after every release, the project lead makes one pass over the commits, the review findings and the tests added:

1. A mistake that happened twice is a class. Fix the class: remove the second way of doing it, then use a type or an analyzer, then a repository check, then a test. Prose comes last.
2. Show that a new check fails on the real mistake, and delete the prose it replaces.
3. Find the instruction that asked for the slop (a template, a brief, a rule here) and change it.

Tests are pruned under these rules:

- **Published tests stay.** A test that is in the latest stable release tag is outside this pass, and so is the infrastructure it uses; previews do not count as a release. A published test that was moved, renamed, split, or merged since then is still published: trace it with Git history, and treat it as published when unsure. That another test catches the same defect is no reason to remove it. Only the maintainer decides about one. The [published test check](quality-gates.md#published-tests) compares them with the release.
- **Newer tests are pruned without asking.** One goes when it protects nothing that [testing style](testing-style.md#a-test-protects-the-product) names. The pull request names it, the defect it caught, and what catches that defect now.
- **In bulk, two readers judge each test,** agents from two different model families. Only a test that both would remove is a candidate. Then break the behavior it covers with all proposed removals applied: when no other check fails, the test stays. Without a second model family there is no bulk removal.

## Suppression policy

Fix the code first. When rules conflict or a tool is wrong, use the narrowest suppression:

- It names the rule and its reason, and the reason is true for the code beside it. A baseline is not a reason.
- It uses one mechanism per rule and file, and is never widened to cover a new failure.
- It names the condition that removes it, and goes when that condition holds.
- The maintainer approves each new one. The pull request lists it, with the exact diagnostic and the
  affected scope.

## Apply the rubric to the diff

1. Read the complete diff before its description: deletions, project files, and workflow conditions included.
2. For a design, plan, or feature, compare it with the [vision](../VISION.md) first.
3. Compare the scenarios that actually ran, not just the exit codes. A catalog entry or a constructed client is no evidence that an emulator operation works.
4. Report each finding at its file and line, with its ID, its impact, and the smallest correction. A finding that stays open gets a record with its owner and closing condition.

A scanner checks only its own patterns. Review covers the rest.

## Known scanner limits

Slopwatch 0.5.0 reports both the polling interval and `ConfigureAwait(false)` for one CloudFormation delay ([upstream #169](https://github.com/Aaronontheweb/dotnet-slopwatch/issues/169)). Once #169 is fixed **and the repository pin includes the fix**, remove the duplicate-report check. Review the actual polling intervals separately: each waits for a service state, not for elapsed time to prove success.

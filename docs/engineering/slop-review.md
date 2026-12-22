# Reviewing the diff

Read every hunk, including deletions and workflow conditions. For each new helper, option, fixture or document, identify the caller or decision that would be lost without it.

- **Ownership:** trace package floors, framework lists, emulator settings and build steps to their owners. Similar literals that represent different contracts (for example an independent package consumer's pins) need not be deduplicated.
- **Correctness:** follow both client factories, competing configuration, failure and cleanup. Watch for fallback to another endpoint, a catch that masks failure or a changed DI lifetime.
- **Evidence:** account for deleted, skipped and weakened assertions by name. Compare the scenarios that actually ran, not just the exit codes. A service-catalog entry and a successful client constructor are not evidence that an emulator operation works.
- **Deletion:** answer "what can be deleted?" in every review: what this diff makes unnecessary, and what in it could go. A finding that asks for one more guard or test names the realistic failure it prevents.
- **Suppressions:** fix a valid finding. For a false positive or genuine rule conflict, identify the rule, narrow scope, evidence and removal condition. A baseline is not an explanation. Do not widen a suppression to cover a new failure.

Record each unresolved finding with its impact, evidence, owner and closure condition. CI checks only its executed gates; a passing scanner does not review the diff.

## Gardening

Slop grows back from the instruction that asks for it. After each wave of work, and after every release, the project lead makes one pass over the commits, the review findings and the tests added:

1. A mistake that happened twice is a class. Fix the class: remove the second way of doing it, then use a type or an analyzer, then a repository check, then a test. Prose comes last.
2. Show that a new check fails on the real mistake, and delete the prose it replaces.
3. Find the instruction that asked for the slop (a template, a brief, a rule here) and change it.

Before tests are deleted in bulk, two independent readers judge each one, and only a test that both would delete is a candidate. With all deletions applied, break the behavior each group protected: when no other check fails at its assertion, the best test of the group stays.

## Known scanner limits

Slopwatch 0.5.0 reports both the polling interval and `ConfigureAwait(false)` for one CloudFormation delay ([upstream #169](https://github.com/Aaronontheweb/dotnet-slopwatch/issues/169)). Once #169 is fixed **and the repository pin includes the fix**, remove the duplicate-report check. Review the actual polling intervals separately: each waits for a service state, not for elapsed time to prove success.

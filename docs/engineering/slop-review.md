# Reviewing the diff

Read every hunk, including deletions and workflow conditions. For each new helper, option, fixture or document, identify the caller or decision that would be lost without it.

- **Ownership:** trace package floors, framework lists, emulator settings and build steps to their owners. Similar literals that represent different contracts (for example an independent package consumer's pins) need not be deduplicated.
- **Correctness:** follow both client factories, competing configuration, failure and cleanup. Watch for fallback to another endpoint, a catch that masks failure or a changed DI lifetime.
- **Evidence:** account for deleted, skipped and weakened assertions by name. Compare the scenarios that actually ran, not just the exit codes. A service-catalog entry and a successful client constructor are not evidence that an emulator operation works.
- **Suppressions:** fix a valid finding. For a false positive or genuine rule conflict, identify the rule, narrow scope, evidence and removal condition. A baseline is not an explanation. Do not widen a suppression to cover a new failure.

Record each unresolved finding with its impact, evidence, owner and closure condition. CI checks only its executed gates; a passing scanner does not review the diff.

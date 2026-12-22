# Coding style

Start with the consumer call. Core owns the service catalog, session and endpoint selection; Extensions owns registration and configuration binding. Keep a private helper for local mechanics. Extract a policy when it has independent inputs, an observable outcome and a name a caller would recognize. Introduce an interface when a caller actually substitutes or implements it.

Review changes to `Session` across the generic factory, generated registry and JIT fallback. A fix to one path does not qualify the others. A catalog addition goes through the [maintenance playbook](maintenance-playbook.md); append enum members rather than renumbering existing ones.

Treat parameter names, defaults, overload resolution, option precedence and DI lifetimes as consumer contracts. Adding an optional parameter changes an existing binary signature. Exercise affected existing call sites, including `Type` and generic overloads, before describing a change as compatible. Preserve the Core/Extensions friend-assembly contract and the [package minimums](../architecture/platform-and-packaging.md).

[`.editorconfig`](../../.editorconfig) owns formatting, style and analyzer rules, and `check-format` and the build enforce them ([analyzer policy](quality-gates.md#analyzer-policy)). Fix the cause of a finding. A rule that is wrong for a file follows the [suppression policy](slop-review.md#suppression-policy).

Use language features that compile against every affected reference assembly. Keep runtime-specific APIs behind the existing target boundary; avoid a polyfill, reflection or generated code merely for newer notation. Prefer the upstream public SDK contract. For an unavoidable upstream workaround, record the upstream issue or proposed report, a contract test that signals upstream drift, the removal condition and its documentation owner.

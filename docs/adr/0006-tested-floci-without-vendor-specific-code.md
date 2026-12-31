# Test Floci as a backend without vendor-specific product code

Date: 2026-11-29

Floci, an AWS emulator that needs no token, is a tested backend: every common functional scenario runs on it and on LocalStack. The product code has no Floci-specific code and no option that names an emulator. A client that knew the emulator would send nothing else, because Floci answers to LocalStack's client conventions ([migrating from LocalStack](https://floci.io/floci/getting-started/migrate-from-localstack/)) and accepts any non-empty credentials.

A public claim about a backend reaches as far as the scenarios that pass on it in CI. A shared assertion is never relaxed to make one backend pass; behavior that only one backend has gets its own test.

## Alternatives

- **An option such as `Emulator = Floci`.** It would only select defaults that both emulators accept, and it is public API that cannot go without a break.
- **Reading `FLOCI_*` variables.** They shape the URLs that the emulator returns. The variable that Floci names for clients is `AWS_ENDPOINT_URL`, which [endpoint precedence](0005-endpoint-precedence-and-signing-region.md) honors.
- **Detection and readiness helpers.** Floci reports a service as `running` when it is enabled, not when it has started, so a general helper would mislead. Readiness belongs to the host that starts the emulator.

## Consequences

- The default proxy mode relies on behavior that Floci does not document, so a Floci release can change it. The scenarios run in both modes, and the explicit endpoint is the way out.
- A Floci release can turn CI red without a change here.

The [quality gates](../engineering/quality-gates.md) own the test matrix, and the [maintenance playbook](../engineering/maintenance-playbook.md) owns the image versions.

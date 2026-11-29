# Test Floci as a backend without vendor-specific product code

Status: accepted (3.1, implementation pending)

Floci, a token-free AWS emulator, is a tested backend of this library: the shared functional matrix runs every common scenario against legacy LocalStack, current LocalStack and Floci, and the public support statement follows those results. The product code gets no Floci-specific code and no option that names an emulator. On the wire Floci presents the contract the library already uses, so the only thing that differs between backends is the container under test.

**Current and pending.** Today Floci runs in one scenario, the [identical dual configuration](../engineering/quality-gates.md) regression, against a [digest-pinned image](../../tests/LocalStack.Client.Functional.Tests/TestConstants.cs); that result does not establish general Floci service support. The shared matrix and the README *Emulators* section arrive with 3.1.

## What "tested backend" means

- Every common scenario of the functional matrix runs on every backend. Behavior that exists on one backend only gets its own dedicated tests, and a shared assertion is never relaxed to make a backend pass.
- A public support claim reaches only as far as passing scenarios in CI. The README's *Emulators* section carries a Floci setup example and a table of tested scenarios that links to the tests; no public Floci claim is made before those scenarios pass in CI. Catalog membership and a green client-construction test are not operation coverage.
- Backend-specific *test* code (a fixture, an image pin, a TLS setting) is expected and allowed. The prohibition covers the shipped packages only.

## Why no vendor-specific code

Floci copies LocalStack's client-facing conventions on the server side: edge port 4566, the `localhost.localstack.cloud` names, `/_localstack/health`, and translation of `LOCALSTACK_HOST`, `EDGE_PORT` and `USE_SSL` inside the container ([migrating from LocalStack](https://floci.io/floci/getting-started/migrate-from-localstack/)), and it accepts any non-empty credentials ([AWS setup](https://floci.io/floci/getting-started/aws-setup/)). Its own recommended SDK setup is the AWS-standard `AWS_ENDPOINT_URL`, which the library now [honors](0005-endpoint-precedence-and-signing-region.md). Nothing a client could learn from knowing the emulator would change what it sends.

## Alternatives

- **An emulator option** (for example `Emulator = Floci`). Rejected: it would only select defaults, such as credentials, that both emulators already accept, and it adds public API that cannot be removed without a break.
- **Reading `FLOCI_*` variables.** Rejected: `FLOCI_BASE_URL` and `FLOCI_HOSTNAME` shape URLs the emulator returns and are container settings, and the endpoint variable Floci advertises to clients is `AWS_ENDPOINT_URL` itself.
- **Emulator detection and readiness helpers.** Rejected for the library: Floci reports a service as `running` when it is enabled, not when it has started, so a generic helper would mislead; readiness belongs to the hosting integration, not to client construction.
- **Support claims without a matrix, or per-backend relaxed assertions.** Rejected: they let a claim outrun its evidence, which is the failure this decision guards against.

## Trade-offs and limits

- **Default proxy mode relies on behavior Floci does not document.** The library's default sends absolute-form requests through the emulator as an HTTP forward proxy. It works on the tested Floci release and the tests pin that, but Floci's documented setup is the explicit endpoint, so a Floci release could change the proxy path without notice. The matrix is the safeguard, and the explicit-endpoint paths in [ADR 0005](0005-endpoint-precedence-and-signing-region.md) are the documented fallback.
- **TLS is off by default on Floci**, so `UseSsl` must be false against a default instance and a presigned URL needs `Protocol = HTTP`. Signature validation is also off by default; with it on, credentials must match on any emulator.
- **Cost.** The matrix multiplies container starts by backend and runtime profile, and a Floci release can fail the lane without any library change. The image is pinned by digest to a multi-platform index so a rerun tests the same bytes on both CPU architectures.
- **Scope.** Only the AWS side is covered. Floci's Azure emulator is outside this library.

The image selection and test runtime policy are owned by the [maintenance playbook](../engineering/maintenance-playbook.md) and the [quality gates](../engineering/quality-gates.md).

# Preserve AWS Setup registration behavior and protect the local route

Date: 2026-12-20

Applications using our registrations in both environments should keep AWS Setup's service keys, lifetimes, options factories and callbacks when emulation is off. Mirror registrations with the existing `Aws` spelling rather than duplicating the SDK's configuration readers or expanding the LocalStack aliases. AWS-mode callbacks use Setup's public factory directly because the old wrapper cannot carry a callback.

In local mode `Session` implements an opt-in `IConfigurableSession` rather than adding required members to `ISession`. Resolve the [endpoint](0005-endpoint-precedence-and-signing-region.md) before invoking the callback: reading `ServiceURL` too early can consume the SDK's lazy lookup. Reject changes to the selected route because restoring the URL or region would clear the other. Reapply S3 path style.

The [registration guide](../architecture/extensions-and-composition.md) covers replacement services and older compiler binding. [Parity tests](../../tests/LocalStack.Client.Extensions.Tests/AwsSetupParityTests.cs) compare both directions and check that each exception still exists; the [maintenance playbook](../engineering/maintenance-playbook.md) owns the response to drift.

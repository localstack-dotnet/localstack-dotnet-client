# Share AWS service identities and keep client creation independent

Date: 2026-12-23

The [session](../architecture/client-runtime.md#endpoint-catalog) creates a client for an AWS service with or without a catalog entry. AWS adds services faster than any list here can follow, and only the emulator knows what it supports. The session asks `IConfig.GetAwsServiceEndpoint` first, so a custom mapping keeps working. If that returns null, it uses the configured host, scheme and edge port without inventing an enum member. [Endpoint precedence and signing](0005-endpoint-precedence-and-signing-region.md) apply on either path. The public lookup can still return null.

Client and Aspire Hosting generate their own enums from the same [AWS Service Ledger](https://github.com/localstack-dotnet/aws-service-ledger/blob/release/1.0/README.md#consumer-contract). Each pins a verified copy by release, commit, schema and checksum. Keeping service IDs, enum names and ordinals stable protects existing callers while each product can update independently. Hand-maintained copies drift, and sharing a runtime assembly would couple the products' releases. A service that AWS removed from its SDK keeps its entry, because an application can still use the last package.

Client uses the catalog for metadata and documentation. Hosting needs both backend keys and evidence that the selected backend reports them. A Floci listing can exist without a visible health key; visibility comes from `includeInStatus` in the matching source snapshot. Neither a CLI spelling nor a vendor listing proves that an operation works. [Backend tests](0006-tested-floci-without-vendor-specific-code.md) establish that evidence.

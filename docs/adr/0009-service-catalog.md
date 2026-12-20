# Share AWS service identities and keep client creation independent

Status: accepted (3.1, implementation pending)

The [current session](../architecture/client-runtime.md#endpoint-catalog) requires a local mapping and throws `NotSupportedClientException` when the lookup returns no endpoint. In 3.1 a missing catalog entry alone must no longer prevent the SDK from constructing a client. Ask `IConfig.GetAwsServiceEndpoint` first, so a custom mapping keeps working. If it returns null, use the configured host, scheme and edge port without inventing an enum member. Apply [endpoint precedence and signing](0005-endpoint-precedence-and-signing-region.md) on either path. The public lookup can still return null.

Client and Aspire Hosting will generate their own enums from the same [AWS Service Ledger](https://github.com/localstack-dotnet/aws-service-ledger/blob/release/1.0/README.md#consumer-contract). Each pins a verified copy by release, commit, schema and checksum. Keeping service IDs, enum names and ordinals stable protects existing callers while each product can update independently. Hand-maintained copies drift, and sharing a runtime assembly would couple the products' releases.

Client uses the catalog for metadata and documentation. Hosting needs both backend keys and evidence that the selected backend reports them. A Floci listing can exist without a visible health key; visibility comes from `includeInStatus` in the matching source snapshot. Neither a CLI spelling nor a vendor listing proves that an operation works. [Backend tests](0006-tested-floci-without-vendor-specific-code.md) establish that evidence.

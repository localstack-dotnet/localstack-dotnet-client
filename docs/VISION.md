# Vision

Date: 2026-12-22

**Existing AWS SDK for .NET code runs against LocalStack, Floci or real AWS by changing only
configuration.**

## Who it is for

.NET developers who use the AWS SDK and want to develop and test on their own machine, with or without
Aspire, from .NET Framework to the current .NET.

## What done means

- Every AWS service in the shared [service ledger](https://github.com/localstack-dotnet/aws-service-ledger)
  has a working client on every creation path, or the reason why not is written down.
- Each client reaches the configured endpoint, signs for the configured region, and behaves as the
  [endpoint behavior reference](reference/endpoint-behavior.md) says.
- Code that works on the previous release keeps working. A difference is deliberate and listed there.

## What it is not

- Not an emulator, and no promise that an emulator implements an operation.
- Not a wrapper around the AWS SDK. Developers get the SDK's own clients.
- Not required by the Aspire packages. They pass the environment variables this library reads and do
  not depend on it.

## How it is used

- Every design, plan and brief starts with the bold sentence above, word for word.
- Work that does not serve it starts only when the maintainer decides so.
- What a plan leaves out or postpones is written in it.
- Only the maintainer changes this page.

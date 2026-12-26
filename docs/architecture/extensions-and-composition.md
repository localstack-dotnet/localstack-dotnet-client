# Extensions and application composition

Date: 2026-12-26

`LocalStack.Client.Extensions` brings the core package to .NET configuration and dependency injection. The [client runtime](client-runtime.md) owns the creation of a client for an emulator; this page owns what an application registers.

**Configuration.** [`AddLocalStack(IConfiguration)`](../../src/LocalStack.Client.Extensions/ServiceCollectionExtensions.cs) binds the `LocalStack` section to `LocalStackOptions`, `SessionOptions` and `ConfigOptions`. [`LocalStackOptionsBinder`](../../src/LocalStack.Client.Extensions/LocalStackOptionsBinder.cs) reads the known keys without reflection. It runs inside the framework's `Configure` step, so post-configuration, validation and caching work as for every other option. The session and configuration objects inside `LocalStackOptions` are other instances than the options that are registered on their own.

**Services.** It registers `IConfig` as transient, and `ISessionReflection`, `ISession` and `IAwsClientFactoryWrapper` as singletons. Both ways to create a client are then ready; the registration does not turn the emulator on.

**The switch.** `AddAwsService<TService>` registers a service interface, as a singleton by default. When a client is resolved, `UseLocalStack` decides:

- `true`: `Session.CreateClientByInterface<TService>`.
- `false`, the default: [`AwsClientFactoryWrapper`](../../src/LocalStack.Client.Extensions/AwsClientFactoryWrapper.cs) creates an ordinary AWS client.

`AddAWSServiceLocalStack<TService>` is another name for the same registration, **not** a way around the switch. The endpoint settings, such as `UseServiceUrl`, apply after the switch and only to clients for an emulator.

**AWS mode.** The wrapper takes the client factory from the SDK's public `AddAWSService<TService>` registration and calls it with the original `IServiceProvider`. So the SDK's options, configuration and logger work, without private members of the SDK and without a second provider. Explicit options win over the defaults of the provider, the outer registration owns the lifetime, and an exception of the factory arrives in a `TargetInvocationException`. [ADR 0002](../adr/0002-aws-setup-constructor-compatibility.md) says why.

**Callbacks.** With a `configAction`, AWS mode calls the SDK's callback factory directly, because `IAwsClientFactoryWrapper` has no parameter for it. LocalStack mode ignores `AWSOptions` and gives the callback to the [session](client-runtime.md#client-creation). An `ISession` that does not implement `IConfigurableSession` throws `LocalStackClientConfigurationException` when the client is resolved.

**Overloads.** The [registration methods](../../README.md#registering-clients) mirror AWS Setup, with its options factories, its `TryAdd` forms and, on the modern targets, its keyed forms. The key takes part in the lookup and in the search for duplicates; the client factory gets the original provider. The callback overloads have a lower overload priority, so an existing call with options still binds to the options overload on C# 13 and later. See [ADR 0010](../adr/0010-registration-callbacks.md).

namespace LocalStack.Client.Compat.Harness;

/// <summary>How the scenario creates its client.</summary>
internal static class CreationPaths
{
    /// <summary><c>Session.CreateClientByInterface&lt;TClient&gt;()</c>.</summary>
    public const string Interface = "Interface";

    /// <summary><c>Session.CreateClientByInterface(Type)</c>.</summary>
    public const string InterfaceType = "InterfaceType";

    /// <summary><c>Session.CreateClientByImplementation(Type)</c>.</summary>
    public const string Implementation = "Implementation";

    /// <summary><c>SessionStandalone.Init()…Create().CreateClientByInterface&lt;TClient&gt;()</c>.</summary>
    public const string Standalone = "Standalone";

    /// <summary><c>AddLocalStack</c> plus <c>AddAwsService&lt;TService&gt;</c> with <c>UseLocalStack=true</c>.</summary>
    public const string DependencyInjection = "DependencyInjection";

    /// <summary><c>AddLocalStack</c> plus <c>AddAwsService&lt;TService&gt;</c> with <c>UseLocalStack=false</c>: AWS's own factory.</summary>
    public const string AwsFactory = "AwsFactory";

    /// <summary><c>new Session(…)</c> with an injected <c>ISessionReflection</c> that presets <c>ServiceURL</c>; by type.</summary>
    public const string InjectedReflection = "InjectedReflection";

    /// <summary>No client: the catalog row in <c>AwsServiceEndpointMetadata</c>.</summary>
    public const string Metadata = "Metadata";
}

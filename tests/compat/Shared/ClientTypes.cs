using System;

namespace LocalStack.Client.Compat.Harness;

/// <summary>The interface and implementation type of one AWS SDK service client.</summary>
internal sealed class ClientTypes
{
    public ClientTypes(Type serviceInterface, Type implementation)
    {
        ServiceInterface = serviceInterface;
        Implementation = implementation;
    }

    public Type ServiceInterface { get; }

    public Type Implementation { get; }
}

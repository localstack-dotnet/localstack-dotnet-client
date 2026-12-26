#if NET10_0_OR_GREATER
using System.Threading.Tasks;
using LocalStack.Client.Utils;
using LocalStack.Tests.Common.Mocks.MockServiceClients;

namespace LocalStack.Client.Tests;

/// <summary>The two places that all threads of an application share. A web application creates its clients in parallel at its first requests.</summary>
public sealed class SharedStateTests
{
    private const int NumberOfRegions = 4000;

    [Fact]
    public void Registry_Should_Keep_Every_Client_That_Threads_Register_At_Once()
    {
        // The registry keeps whatever type it gets, so 4,096 pairs of simple types stand in for clients.
        Type[] parts = [.. typeof(object).Assembly.GetExportedTypes().Where(IsSimpleValue).Take(64)];
        Type[] clients = [.. parts.SelectMany(_ => parts, (first, second) => typeof(Tuple<,>).MakeGenericType(first, second))];

        Parallel.ForEach(clients, client => GeneratedClientRegistry.RegisterClient(client, () => null!, () => null!, (_, _) => null));

        Assert.DoesNotContain(clients, client => !GeneratedClientRegistry.TryGetClient(client, out _));
    }

    [Fact]
    public void Region_Question_Should_Get_One_Answer_When_Threads_Ask_At_Once()
    {
        var config = MockClientConfig.CreateDefaultMockClientConfig();
        RegionEndpoint[] regions = [.. Enumerable.Range(0, NumberOfRegions).Select(number => RegionEndpoint.GetBySystemName($"xx-test-{number}"))];
        var answers = new bool[NumberOfRegions];

        Parallel.For(0, NumberOfRegions, index => answers[index] = RegionEndpointRejection.Rejects(config, MockClientConfig.CreateDefaultMockClientConfig, regions[index]));

        Assert.DoesNotContain(true, answers);
    }

    private static bool IsSimpleValue(Type type) => type is { IsValueType: true, IsGenericTypeDefinition: false, IsByRefLike: false } && type != typeof(void);
}
#endif

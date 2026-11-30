using System.Linq;
using System.Reflection;

namespace LocalStack.Client.Tests.ConfigTests;

/// <summary>
/// Pins the internal <c>ConfigOptions.ApplyConfiguration</c> as LocalStack.Client.Extensions 3.0 calls it through
/// <c>InternalsVisibleTo</c>: an Extensions 3.0 binary next to a newer Core binary binds to this exact signature, so a change
/// here breaks it at run time with <see cref="MissingMethodException" />, not at compile time. Add a new member instead, as
/// <c>ApplyServiceUrl</c> does.
/// </summary>
public sealed class ConfigOptionsFriendContractTests
{
    [Fact]
    public void ApplyConfiguration_Should_Keep_The_Signature_Extensions_3_0_Binds_To()
    {
        MethodInfo method = Assert.Single(typeof(ConfigOptions).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public),
            candidate => string.Equals(candidate.Name, "ApplyConfiguration", StringComparison.Ordinal));
        ParameterInfo[] parameters = method.GetParameters();

        Assert.True(method.IsAssembly, "ApplyConfiguration must stay internal, reached through InternalsVisibleTo.");
        Assert.Equal(typeof(void), method.ReturnType);
        Assert.Equal([typeof(string), typeof(bool?), typeof(bool?), typeof(int?)], parameters.Select(parameter => parameter.ParameterType));
        Assert.Equal(["localStackHost", "useSsl", "useLegacyPorts", "edgePort"], parameters.Select(parameter => parameter.Name), StringComparer.Ordinal);
        Assert.All(parameters, parameter => Assert.True(parameter.IsOptional && parameter.DefaultValue is null, $"{parameter.Name} must stay optional with a null default."));
    }
}

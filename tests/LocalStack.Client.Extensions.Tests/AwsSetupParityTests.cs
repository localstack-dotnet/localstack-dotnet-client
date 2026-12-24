using System.Linq;
using System.Runtime.CompilerServices;

namespace LocalStack.Client.Extensions.Tests;

public sealed class AwsSetupParityTests
{
    private static readonly MethodInfo[] Aws = typeof(AWSOptions).Assembly.GetExportedTypes()
        .Where(type => type.IsAbstract && type.IsSealed)
        .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
        .Where(method => method.IsDefined(typeof(ExtensionAttribute))).ToArray();

    private static readonly MethodInfo[] Local = typeof(ServiceCollectionExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static);

    // These two configuration readers remain available from Setup. Neither registers services.
    private static bool Reader(MethodInfo method)
    {
        if (method.Name is not "GetAWSOptions" || method.ReturnType != typeof(AWSOptions))
        {
            return false;
        }

        ParameterInfo[] parameters = method.GetParameters();
        return parameters.Length is 1 or 2 && parameters[0].ParameterType == typeof(IConfiguration)
            && (parameters.Length == 1 || parameters[1].ParameterType == typeof(string));
    }

    // The mode switch and the four existing readability aliases have no AWS equivalents.
    private static bool LocalOnly(MethodInfo method) =>
        method.Name is "AddLocalStack" or "AddAWSServiceLocalStack" or "TryAddAWSServiceLocalStack";

    [Fact]
    public void Every_Aws_Registration_Should_Have_A_Mirror() =>
        Assert.Empty(Aws.Where(m => !Reader(m)).Select(Signature).Except(Local.Select(Signature), StringComparer.Ordinal));

    [Fact]
    public void Every_Mirror_Should_Match_An_Aws_Registration() =>
        Assert.Empty(Local.Where(m => !LocalOnly(m)).Select(Signature).Except(Aws.Select(Signature), StringComparer.Ordinal));

    [Fact]
    public void Exceptions_Should_Match_Only_The_Two_Readers_And_Existing_Local_Methods()
    {
        Assert.Equal([1, 2], Aws.Where(Reader).Select(m => m.GetParameters().Length).Order());
        Assert.Equal(["AddAWSServiceLocalStack", "AddAWSServiceLocalStack", "AddLocalStack", "TryAddAWSServiceLocalStack", "TryAddAWSServiceLocalStack"],
            Local.Where(LocalOnly).Select(m => m.Name).Order(StringComparer.Ordinal), StringComparer.Ordinal);
    }

    [Fact]
    public void Only_The_Eight_Callback_Shapes_Should_Have_Lower_Priority()
    {
        var callbacks = Local.Where(m => m.GetParameters().Any(p => p.Name is "configAction")).ToArray();
        Assert.Equal(8, callbacks.Length);
        foreach (MethodInfo method in Local)
        {
            int? priority = method.GetCustomAttribute<OverloadResolutionPriorityAttribute>()?.Priority;
            Assert.Equal(callbacks.Contains(method) ? -1 : (int?)null, priority);
        }
    }

    [Fact]
    public void Every_Registration_Should_Produce_The_Same_Descriptor_As_Setup()
    {
        var mirrors = Local.Where(m => !LocalOnly(m)).ToDictionary(Signature, StringComparer.Ordinal);
        foreach (MethodInfo method in Aws.Where(m => !Reader(m)))
        {
            ServiceDescriptor expected = Describe(method);
            ServiceDescriptor actual = Describe(mirrors[Signature(method)]);
            Assert.Equal(expected.ServiceType, actual.ServiceType);
            Assert.Equal(expected.ServiceKey, actual.ServiceKey);
            Assert.Equal(expected.IsKeyedService, actual.IsKeyedService);
            Assert.Equal(expected.Lifetime, actual.Lifetime);
        }
    }

    private static ServiceDescriptor Describe(MethodInfo registration)
    {
        var services = new ServiceCollection();
        var options = new AWSOptions();
        Func<IServiceProvider, AWSOptions> factory = _ => options;
        Action<ClientConfig, IServiceProvider> callback = (config, _) => config.MaxErrorRetry = 2;
        object[] arguments = registration.GetParameters().Select<ParameterInfo, object>(parameter => parameter.Name switch
        {
            "collection" => services,
            "serviceKey" => "key",
            "options" => options,
            "implementationFactory" => factory,
            "lifetime" => ServiceLifetime.Scoped,
            "configAction" => callback,
            _ => throw new InvalidOperationException(parameter.Name),
        }).ToArray();
        MethodInfo method = registration.IsGenericMethod ? registration.MakeGenericMethod(typeof(IAmazonS3)) : registration;
        Assert.Same(services, method.Invoke(null, arguments));
        return Assert.Single(services);
    }

    private static string Signature(MethodInfo method)
    {
        string name = method.Name.Replace("AWS", "Aws", StringComparison.Ordinal);
        var constraints = method.GetGenericArguments().Select(t =>
            $"{t.GenericParameterAttributes}:{string.Join(",", t.GetGenericParameterConstraints().Select(TypeKey).Order(StringComparer.Ordinal))}");
        var parameters = method.GetParameters().Select(p =>
            $"{TypeKey(p.ParameterType)} {p.Name}:{p.IsOptional}:{p.HasDefaultValue}:{p.DefaultValue}");
        return $"{name}<{string.Join(";", constraints)}>({string.Join(", ", parameters)}):{TypeKey(method.ReturnType)}";
    }

    private static string TypeKey(Type type)
    {
        if (type.IsGenericParameter)
        {
            return $"T{type.GenericParameterPosition}";
        }
        return type.IsGenericType
            ? $"{type.GetGenericTypeDefinition().FullName}<{string.Join(",", type.GetGenericArguments().Select(TypeKey))}>"
            : type.ToString();
    }
}

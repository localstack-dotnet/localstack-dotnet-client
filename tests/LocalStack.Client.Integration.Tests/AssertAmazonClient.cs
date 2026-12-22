namespace LocalStack.Client.Integration.Tests;

internal static class AssertAmazonClient
{
    public const string TestAwsRegion = "eu-central-1";

    // HTTPS alone selects a direct endpoint, so with it on no test here would see the proxy default or why a client has a service URL.
    public const bool UseSsl = false;

    /// <summary>The default LocalStack settings with <c>UseServiceUrl</c> on.</summary>
    public static ConfigOptions ServiceUrlSettingOptions() =>
        new(Constants.LocalStackHost, UseSsl, Constants.EdgePort, useServiceUrl: true);

    /// <summary>Creates a client and turns a creation failure into an assertion failure that shows the SDK's message.</summary>
    public static T Create<T>(Func<T> create)
    {
#if NETFRAMEWORK
        if (create == null)
        {
            throw new ArgumentNullException(nameof(create));
        }
#else
        ArgumentNullException.ThrowIfNull(create);
#endif
        T client = default!;
        Exception? failure = Record.Exception(() => client = create());
        Assert.True(failure is null, $"Creating the client failed: {failure}");

        return client;
    }

    public static void AssertClientConfiguration(AmazonServiceClient amazonServiceClient)
    {
#if NETFRAMEWORK
        if (amazonServiceClient == null)
        {
            throw new ArgumentNullException(nameof(amazonServiceClient));
        }
#else
        ArgumentNullException.ThrowIfNull(amazonServiceClient);
#endif

        IClientConfig clientConfig = amazonServiceClient.Config;

        if (clientConfig.ServiceURL != null)
        {
            string protocol = clientConfig.UseHttp ? "http" : "https";
            Assert.Equal($"{protocol}://{Constants.LocalStackHost}:{Constants.EdgePort}/", clientConfig.ServiceURL);
        }
        else
        {
            Assert.Equal(RegionEndpoint.GetBySystemName(TestAwsRegion), amazonServiceClient.Config.RegionEndpoint);
        }

        Assert.Equal(UseSsl, !clientConfig.UseHttp);

        PropertyInfo? forcePathStyleProperty = clientConfig.GetType().GetProperty("ForcePathStyle", BindingFlags.Public | BindingFlags.Instance);

        if (forcePathStyleProperty != null)
        {
            bool useForcePathStyle = forcePathStyleProperty.GetValue(clientConfig) is bool && (bool)forcePathStyleProperty.GetValue(clientConfig)!;
            Assert.True(useForcePathStyle);
        }

        if (clientConfig.ServiceURL != null)
        {
            // An explicit endpoint is never combined with the proxy and signs for the session's region.
            Assert.True(string.IsNullOrEmpty(clientConfig.ProxyHost));
            Assert.Equal(TestAwsRegion, clientConfig.AuthenticationRegion);
        }
        else
        {
            Assert.Equal(Constants.LocalStackHost, clientConfig.ProxyHost);
            Assert.Equal(Constants.EdgePort, clientConfig.ProxyPort);
        }
    }
}

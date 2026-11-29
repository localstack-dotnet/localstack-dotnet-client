namespace LocalStack.Client.Integration.Tests;

internal static class AssertAmazonClient
{
    public const string TestAwsRegion = "eu-central-1";
    public const bool UseSsl = true;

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

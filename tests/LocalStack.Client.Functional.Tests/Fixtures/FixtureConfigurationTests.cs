using System.Net.Sockets;
using LocalStack.Client.Functional.Tests.Scenarios;

namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(FixtureEnvironmentCollectionDefinition))]
public sealed class FixtureConfigurationTests
{
    [Fact]
    public void Fixture_Connection_Settings_Should_Override_The_Environment()
    {
        var overrides = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["LocalStack__UseLocalStack"] = "false",
            ["LocalStack__Config__LocalStackHost"] = "remote.invalid",
            ["LocalStack__Config__EdgePort"] = "1",
            ["LocalStack__Config__UseSsl"] = "true",
            ["LocalStack__Config__UseLegacyPorts"] = "true",
            ["LocalStack__Session__AwsAccessKeyId"] = "ambient-key",
            ["LocalStack__Session__AwsAccessKey"] = "ambient-secret",
            ["LocalStack__Session__AwsSessionToken"] = "ambient-token",
            ["LocalStack__Session__RegionName"] = "us-west-2",
        };
        Dictionary<string, string?> previous = overrides.Keys.ToDictionary(
            key => key, Environment.GetEnvironmentVariable, StringComparer.Ordinal);

        try
        {
            foreach (KeyValuePair<string, string> item in overrides)
            {
                Environment.SetEnvironmentVariable(item.Key, item.Value);
            }

            IConfiguration configuration = TestFixture.CreateConfigureAppConfiguration(
                TestConstants.LocalStackConfig, new Uri("http://127.0.0.1:12345")).Build();

            Assert.Equal("12345", configuration["LocalStack:Config:EdgePort"]);
            Assert.Equal("true", configuration["LocalStack:UseLocalStack"], ignoreCase: true);
            Assert.Equal("127.0.0.1", configuration["LocalStack:Config:LocalStackHost"]);
            Assert.Equal("false", configuration["LocalStack:Config:UseSsl"], ignoreCase: true);
            Assert.Equal("false", configuration["LocalStack:Config:UseLegacyPorts"], ignoreCase: true);
            Assert.Equal("my-AwsAccessKeyId", configuration["LocalStack:Session:AwsAccessKeyId"]);
            Assert.Equal("my-AwsAccessKey", configuration["LocalStack:Session:AwsAccessKey"]);
            Assert.Equal("my-AwsSessionToken", configuration["LocalStack:Session:AwsSessionToken"]);
            Assert.Equal("eu-central-1", configuration["LocalStack:Session:RegionName"]);
        }
        finally
        {
            foreach (KeyValuePair<string, string?> item in previous)
            {
                Environment.SetEnvironmentVariable(item.Key, item.Value);
            }
        }
    }

    [Fact]
    public async Task Scenario_Should_Send_Requests_To_The_Fixture_Despite_Aws_Endpoint_Overrides()
    {
        Dictionary<string, string> overrides = HostileEnvironment();
        Dictionary<string, string?> previous = overrides.Keys.ToDictionary(
            key => key, Environment.GetEnvironmentVariable, StringComparer.Ordinal);
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        try
        {
            foreach (KeyValuePair<string, string> item in overrides)
            {
                Environment.SetEnvironmentVariable(item.Key, item.Value);
            }

            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            var scenario = new ProbeScenario(new Uri($"http://127.0.0.1:{port}"));
            try
            {
                IAmazonSimpleNotificationService sns = scenario.Client;

                // Do not send any request unless the SDK ignored the hostile endpoint.
                Assert.Null(sns.Config.ServiceURL);
                Assert.Equal("127.0.0.1", sns.Config.ProxyHost);
                Assert.Equal(port, sns.Config.ProxyPort);
                Assert.Null(sns.Config.HttpClientFactory);
                IWebProxy? proxy = sns.Config.GetWebProxy();
                Assert.NotNull(proxy);
                var destination = new Uri("http://sns.eu-central-1.amazonaws.com/");
                Assert.False(proxy.IsBypassed(destination));
                Assert.Equal(new Uri($"http://127.0.0.1:{port}/"), proxy.GetProxy(destination));

                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                Task<ListTopicsResponse> request = sns.ListTopicsAsync(new ListTopicsRequest(), timeout.Token);
                (string? requestLine, string? authorization) = await RespondToRequestAsync(listener, timeout.Token);
                Assert.Contains("sns.eu-central-1.amazonaws.com", requestLine, StringComparison.Ordinal);
                Assert.Contains("Credential=my-AwsAccessKeyId/", authorization, StringComparison.Ordinal);
                Assert.Contains("/eu-central-1/sns/aws4_request", authorization, StringComparison.Ordinal);
                Assert.Equal(HttpStatusCode.OK, (await request.ConfigureAwait(true)).HttpStatusCode);
            }
            finally
            {
                await scenario.DisposeAsync().ConfigureAwait(true);
            }
        }
        finally
        {
            listener.Stop();
            foreach (KeyValuePair<string, string?> item in previous)
            {
                Environment.SetEnvironmentVariable(item.Key, item.Value);
            }
        }
    }

    private static async Task<(string? RequestLine, string? Authorization)> RespondToRequestAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        using TcpClient connection = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
        using NetworkStream stream = connection.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        string? requestLine = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        string? authorization = null;
        string? header;
        do
        {
            header = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (header?.StartsWith("Authorization:", StringComparison.OrdinalIgnoreCase) == true)
            {
                authorization = header;
            }
        }
        while (!string.IsNullOrEmpty(header));

        const string body = "<ListTopicsResponse xmlns=\"http://sns.amazonaws.com/doc/2010-03-31/\"><ListTopicsResult><Topics/></ListTopicsResult></ListTopicsResponse>";
        byte[] response = Encoding.UTF8.GetBytes(
            $"HTTP/1.1 200 OK\r\nContent-Type: text/xml\r\nContent-Length: {body.Length.ToString(CultureInfo.InvariantCulture)}\r\nConnection: close\r\n\r\n{body}");
        await stream.WriteAsync(response, cancellationToken).ConfigureAwait(false);
        return (requestLine, authorization);
    }

    private static Dictionary<string, string> HostileEnvironment() => new(StringComparer.Ordinal)
    {
        ["AWS_ENDPOINT_URL"] = "http://127.0.0.1:1",
        ["AWS_ENDPOINT_URL_SNS"] = "http://127.0.0.1:1",
        ["AWS_ENDPOINT_URL_SIMPLE_NOTIFICATION_SERVICE"] = "http://127.0.0.1:1",
        ["AWS_ACCESS_KEY_ID"] = "ambient-key",
        ["AWS_SECRET_ACCESS_KEY"] = "ambient-secret",
        ["AWS_SESSION_TOKEN"] = "ambient-token",
        ["AWS_REGION"] = "us-west-2",
        ["LocalStack__UseLocalStack"] = "false",
        ["LocalStack__Config__LocalStackHost"] = "remote.invalid",
        ["LocalStack__Config__EdgePort"] = "1",
    };

    private sealed class ProbeScenario(Uri endpoint) : BaseScenario(new ProbeFixture(endpoint))
    {
        public IAmazonSimpleNotificationService Client => GetScenarioClient<IAmazonSimpleNotificationService>();
    }

    private sealed class ProbeFixture(Uri endpoint) : IEmulatorFixture
    {
        public Uri HostEndpoint { get; } = endpoint;
    }
}

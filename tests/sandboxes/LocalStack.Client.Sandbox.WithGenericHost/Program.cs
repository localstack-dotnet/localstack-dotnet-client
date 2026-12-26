using System.Runtime;

Console.WriteLine("Press any key to start Sandbox application");
Console.ReadLine();

Console.WriteLine(Environment.OSVersion.VersionString);
Console.WriteLine(GetNetCoreVersion());

await new HostBuilder().ConfigureHostConfiguration(configHost => configHost.AddEnvironmentVariables())
                                        .ConfigureAppConfiguration((hostContext, builder) =>
                                        {
                                            builder.SetBasePath(Directory.GetCurrentDirectory());
                                            builder.AddJsonFile("appsettings.json", optional: true);
                                            builder.AddJsonFile($"appsettings.{hostContext.HostingEnvironment.EnvironmentName}.json", optional: true);
                                            builder.AddEnvironmentVariables();
                                            builder.AddCommandLine(args);
                                        })
                                        .ConfigureServices((hostContext, services) =>
                                        {
                                            services.AddLogging()
                                                    .AddLocalStack(hostContext.Configuration)
                                                    .AddAwsService<IAmazonS3>()
                                                    .AddHostedService(provider => new SampleS3Service(
                                                        provider.GetRequiredService<ILogger<SampleS3Service>>(),
                                                        provider.GetRequiredService<IHostApplicationLifetime>(),
                                                        provider.GetRequiredService<IAmazonS3>()));
                                        })
                                        .ConfigureLogging((_, configLogging) => { configLogging.AddConsole(); })
                                        .UseConsoleLifetime()
                                        .RunConsoleAsync().ConfigureAwait(false);

static string? GetNetCoreVersion()
{
    Assembly assembly = typeof(GCSettings).GetTypeInfo().Assembly;
    var separator = new[] { '/', '\\' };
    string[] assemblyPath = assembly.Location.Split(separator, StringSplitOptions.RemoveEmptyEntries);
    int netCoreAppIndex = Array.IndexOf(assemblyPath, "Microsoft.NETCore.App");

    if (netCoreAppIndex > 0 && netCoreAppIndex < assemblyPath.Length - 2)
    {
        return assemblyPath[netCoreAppIndex + 1];
    }

    return null;
}

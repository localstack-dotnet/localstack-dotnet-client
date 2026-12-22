using System.Runtime.CompilerServices;

namespace LocalStack.Client.Functional.Tests.Fixtures;

internal static class EgressGuardInstaller
{
    /// <summary>Runs when the test assembly loads, before any fixture or scenario can create an SDK client.</summary>
    [ModuleInitializer]
    internal static void Install() => EmulatorEgressGuard.Install();
}

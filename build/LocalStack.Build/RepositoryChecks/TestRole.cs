namespace LocalStack.Build.RepositoryChecks;

internal enum TestRole
{
    /// <summary>A method that no test framework calls.</summary>
    Helper,

    /// <summary>A constructor or <c>InitializeAsync</c>, which runs before each test of its class.</summary>
    Hook,

    /// <summary>A class that runs the tests it inherits, such as the scenarios of one emulator.</summary>
    Scenario,

    /// <summary>A method that the test framework runs.</summary>
    Test,
}

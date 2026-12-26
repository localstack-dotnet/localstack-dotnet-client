using LocalStack.Client.Tests.SessionTests;

namespace LocalStack.Client.Tests;

[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class ProcessEnvironmentScopeTests
{
    [Theory]
    [InlineData("AWS_WEB_IDENTITY_TOKEN_FILE")]
    [InlineData("AWS_CONTAINER_CREDENTIALS_FULL_URI")]
    [InlineData("AWS_NAME_THAT_NO_SDK_HAS_YET")]
    public void Scope_Should_Hide_A_Variable_Of_The_Developer_And_Bring_It_Back(string variable)
    {
        Environment.SetEnvironmentVariable(variable, "of-the-developer");

        try
        {
            using (ProcessEnvironmentScope.ForEndpointTests())
            {
                Assert.Null(Environment.GetEnvironmentVariable(variable));
            }

            Assert.Equal("of-the-developer", Environment.GetEnvironmentVariable(variable));
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    [Fact]
    public void Scope_Should_Remove_What_A_Test_Set_Inside_It()
    {
        using (ProcessEnvironmentScope.ForEndpointTests())
        {
            Environment.SetEnvironmentVariable("AWS_ENDPOINT_URL_LAMBDA", "http://inside-the-scope:4566");
        }

        Assert.Null(Environment.GetEnvironmentVariable("AWS_ENDPOINT_URL_LAMBDA"));
    }
}

namespace LocalStack.Client.Tests.SessionTests;

public class SessionOptionsTests
{
    [Fact]
    public void SessionOptions_Should_Have_The_Same_Defaults_From_Both_Constructors()
    {
        // One argument selects the constructor with optional parameters; two different ones leave no default untested.
        Assert.All(new[] { new SessionOptions(), new SessionOptions(Constants.AwsAccessKeyId), new SessionOptions(regionName: Constants.RegionName) }, sessionOptions =>
        {
            Assert.Equal(Constants.AwsAccessKeyId, sessionOptions.AwsAccessKeyId);
            Assert.Equal(Constants.AwsAccessKey, sessionOptions.AwsAccessKey);
            Assert.Equal(Constants.AwsSessionToken, sessionOptions.AwsSessionToken);
            Assert.Equal(Constants.RegionName, sessionOptions.RegionName);
        });
    }
}

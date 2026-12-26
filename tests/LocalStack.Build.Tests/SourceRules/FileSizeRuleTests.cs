using LocalStack.Build.SourceRules;

namespace LocalStack.Build.Tests.SourceRules;

public sealed class FileSizeRuleTests
{
    private const string PublishedTests = "tests/LocalStack.Client.Generators.Tests/GeneratorTests.cs";

    [Theory]
    [InlineData("src/A.cs", 801)]
    [InlineData(PublishedTests, 918)]
    public void Rule_Should_Refuse_One_Line_Too_Many(string path, int lines) => Assert.Single(FileSizeRule.Find(path, Lines(lines)));

    [Theory]
    [InlineData("src/A.cs", 800)]
    [InlineData(PublishedTests, 917)]
    public void Rule_Should_Accept_The_Limit_Itself(string path, int lines) => Assert.Empty(FileSizeRule.Find(path, Lines(lines)));

    [Fact]
    public void Rule_Should_Count_A_Last_Line_Without_A_Line_End() => Assert.Single(FileSizeRule.Find("src/A.cs", Lines(800) + "}"));

    private static string Lines(int number) => string.Concat(Enumerable.Repeat("//\n", number));
}

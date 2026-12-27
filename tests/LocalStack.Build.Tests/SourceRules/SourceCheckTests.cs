using LocalStack.Build.SourceRules;

namespace LocalStack.Build.Tests.SourceRules;

public sealed class SourceCheckTests
{
    private const string Planted = "#nullable disable\n";

    private readonly BuildScenario _scenario = new BuildScenario().With(".editorconfig", "root = true\n").With(".globalconfig", "is_global = true\n").With("src/A/A.cs", "namespace A;\n");

    [Theory]
    [InlineData("src/A/Deep/B.cs")]
    [InlineData("build/B.cs")]
    [InlineData("tests/common/B.cs")]
    public void Check_Should_Read_Every_Folder_Of_The_Source(string path)
    {
        var found = Assert.Single(new SourceCheck(_scenario.With(path, Planted).Context).Find());

        Assert.StartsWith($"{path}:1:", found, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("src/A/obj/Release/B.cs")]
    [InlineData("tests/A/bin/Release/B.cs")]
    [InlineData("src/LocalStack.Client/Enums/AwsService.g.cs")]
    public void Check_Should_Leave_Out_What_A_Tool_Writes(string path) => Assert.Empty(new SourceCheck(_scenario.With(path, Planted).Context).Find());

    [Theory]
    [InlineData("Directory.Build.props")]
    [InlineData("tests/Directory.Build.targets")]
    [InlineData("src/A/A.csproj")]
    public void Check_Should_Read_The_Files_Of_MSBuild(string path) =>
        Assert.Single(new SourceCheck(_scenario.With(path, "<Project><PropertyGroup><NoWarn>CA1000</NoWarn></PropertyGroup></Project>").Context).Find());

    [Theory]
    [InlineData("tests/.editorconfig")]
    [InlineData("src/A/.globalconfig")]
    [InlineData("src/A/review.globalconfig")]
    [InlineData("review.globalconfig")]
    [InlineData("Directory.Build.rsp")]
    public void Check_Should_Refuse_A_Second_Settings_File(string path)
    {
        var found = Assert.Single(new SourceCheck(_scenario.With(path, "is_global = true\n").Context).Find());

        Assert.StartsWith($"{path}: only", found, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("src/A/B.g.cs")]
    [InlineData("src/A/B.generated.cs")]
    [InlineData("tests/A/B.Designer.cs")]
    public void Check_Should_Refuse_A_Name_That_No_Analyzer_Reads(string path) =>
        Assert.StartsWith($"{path}: with this name", Assert.Single(new SourceCheck(_scenario.With(path, "namespace A;\n").Context).Find()), StringComparison.Ordinal);

    [Theory]
    [InlineData(".editorconfig")]
    [InlineData(".globalconfig")]
    public void Check_Should_Read_Both_Settings_Files(string path) =>
        Assert.Single(new SourceCheck(_scenario.With(path, "dotnet_diagnostic.CA1000.severity = none\n").Context).Find());

    [Fact]
    public void Check_Should_Fail_When_It_Finds_No_Source() =>
        Assert.Throws<CakeException>(new SourceCheck(new BuildScenario().With(".editorconfig", "root = true\n").Context).Find);
}

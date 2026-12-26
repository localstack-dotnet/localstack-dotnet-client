using LocalStack.Build.SourceRules;

namespace LocalStack.Build.Tests.SourceRules;

public sealed class AnalyzerSettingsRuleTests
{
    private const string Reason = "# The contract needs it. Winner: the contract.\n";
    private const string None = "dotnet_diagnostic.CA1000.severity = none\n";

    private static readonly string[] Files = ["src/A.cs", "src/deep/B.cs"];

    [Fact]
    public void Rule_Should_Accept_Exceptions_That_Name_Their_Files_And_Their_Winner() =>
        Assert.Empty(Find($"[*.cs]\n{None}\n{Reason}[src/{{A,deep/B}}.cs]\n{None}\n{Reason}[src/A.cs]\n{None}"));

    [Fact]
    public void Rule_Should_Refuse_A_Section_That_Stands_Twice()
    {
        var found = Assert.Single(Find("[src/A.cs]\nx = y\n[src/A.cs]\nz = y\n"));

        Assert.Equal(".editorconfig:3: [src/A.cs] stands twice.", found);
    }

    [Theory]
    [InlineData("src/Gone.cs", "src/Gone.cs")]
    [InlineData("src/{A,Gone}.cs", "src/Gone.cs")]
    [InlineData("{src,gone}/{A,deep/B}.cs", "gone/A.cs,gone/deep/B.cs")]
    public void Rule_Should_Name_Each_File_That_Is_Gone(string glob, string gone)
    {
        var found = Find($"[{glob}]\nx = y\n");

        Assert.Equal(gone.Split(',').Select(file => $".editorconfig:1: [{glob}] names {file}, and no file is there."), found, StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("src/A.cs", "dotnet_diagnostic.CA1000.severity = none")]
    [InlineData("A.cs", "dotnet_analyzer_diagnostic.category-Design.severity = silent")]
    [InlineData("*.{cs,vb}", "csharp_style_var_elsewhere = true:suggestion")]
    [InlineData("*.g.cs", "generated_code = true")]
    public void Rule_Should_Refuse_To_Lower_A_Rule_Without_A_Winner(string glob, string entry)
    {
        var found = Assert.Single(Find($"# Too noisy.\n[{glob}]\n{entry}\n"));

        Assert.StartsWith($".editorconfig:3: {entry} lowers a rule", found, StringComparison.Ordinal);
    }

    [Fact]
    public void Rule_Should_Not_Let_A_Section_Borrow_The_Winner_Of_The_One_Above() =>
        Assert.StartsWith(".editorconfig:6:", Assert.Single(Find($"{Reason}[src/A.cs]\n{None}\n[src/deep/B.cs]\n{None}")), StringComparison.Ordinal);

    [Theory]
    [InlineData("dotnet_diagnostic.CA1000.severity = default")]
    [InlineData("csharp_style_var_elsewhere = true:default")]
    public void Rule_Should_Refuse_A_Level_That_Nobody_Can_See(string entry) =>
        Assert.Contains("hides which level", Assert.Single(Find($"[*.cs]\n{entry}\n")), StringComparison.Ordinal);

    private static IEnumerable<string> Find(string text) => AnalyzerSettingsRule.Find(".editorconfig", text, glob => Files.Contains(glob, StringComparer.Ordinal));
}

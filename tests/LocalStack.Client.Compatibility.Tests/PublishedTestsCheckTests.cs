#if NET
using System;
using System.Linq;
using LocalStack.Build.RepositoryChecks;
using Xunit;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>
/// The <c>check-repository</c> build target protects the tests of the published release. When it misses a change, nothing else
/// says so, so each kind of change has a case here.
/// </summary>
public sealed class PublishedTestsCheckTests
{
    private const string Release = """
        public class SampleTests
        {
            [Theory, InlineData(1), InlineData(2)]
            public void Works(int value)
            {
                Assert.Equal(value, Run(value));
                Check(value);
            }

            private static void Check(int value) => Assert.NotEqual(0, value);
        }
        public abstract class BaseScenario
        {
            [Fact]
            public void Sends() => Assert.True(Send());
        }
        [Collection("A")]
        public sealed class ScenarioA : BaseScenario { }
        """;

    // The fingerprint is that of Check with Assert.True(value > 0).
    private const string ListedHelper = "SampleTests.Check\tSampleTests.Check\t93f9afca\tApproved change: it checks less.";

    [Theory]
    [InlineData("Assert.Equal(value, Run(value));", "Run(value);", "SampleTests.Works has lost 1")]
    [InlineData("Assert.Equal(value, Run(value));", "if (value > 1) { Assert.Equal(value, Run(value)); }", "SampleTests.Works has lost 1")]
    [InlineData(", InlineData(2)", "", "SampleTests.Works has lost 1")]
    [InlineData("Works(int", "Runs(int", "SampleTests.Works is gone")]
    [InlineData("public class SampleTests", "public abstract class SampleTests", "SampleTests.Works is gone")]
    [InlineData("=> Assert.NotEqual(0, value);", "{ }", "SampleTests.Check is gone")]
    [InlineData("public sealed class ScenarioA", "public abstract class ScenarioA", "BaseScenario.Sends is gone")]
    [InlineData("[Collection(\"A\")]", "[Collection(\"B\")]", "ScenarioA has lost 1")]
    [InlineData("[Theory,", "[Theory(Skip = \"later\"),", "SampleTests.Works switches off")]
    [InlineData("[Theory,", "[Theory(Explicit = true),", "SampleTests.Works switches off")]
    [InlineData("InlineData(2)", "InlineData(2, Skip = \"later\")", "SampleTests.Works switches off")]
    [InlineData("[Theory,", "[Theory(Skip = \"later\", SkipWhen = nameof(Slow)),", "SampleTests.Works can now end without its checks")]
    [InlineData("[Theory,", "[Theory(SkipExceptions = [typeof(XunitException)]),", "SampleTests.Works can now end without its checks")]
    [InlineData("Assert.Equal(value,", "Assert.Skip(\"later\"); Assert.Equal(value,", "SampleTests.Works switches off")]
    [InlineData("Assert.Equal(value,", "throw Xunit.Sdk.SkipException.ForSkip(\"later\"); Assert.Equal(value,", "SampleTests.Works switches off")]
    [InlineData("Assert.Equal(value,", "Assert.SkipWhen(value > 1, \"later\"); Assert.Equal(value,", "SampleTests.Works can now end without its checks")]
    [InlineData("Assert.Equal(value,", "if (value > 1) { return; } Assert.Equal(value,", "SampleTests.Works can now end without its checks")]
    [InlineData("    [Theory,", "    public SampleTests() => Assert.SkipUnless(Ready, \"later\");\n    [Theory,", "SampleTests.Works can now end without its checks")]
    public void Change_Should_Give_A_Finding(string text, string replacement, string finding)
    {
        string today = Release.Replace(text, replacement, StringComparison.Ordinal);
        Assert.NotEqual(Release, today, StringComparer.Ordinal);

        Assert.Contains(Find(today, "# Tag: v1.0.0"), message => message.Contains(finding, StringComparison.Ordinal));
    }

    [Fact]
    public void Unchanged_Tests_Should_Give_No_Finding() => Assert.Empty(Find(Release, "# Tag: v1.0.0"));

    [Fact]
    public void Test_That_One_Framework_Family_Loses_Should_Give_A_Finding()
    {
        string today = Release.Replace("    [Theory,", "#if NET\n    [Theory,", StringComparison.Ordinal).Replace("    private static", "#endif\n    private static", StringComparison.Ordinal);

        Assert.Contains("first: .NET Framework: the test itself", Assert.Single(Find(today, "# Tag: v1.0.0")), StringComparison.Ordinal);
    }

    [Fact]
    public void Change_To_A_Listed_Helper_Should_Give_One_Finding()
    {
        string listed = Release.Replace("Assert.NotEqual(0, value)", "Assert.True(value > 0)", StringComparison.Ordinal);
        string list = "# Tag: v1.0.0\n" + ListedHelper;
        Assert.Empty(Find(listed, list));

        string[] findings = Find(listed.Replace("Assert.True(value > 0)", "Assert.True(true)", StringComparison.Ordinal), list);

        Assert.Contains("what SampleTests.Check or its helpers check changed", Assert.Single(findings), StringComparison.Ordinal);
    }

    private static string[] Find(string today, string list)
    {
        var inventory = new TestInventory([new SourceFile("tests/SampleTests.cs", today)]);

        return [.. PublishedTestsCheck.Find(new TestInventory([new SourceFile("tests/SampleTests.cs", Release)]), inventory, new CommittedList("published-tests.txt", list))
            .Concat(SwitchedOffTestsCheck.Find(inventory)).Select(finding => finding.Message)];
    }
}
#endif

using System.Text.RegularExpressions;
using System.Threading.Tasks;
using LocalStack.Client;
using LocalStack.Client.Extensions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Path = System.IO.Path;

namespace LocalStack.Build.Tests.Documents;

/// <summary>Users copy the examples of the README first, so each one compiles against the library of today.</summary>
public sealed partial class ReadmeExamplesTests
{
    /// <summary>What the .NET SDK gives a web application without a line of its own.</summary>
    private const string ImplicitUsings = "global using System; global using System.Collections.Generic; global using System.Linq; global using System.Threading.Tasks;";

    // Keeps a limit: each example that is never closed is searched to the end of the file, so the time grows with the square of their number.
    [GeneratedRegex(@"^```csharp\n(?<code>.*?)^```$", RegexOptions.Multiline | RegexOptions.Singleline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Example { get; }

    [Fact]
    public async Task Every_Example_Should_Compile()
    {
        var readme = await BuildScenario.ReadRealAsync("README.md");
        string[] examples = [.. Example.Matches(readme.ReplaceLineEndings("\n")).Select(match => match.Groups["code"].Value)];

        Assert.NotEmpty(examples);
        // A shorter example goes in before this place. Without the place it would fall out, and nobody would see it.
        Assert.Equal(2, examples[0].Split("var app").Length);
        string[] errors = [.. examples.SelectMany(example => FindErrors(CompleteProgram(example, examples[0])).Select(error => $"{error}\n{example}"))];
        Assert.True(errors.Length == 0, string.Join('\n', errors));
    }

    /// <summary>An example without <c>using</c> lines goes on with the program of the quick start.</summary>
    private static string CompleteProgram(string example, string quickStart) =>
        example.StartsWith("using ", StringComparison.Ordinal) ? example : quickStart.Replace("var app", $"{example}\nvar app", StringComparison.Ordinal);

    private static IEnumerable<string> FindErrors(string program)
    {
        // The assemblies of this test, which refers to the two packages and to ASP.NET Core.
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(Session).Assembly.Location).Append(typeof(ServiceCollectionExtensions).Assembly.Location).Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => MetadataReference.CreateFromFile(path));
        SyntaxTree[] files = [CSharpSyntaxTree.ParseText(program), CSharpSyntaxTree.ParseText(ImplicitUsings)];

        return CSharpCompilation.Create("Example", files, references, new CSharpCompilationOptions(OutputKind.ConsoleApplication))
                                .GetDiagnostics(TestContext.Current.CancellationToken)
                                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                                .Select(diagnostic => diagnostic.ToString());
    }
}

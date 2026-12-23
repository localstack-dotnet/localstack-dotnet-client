using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace LocalStack.Build.RepositoryChecks;

/// <summary>A C# file by its repository-relative path.</summary>
internal sealed record SourceFile(string Path, string Text)
{
    /// <summary>The file as one target framework compiles it.</summary>
    internal SyntaxNode Parse(TargetReading reading) =>
        CSharpSyntaxTree.ParseText(Text, new CSharpParseOptions(LanguageVersion.Preview, preprocessorSymbols: reading.Symbols)).GetCompilationUnitRoot();

    internal static int LineOf(SyntaxNodeOrToken node) => node.GetLocation()!.GetLineSpan().StartLinePosition.Line + 1;
}

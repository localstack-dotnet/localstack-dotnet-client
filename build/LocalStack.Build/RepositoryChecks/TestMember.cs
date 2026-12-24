namespace LocalStack.Build.RepositoryChecks;

/// <summary>A method under <c>tests/</c>, or a class that inherits its tests.</summary>
/// <param name="File">The file it is in.</param>
/// <param name="Line">The 1-based line of its name.</param>
/// <param name="Name"><c>Class.Method</c>, or <c>Class</c> for a <see cref="TestRole.Scenario" />.</param>
/// <param name="Role">What the test framework does with it.</param>
/// <param name="IsSwitchedOff">Whether it, or one of its argument rows, never runs.</param>
/// <param name="Checks">The text of each argument row and each assertion.</param>
/// <param name="Limits">The text of each way to end without the checks.</param>
/// <param name="Calls">The helpers it calls that assert or skip, as <c>Class.Method</c>.</param>
internal sealed record TestMember(string File, int Line, string Name, TestRole Role, bool IsSwitchedOff,
    IReadOnlyList<string> Checks, IReadOnlyList<string> Limits, IReadOnlyList<string> Calls);

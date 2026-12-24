namespace LocalStack.Build.RepositoryChecks;

/// <summary>A test that never runs looks like protection and is none.</summary>
internal static class SwitchedOffTestsCheck
{
    internal static IEnumerable<Finding> Find(TestInventory inventory) =>
        inventory.SwitchedOff.Select(static member => new Finding(member.File, member.Line,
            $"Switched-off tests: {member.Name} switches off a test or one of its rows. Remove the Skip or Explicit and fix the test. When a test can run only under a condition, such as one operating system, put Assert.Skip with the reason inside an if. Only the maintainer decides about a published test."));
}

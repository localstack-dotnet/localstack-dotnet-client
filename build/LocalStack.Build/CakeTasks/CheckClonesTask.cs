using LocalStack.Build.Clones;

namespace LocalStack.Build.CakeTasks;

/// <summary>Fails when code was copied, and when a list of accepted copies is out of date.</summary>
[TaskName("check-clones")]
public sealed class CheckClonesTask : FrostingTask<BuildContext>
{
    /// <inheritdoc />
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var failures = new CloneGate(context).Find(context.Argument("accept-clones", defaultValue: false));

        if (failures.Count > 0)
        {
            throw new CakeException(string.Join('\n', failures));
        }
    }
}
